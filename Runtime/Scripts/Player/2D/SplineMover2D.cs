using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.Splines;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Moves its <see cref="PathMover2D.Body"/> along a Unity Splines curve at constant world speed,
    /// ignoring the NavMesh and colliders — the natural choice for flying creatures. The position is
    /// evaluated by arc length, so the speed stays even whatever the knot spacing. The velocity follows
    /// the curve tangent (smooth heading, no frame-delta jitter), which <see cref="SpriteFacing2D"/> reads.
    /// Setup: <c>root (SplineMover2D, Body = Body) &gt; Body &gt; Visual (SpriteRenderer)</c> and
    /// <c>root &gt; Path (SplineContainer)</c>. Close the spline for a seamless Loop.
    /// Unlike Unity's <c>SplineAnimate</c>, it never rotates the moved transform (2D sprites) and shares
    /// the <see cref="PathMover2D"/> contract with <see cref="WaypointMover2D"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Controller/2D/Spline Mover 2D")]
    public sealed class SplineMover2D : PathMover2D
    {
        [Header("Spline")]
        [Tooltip("Path to follow. Keep it OUT of the Body hierarchy (it would move with the mover), e.g. on a static sibling 'Path'. Avoid a non-uniform scale on it.")]
        [SerializeField] private SplineContainer spline;

        [Tooltip("Index of the spline inside the container (0 for a single spline).")]
        [SerializeField, Min(0)] private int splineIndex = 0;

        [Tooltip("Where the mover snaps when it starts, as a fraction of the path length (0 = first knot, 1 = end).")]
        [SerializeField, Range(0f, 1f)] private float startOffset = 0f;

        [Tooltip("Start at a random point of the path instead of Start Offset. Desynchronizes several movers sharing a path.")]
        [SerializeField] private bool randomStartOffset = false;

        // Squared tangent length under which the tangent is unusable as a heading (degenerate knot).
        private const float MinTangentSqr = 0.000001f;

        private bool _pathValid;        // container assigned, outside the moved hierarchy, index in range
        private float _length;
        private bool _lengthDirty = true;
        private float _distance;        // travelled distance along the path, in world units
        private int _direction = 1;     // ping-pong direction
        private bool _restartPending;   // open Loop: jump back to the start after the end pause

        /// <summary>The followed container (null if not assigned).</summary>
        public SplineContainer Container => spline;

        /// <summary>Current position along the path as a fraction of its length (0..1).</summary>
        public float NormalizedPosition => _length > 0f ? _distance / _length : 0f;

        // Read from the container on each use rather than cached: survives a destroyed container and a
        // spline list rebuilt by an Inspector edit in Play mode.
        private Spline CurrentSpline => _pathValid && spline != null && splineIndex < spline.Splines.Count ? spline.Splines[splineIndex] : null;

        // Splines evaluates an empty spline to +Infinity: never place the mover on it.
        private bool HasKnots
        {
            get
            {
                Spline current = CurrentSpline;
                return current != null && current.Count > 0;
            }
        }

        private void OnEnable()
        {
            _pathValid = ValidateSpline();
            UnityEngine.Splines.Spline.Changed += OnSplineChanged;
            _lengthDirty = true;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            UnityEngine.Splines.Spline.Changed -= OnSplineChanged;
        }

        private void Start()
        {
            if (_pathValid)
                ResetToStart();
        }

        // Errors leave the mover still; warnings flag a setup that runs but probably not as intended.
        private bool ValidateSpline()
        {
            if (spline == null)
            {
                MUPLogger.Warning($"SplineMover2D on {name} has no SplineContainer assigned; it will not move.", this);
                return false;
            }

            if (IsDrivenByThisMover(spline.transform))
            {
                MUPLogger.Error($"SplineContainer {spline.name} is on the moved transform {Body.name} or below it: it would move with it. Put it on a static sibling.", this);
                return false;
            }

            if (splineIndex >= spline.Splines.Count)
            {
                MUPLogger.Error($"Spline index {splineIndex} is out of range ({spline.Splines.Count} spline(s) in {spline.name}).", this);
                return false;
            }

            int knotCount = spline.Splines[splineIndex].Count;
            if (knotCount == 0)
                MUPLogger.Warning($"Spline {splineIndex} of {spline.name} has no knot: the mover waits until knots are added.", this);
            else if (knotCount == 1)
                MUPLogger.Warning($"Spline {splineIndex} of {spline.name} has a single knot: the path has no length, the mover stays on it.", this);

            Vector3 scale = spline.transform.lossyScale;
            if (!Mathf.Approximately(Mathf.Abs(scale.x), Mathf.Abs(scale.y)))
                MUPLogger.Warning($"{spline.name} has a non-uniform scale {scale}: the speed along the path will not be constant.", this);

            return true;
        }

        // Knots edited at runtime (or in the Editor during Play mode) change the length.
        private void OnSplineChanged(UnityEngine.Splines.Spline changed, int knotIndex, SplineModification modification)
        {
            if (changed == CurrentSpline)
                _lengthDirty = true;
        }

        private void RefreshLength()
        {
            if (!_lengthDirty)
                return;

            _length = spline.CalculateLength(splineIndex);
            _distance = Mathf.Clamp(_distance, 0f, _length);
            _lengthDirty = false;
        }

        /// <inheritdoc />
        protected override void ResetToStart()
        {
            if (!HasKnots)
                return;

            RefreshLength();
            _direction = 1;
            _restartPending = false;
            float offset = randomStartOffset ? Random.value : startOffset;
            _distance = offset * _length;
            Place(EvaluatePosition());
            MUPLogger.Info($"SplineMover2D started at {offset * 100f:F0}% of {spline.name} ({_length:F2} units).", this);
        }

        /// <inheritdoc />
        protected override Vector2 Step(float distance)
        {
            if (!HasKnots)
                return Vector2.zero;

            RefreshLength();

            if (_restartPending)
            {
                // Open Loop: the end pause is over, jump back to the start (zero velocity on the jump frame).
                _restartPending = false;
                _distance = 0f;
                _direction = 1;
                Place(EvaluatePosition());
                return Vector2.zero;
            }

            Vector2 previous = Body.position;
            int travelDirection = _direction; // captured before a ping-pong reversal
            PathStepper.DistanceEvent pathEvent = PathStepper.AdvanceDistance(ref _distance, ref _direction, distance, _length, FollowMode, CurrentSpline.Closed);

            // Position and tangent from a single curve lookup.
            spline.Evaluate(splineIndex, NormalizedPosition, out Unity.Mathematics.float3 position3, out Unity.Mathematics.float3 tangent3, out _);
            Vector2 position = new Vector2(position3.x, position3.y);
            Place(position);

            switch (pathEvent)
            {
                case PathStepper.DistanceEvent.Completed:
                    Complete();
                    return Vector2.zero;
                case PathStepper.DistanceEvent.ReachedEnd:
                    _restartPending = FollowMode == PathFollowMode.Loop;
                    BeginWait();
                    break;
            }

            // Non-zero on the frame a pause starts: the presentation keeps the arrival heading.
            return Heading(new Vector2(tangent3.x, tangent3.y), previous, position, travelDirection) * Speed;
        }

        // Splines' normalized t is mapped through an arc-length lookup table, so distance / length
        // gives an even world speed whatever the knot spacing (exact for a uniform container scale).
        private Vector2 EvaluatePosition()
        {
            Vector3 position = spline.EvaluatePosition(splineIndex, NormalizedPosition);
            return position;
        }

        // Unit travel heading from the curve tangent (reversed when travelling backward);
        // falls back to the frame displacement on a degenerate knot.
        private static Vector2 Heading(Vector2 heading, Vector2 previous, Vector2 current, int travelDirection)
        {
            if (heading.sqrMagnitude > MinTangentSqr)
                return heading.normalized * travelDirection;

            Vector2 delta = current - previous;
            return delta.sqrMagnitude > MinTangentSqr ? delta.normalized : Vector2.zero;
        }
    }
}
