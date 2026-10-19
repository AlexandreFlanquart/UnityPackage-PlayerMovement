using System;
using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Moves its <see cref="PathMover2D.Body"/> in straight lines through a list of waypoint Transforms at
    /// constant speed, ignoring the NavMesh and colliders. Corners are sharp; use <see cref="SplineMover2D"/>
    /// for a curved, natural trajectory.
    /// Setup: <c>root (WaypointMover2D, Body = Body) &gt; Body &gt; Visual (SpriteRenderer)</c> and
    /// <c>root &gt; Path &gt; Waypoint_N</c>. Waypoints must not be children of the moved Body.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Controller/2D/Waypoint Mover 2D")]
    public sealed class WaypointMover2D : PathMover2D
    {
        [Header("Waypoints")]
        [Tooltip("Points visited in order, in straight lines. Keep them OUT of the Body hierarchy (they would move with it), e.g. under a static sibling 'Path'. Empty slots are skipped with a warning.")]
        [SerializeField] private Transform[] points;

        [Tooltip("Teleport onto the first point when the mover starts, instead of travelling to it from where it was placed.")]
        [SerializeField] private bool startAtFirstPoint = true;

        // Distance under which a leg is too short to give a heading.
        private const float MinLegLength = 0.0001f;

        // Max legs chained in one frame (keeps constant speed across corners, bounded for coincident points).
        private const int MaxLegsPerStep = 8;

        private int _targetIndex = -1; // waypoint currently travelled to (-1 = not acquired yet)
        private int _direction = 1;    // ping-pong direction
        private bool _hasPath;
        private bool _parked;          // only one valid point: the mover rests on it
        private Predicate<int> _isValidPoint; // cached so stepping never allocates

        /// <summary>
        /// Raised when a waypoint is reached, with its index in the points array. Handlers may call
        /// <see cref="PathMover2D.Restart"/>, <see cref="PathMover2D.Stop"/> or <see cref="PathMover2D.SetMovementEnabled"/>.
        /// On the last point of a Once path it follows <see cref="PathMover2D.OnPathCompleted"/>.
        /// </summary>
        public event Action<int> OnWaypointReached;

        /// <summary>Index of the waypoint currently travelled to (-1 before the first one is acquired).</summary>
        public int TargetIndex => _targetIndex;

        private void Start()
        {
            // ResetToStart validates the points itself.
            if (startAtFirstPoint)
                ResetToStart();
            else
                _hasPath = ValidatePoints();
        }

        private bool ValidatePoints()
        {
            if (points == null || Array.TrueForAll(points, p => p == null))
            {
                MUPLogger.Warning("WaypointMover2D has no waypoint assigned; it will not move.", this);
                return false;
            }

            int validCount = 0;
            foreach (Transform point in points)
            {
                if (point == null)
                    continue;

                if (IsDrivenByThisMover(point))
                {
                    MUPLogger.Error($"Waypoint {point.name} is a child of the moved transform {Body.name}: it would move with it. Move the waypoints under a static sibling.", this);
                    return false;
                }
                validCount++;
            }

            int nullCount = points.Length - validCount;
            if (nullCount > 0)
                MUPLogger.Warning($"WaypointMover2D on {name}: {nullCount} empty waypoint slot(s) out of {points.Length}; they are skipped.", this);

            if (validCount == 1 && FollowMode != PathFollowMode.Once)
                MUPLogger.Warning($"WaypointMover2D on {name} has a single waypoint: it will reach it and stay there.", this);

            return true;
        }

        /// <inheritdoc />
        protected override void ResetToStart()
        {
            _direction = 1;
            _targetIndex = -1;
            _parked = false;

            // Re-validated on each reset: Restart() may follow a lost path or newly assigned points.
            _hasPath = ValidatePoints();
            if (!_hasPath)
                return;

            int first = NextValidIndex(-1);
            if (first < 0)
                return;

            Place(points[first].position);
            int next = NextValidIndex(first);
            if (next < 0)
            {
                Complete(); // Once path with a single point: already on its end.
                return;
            }

            _targetIndex = next;
            MUPLogger.Info($"WaypointMover2D started on {points[first].name}.", this);
        }

        /// <inheritdoc />
        protected override Vector2 Step(float distance)
        {
            if (!_hasPath || _parked)
                return Vector2.zero;

            Vector2 position = Body.position;
            Vector2 heading = Vector2.zero;
            float remaining = distance;

            for (int leg = 0; leg < MaxLegsPerStep && remaining > 0f; leg++)
            {
                if (!IsValidPoint(_targetIndex))
                {
                    if (_targetIndex >= 0)
                        MUPLogger.Warning($"WaypointMover2D on {name}: waypoint {_targetIndex} is missing (destroyed or removed), heading to the next one.", this);

                    _targetIndex = NextValidIndex(_targetIndex);
                    if (_targetIndex < 0)
                    {
                        if (FollowMode == PathFollowMode.Once)
                        {
                            Place(position);
                            Complete();
                        }
                        else
                        {
                            MUPLogger.Warning($"WaypointMover2D on {name}: no waypoint left, the mover stops.", this);
                            _hasPath = false;
                        }
                        return Vector2.zero;
                    }
                }

                Vector2 toTarget = (Vector2)points[_targetIndex].position - position;
                float legLength = toTarget.magnitude;

                if (legLength > remaining)
                {
                    heading = toTarget / legLength;
                    position += heading * remaining;
                    break;
                }

                // Waypoint reached this frame: carry the leftover distance into the next leg.
                if (legLength > MinLegLength)
                    heading = toTarget / legLength;
                position = points[_targetIndex].position;
                remaining -= legLength;

                // Commit the arrival before notifying: a handler may Restart, Stop or freeze the mover,
                // and the step must then leave the state it set untouched.
                int reached = _targetIndex;
                int next = NextValidIndex(reached);
                Place(position);

                if (next < 0)
                {
                    // End of a Once path: completed first, so a handler can Restart() it.
                    Complete();
                    OnWaypointReached?.Invoke(reached);
                    return Vector2.zero;
                }

                _targetIndex = next;
                // Single valid point (Loop/PingPong): rest on it instead of re-reaching it every frame.
                _parked = next == reached;

                int version = ControlVersion;
                OnWaypointReached?.Invoke(reached);
                if (ControlVersion != version)
                    return Vector2.zero;

                if (_parked || BeginWait())
                    break;
            }

            Place(position);
            // Non-zero on the frame a pause starts: the presentation keeps the arrival heading.
            return heading * Speed;
        }

        // Steps through the points with the shared rules, skipping null entries.
        private int NextValidIndex(int fromIndex)
        {
            if (points == null)
                return -1;

            // Lazy: Restart() may run on an instance that was never activated (pooling).
            if (_isValidPoint == null)
                _isValidPoint = IsValidPoint;

            return PathStepper.NextValidIndex(fromIndex, points.Length, FollowMode, ref _direction, _isValidPoint);
        }

        // Bounds-checked: the array can shrink at runtime (Inspector edit in Play mode).
        private bool IsValidPoint(int index) => points != null && index >= 0 && index < points.Length && points[index] != null;

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (points == null)
                return;

            Gizmos.color = Color.cyan;
            Transform previous = null;
            foreach (Transform point in points)
            {
                if (point == null)
                    continue;
                if (previous != null)
                    Gizmos.DrawLine(previous.position, point.position);
                previous = point;
            }

            Transform first = Array.Find(points, p => p != null);
            if (FollowMode == PathFollowMode.Loop && previous != null && first != null)
                Gizmos.DrawLine(previous.position, first.position);
        }
#endif
    }
}
