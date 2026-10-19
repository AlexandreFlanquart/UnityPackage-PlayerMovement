using System;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Pure, allocation-free stepping rules shared by the NavMesh-free path movers
    /// (<see cref="WaypointMover2D"/> by index, <see cref="SplineMover2D"/> by distance).
    /// </summary>
    internal static class PathStepper
    {
        /// <summary>
        /// Next waypoint index after <paramref name="currentIndex"/>. A seed of -1 yields 0.
        /// Returns -1 for an empty path, or when <see cref="PathFollowMode.Once"/> has passed the
        /// last point. A single point always returns 0 (except Once, which then completes).
        /// </summary>
        internal static int NextIndex(int currentIndex, int pointCount, PathFollowMode mode, ref int pingPongDirection)
        {
            if (pointCount <= 0)
                return -1;

            if (currentIndex < 0 || currentIndex >= pointCount)
                return 0;

            if (pointCount == 1)
                return mode == PathFollowMode.Once ? -1 : 0;

            switch (mode)
            {
                case PathFollowMode.PingPong:
                {
                    int next = currentIndex + pingPongDirection;
                    if (next >= pointCount)
                    {
                        pingPongDirection = -1;
                        return pointCount - 2;
                    }
                    if (next < 0)
                    {
                        pingPongDirection = 1;
                        return 1;
                    }
                    return next;
                }
                case PathFollowMode.Once:
                    return currentIndex + 1 < pointCount ? currentIndex + 1 : -1;
                default: // Loop
                    return currentIndex + 1 < pointCount ? currentIndex + 1 : 0;
            }
        }

        /// <summary>
        /// <see cref="NextIndex"/> that skips the indices rejected by <paramref name="isValid"/> (null waypoints).
        /// Another valid point is always preferred over <paramref name="fromIndex"/>, so a ping-pong bounce on
        /// an invalid end never returns the point the mover already stands on; <paramref name="fromIndex"/> is
        /// returned only when it is the sole valid point. Returns -1 when no point is valid, or when a
        /// <see cref="PathFollowMode.Once"/> path has no valid point left.
        /// </summary>
        internal static int NextValidIndex(int fromIndex, int pointCount, PathFollowMode mode, ref int pingPongDirection, Predicate<int> isValid)
        {
            int fallback = -1;
            int index = fromIndex;

            // Two passes cover a full ping-pong round trip.
            for (int i = 0; i < 2 * pointCount; i++)
            {
                index = NextIndex(index, pointCount, mode, ref pingPongDirection);
                if (index < 0)
                    return fallback;
                if (!isValid(index))
                    continue;
                if (index != fromIndex)
                    return index;
                fallback = index;
            }
            return fallback;
        }

        /// <summary>Outcome of <see cref="AdvanceDistance"/>.</summary>
        internal enum DistanceEvent
        {
            /// <summary>Still travelling.</summary>
            None,
            /// <summary>Wrapped seamlessly around a closed path (Loop on a closed spline).</summary>
            Wrapped,
            /// <summary>Reached an end of an open path (clamped onto it); Loop must restart, PingPong has reversed.</summary>
            ReachedEnd,
            /// <summary>Once mode finished: the mover sits on the end of the path.</summary>
            Completed
        }

        /// <summary>
        /// Advances a distance along a path of <paramref name="length"/> by <paramref name="delta"/>
        /// (always positive; the travel direction comes from <paramref name="direction"/>, ±1).
        /// Distances stay within [0, length]. On a closed path Loop wraps seamlessly; on an open path
        /// Loop clamps onto the end and reports <see cref="DistanceEvent.ReachedEnd"/> so the caller can
        /// wait then restart. PingPong clamps and reverses <paramref name="direction"/>.
        /// </summary>
        internal static DistanceEvent AdvanceDistance(ref float distance, ref int direction, float delta, float length, PathFollowMode mode, bool closed)
        {
            if (length <= 0f)
            {
                distance = 0f;
                return mode == PathFollowMode.Once ? DistanceEvent.Completed : DistanceEvent.ReachedEnd;
            }

            distance += delta * direction;

            if (mode == PathFollowMode.PingPong)
            {
                if (distance >= length)
                {
                    distance = length;
                    direction = -1;
                    return DistanceEvent.ReachedEnd;
                }
                if (distance <= 0f)
                {
                    distance = 0f;
                    direction = 1;
                    return DistanceEvent.ReachedEnd;
                }
                return DistanceEvent.None;
            }

            // Loop and Once only travel forward.
            direction = 1;
            if (distance < length)
                return DistanceEvent.None;

            if (mode == PathFollowMode.Once)
            {
                distance = length;
                return DistanceEvent.Completed;
            }

            if (closed)
            {
                distance %= length;
                return DistanceEvent.Wrapped;
            }

            distance = length;
            return DistanceEvent.ReachedEnd;
        }
    }
}
