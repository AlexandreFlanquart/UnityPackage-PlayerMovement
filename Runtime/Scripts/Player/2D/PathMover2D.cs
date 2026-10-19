using System;
using MyUnityPackage.Toolkit;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MyUnityPackage.Controller
{
    /// <summary>How a NavMesh-free path mover chains its path.</summary>
    public enum PathFollowMode
    {
        /// <summary>Restart from the beginning. Seamless on a closed spline; on an open path the mover jumps back to the start.</summary>
        Loop = 0,

        /// <summary>Go back and forth between both ends.</summary>
        PingPong = 1,

        /// <summary>Travel the path once, stop on its end and raise <see cref="PathMover2D.OnPathCompleted"/>.</summary>
        Once = 2
    }

    /// <summary>
    /// Base class for movers that follow a path by moving a transform directly (<see cref="Body"/>, this
    /// one by default), with no NavMesh, physics or collision (flying creatures, ambient decor, fly-bys).
    /// Typical prefab: the mover on the root with Body assigned, the path as a static sibling of Body.
    /// Pick a concrete mover: <see cref="WaypointMover2D"/> (straight lines between Transforms)
    /// or <see cref="SplineMover2D"/> (smooth curve from a SplineContainer).
    /// Speed is constant in world units per second. The current <see cref="Velocity"/> is read by
    /// <see cref="SpriteFacing2D"/>. For NavMesh-constrained walkers use <see cref="IAController2D"/> instead.
    /// </summary>
    public abstract class PathMover2D : MonoBehaviour, IMovementControl
    {
        [Header("Movement")]
        [Tooltip("Transform moved along the path. Empty = this GameObject. Put the mover on the prefab root and assign its 'Body' child here: the settings stay on the root while the path (a sibling of Body) stays still.")]
        [SerializeField] private Transform body;

        [Tooltip("Travel speed in world units per second.")]
        [SerializeField, Min(0f)] private float speed = 2f;

        [Tooltip("Loop: restart from the start (seamless on a closed spline, a jump back on an open path). PingPong: back and forth. Once: stop on the end and raise OnPathCompleted.")]
        [SerializeField] private PathFollowMode followMode = PathFollowMode.Loop;

        [Header("Wait")]
        [Tooltip("Min pause (seconds) at each stop: every waypoint for WaypointMover2D, the path ends for SplineMover2D. 0 = no pause.")]
        [SerializeField, Min(0f)] private float waitMin = 0f;
        [Tooltip("Max pause (seconds) at each stop. The actual pause is random between Min and Max.")]
        [SerializeField, Min(0f)] private float waitMax = 0f;
        [Tooltip("Minimum pause (seconds) after a Stop() call, so Stop() halts the mover even when Wait Min/Max give no pause.")]
        [SerializeField, Min(0f)] private float minStopPause = 1f;

        // Squared speed (units/s) below which the mover counts as idle.
        private const float MovingEpsilonSqr = 0.0001f;

        private bool _movementEnabled = true;
        private bool _completed;
        private float _waitTimer;
        private int _controlVersion; // bumped by every external control call (Restart, Stop, freeze/resume)

        /// <summary>Raised once when a <see cref="PathFollowMode.Once"/> path reaches its end.</summary>
        public event Action OnPathCompleted;

        /// <summary>Transform moved along the path: the assigned Body, or this transform when none is set.</summary>
        public Transform Body => body != null ? body : transform;

        /// <summary>Travel speed in world units per second (clamped to zero or more).</summary>
        public float Speed
        {
            get => speed;
            set => speed = Mathf.Max(0f, value);
        }

        /// <summary>How the path is chained. Can be changed at runtime.</summary>
        public PathFollowMode FollowMode
        {
            get => followMode;
            set => followMode = value;
        }

        /// <summary>True once a <see cref="PathFollowMode.Once"/> path has been completed (see <see cref="Restart"/>).</summary>
        public bool IsCompleted => _completed;

        /// <summary>True while the mover pauses at a stop.</summary>
        public bool IsWaiting => _waitTimer > 0f;

        /// <summary>
        /// Current velocity in world units per second: zero while waiting, frozen or completed; the
        /// spline tangent × speed for <see cref="SplineMover2D"/>.
        /// </summary>
        public Vector2 Velocity { get; private set; }

        /// <summary>
        /// Changes whenever game code takes control of the mover (<see cref="Restart"/>, <see cref="Stop"/>,
        /// <see cref="SetMovementEnabled"/>). Compare it around an event raised from <see cref="Step"/>: if it
        /// changed, a handler took over and the step must not overwrite the new state.
        /// </summary>
        protected int ControlVersion => _controlVersion;

        private void OnValidate()
        {
            if (waitMax < waitMin)
                waitMax = waitMin;
        }

        /// <summary>
        /// Clears the velocity: a disabled mover no longer runs Update, and <see cref="SpriteFacing2D"/>
        /// would keep reading a stale value.
        /// </summary>
        protected virtual void OnDisable()
        {
            Velocity = Vector2.zero;
        }

        private void Update()
        {
            if (!_movementEnabled || _completed)
            {
                Velocity = Vector2.zero;
                return;
            }

            if (_waitTimer > 0f)
            {
                _waitTimer -= Time.deltaTime;
                Velocity = Vector2.zero;
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                Velocity = Vector2.zero;
                return;
            }

            Vector2 velocity = Step(speed * deltaTime);
            Velocity = _completed ? Vector2.zero : velocity;
        }

        /// <summary>
        /// Moves along the path by up to <paramref name="distance"/> world units (call <see cref="Place"/>)
        /// and returns the resulting velocity in world units per second. Call <see cref="BeginWait"/> at a
        /// stop and <see cref="Complete"/> when a Once path ends.
        /// </summary>
        protected abstract Vector2 Step(float distance);

        /// <summary>Puts the mover back on the start of its path.</summary>
        protected abstract void ResetToStart();

        /// <summary>Starts a random pause between waitMin and waitMax. Returns true if the pause is not zero.</summary>
        protected bool BeginWait()
        {
            _waitTimer = waitMax > waitMin ? Random.Range(waitMin, waitMax) : waitMin;
            return _waitTimer > 0f;
        }

        /// <summary>Marks a Once path as finished and raises <see cref="OnPathCompleted"/>.</summary>
        protected void Complete()
        {
            if (_completed)
                return;

            _completed = true;
            Velocity = Vector2.zero;
            MUPLogger.Info($"{GetType().Name}: path completed.", this);
            OnPathCompleted?.Invoke();
        }

        /// <summary>Moves <see cref="Body"/> onto <paramref name="position"/>, keeping its current Z (sorting depth).</summary>
        protected void Place(Vector2 position)
        {
            Transform moved = Body;
            moved.position = new Vector3(position.x, position.y, moved.position.z);
        }

        /// <summary>
        /// True if <paramref name="pathObject"/> sits on <see cref="Body"/> or below it in the hierarchy:
        /// the path would then move with the mover and never be reached.
        /// </summary>
        protected bool IsDrivenByThisMover(Transform pathObject) => pathObject != null && pathObject.IsChildOf(Body);

        /// <summary>Teleports back onto the start of the path and resumes (also clears a completed Once path).</summary>
        public void Restart()
        {
            _controlVersion++;
            _completed = false;
            _waitTimer = 0f;
            Velocity = Vector2.zero;
            ResetToStart();
        }

        // ---- IMovementControl -----------------------------------------

        /// <inheritdoc />
        public bool MovementEnabled => _movementEnabled;

        /// <inheritdoc />
        public bool IsMoving => _movementEnabled && Velocity.sqrMagnitude > MovingEpsilonSqr;

        /// <summary>
        /// Freezes (<c>false</c>) or resumes (<c>true</c>) the mover where it stands. Resuming continues
        /// the current leg; it does not restart the path. Idempotent.
        /// </summary>
        public void SetMovementEnabled(bool enabled)
        {
            if (_movementEnabled == enabled)
                return;

            _controlVersion++;
            _movementEnabled = enabled;
            if (!enabled)
                Velocity = Vector2.zero;
        }

        /// <summary>
        /// Interrupts the current leg immediately: the mover holds its position for its normal pause, never
        /// shorter than <c>minStopPause</c>, then continues (same contract as <see cref="IAController2D.Stop"/>).
        /// Use <see cref="SetMovementEnabled"/> with <c>false</c> for a durable freeze. No effect on a completed path.
        /// </summary>
        public void Stop()
        {
            // A completed mover no longer ticks its wait: IsWaiting would stay true forever.
            if (_completed)
                return;

            _controlVersion++;
            Velocity = Vector2.zero;
            BeginWait();
            _waitTimer = Mathf.Max(_waitTimer, minStopPause);
            MUPLogger.Info($"{GetType().Name}: stopped for {_waitTimer:F2}s.", this);
        }
    }
}
