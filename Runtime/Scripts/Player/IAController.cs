using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.AI;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Patrol AI on a <see cref="NavMeshAgent"/>, shared by <see cref="IAController2D"/> and <see cref="IAController3D"/>:
    /// walks to random NavMesh points or through a waypoint path, waits at each target, and unsticks itself when
    /// avoidance deadlocks it. Subclasses only provide what depends on the plane: the agent setup, where random
    /// candidates are drawn, and the optional patrol zone test.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class IAController : MonoBehaviour, IMovementControl
    {
        /// <summary>How the next destination is chosen.</summary>
        public enum NextPointMode { Random, Path }

        /// <summary>How a waypoint path is chained (no Once: a patrol never ends).</summary>
        public enum PathMode { Loop, PingPong }

        [Header("Main")]
        [Tooltip("Random: wander to random NavMesh points around the agent. Path: walk through the Points below.")]
        [SerializeField] private NextPointMode nextPointMode = NextPointMode.Random;

        [Tooltip("Min wait time after reaching a target. Set to 0 for no wait.")]
        [SerializeField] private float waitMin = 0;
        [Tooltip("Max wait time after reaching a target. Set to 0 for no wait.")]
        [SerializeField] private float waitMax = 1f;

        [Header("Random")]
        [Tooltip("Max distance from the agent of a random destination.")]
        [SerializeField, Min(0.1f)] private float randomRadiusMax = 6f;
        [Tooltip("Min distance from the agent of a random destination (avoids tiny hops).")]
        [SerializeField, Min(0.1f)] private float randomRadiusMin = 1f;

        [Tooltip("Max distance allowed to \"snap\" the random candidate onto the NavMesh")]
        [SerializeField, Min(0.1f)] private float sampleRadius = 1.0f;

        [Tooltip("Number of attempts to find a valid random point each time we need one. More attempts = better chance to find a point, but worse performance.")]
        [SerializeField, Min(1)] private int tries = 100;

        [Header("Path")]
        [Tooltip("Waypoints visited in order (Path mode). Empty slots are skipped.")]
        [SerializeField] private Transform[] points;

        [Tooltip("When using a path, defines how the agent moves through the points.")]
        [SerializeField] private PathMode pathMode = PathMode.Loop;

        [Tooltip("Teleport the agent onto the first waypoint the first time it activates, instead of walking there from where it was placed. Applied once per lifetime: re-enabling or resuming movement does not teleport again.")]
        [SerializeField] private bool startAtFirstPoint = false;

        [Header("Anti-Stuck")]
        [Tooltip("Randomize the NavMeshAgent avoidance priority on Awake so two agents never tie when avoiding each other (equal priorities can deadlock face-to-face agents). Disable if you assign explicit priorities.")]
        [SerializeField] private bool randomizeAvoidancePriority = true;

        [Tooltip("Seconds without actual movement (while pathing) before the agent is considered stuck and unsticks itself. 0 disables the watchdog.")]
        [SerializeField, Min(0f)] private float stuckTimeout = 1.5f;

        // Squared velocity below which the agent is considered idle (~0.01 units/s).
        private const float MovingEpsilonSqr = 0.0001f;

        // Distance below which a destination is considered reached.
        private const float ReachedThreshold = 0.15f;

        // Avoidance priority range used when randomizeAvoidancePriority is enabled.
        private const int AvoidancePriorityMin = 30;
        private const int AvoidancePriorityMax = 70;

        // Actual speed (units/s) below which the agent counts as motionless for the stuck watchdog.
        private const float StuckMinSpeed = 0.05f;

        // Max distance used to snap the first waypoint onto the NavMesh for the start teleport.
        private const float StartWarpSampleRadius = 1f;

        private NavMeshAgent _agent;

        private bool _movementEnabled = true;  // when false, patrol is frozen (see IMovementControl)
        private bool _needsDestination;        // deferred: pick a destination once the agent is valid
        private bool _pendingStartWarp;        // deferred: teleport onto the first waypoint once the NavMesh is available
        private float _waitTimer;      // time left before picking the next destination
        private bool _waiting;         // true when we reached a destination and are waiting

        private float _stuckTimer;     // time spent (almost) motionless while pathing
        private Vector3 _lastPosition; // position last frame, for actual-displacement detection

        private int _index = -1;       // current waypoint index
        private int _dir = 1;          // pingpong direction
        private bool _resumePoint;     // re-enabled mid-leg: the next destination is the current waypoint again
        private System.Predicate<int> _isValidPoint; // cached so path stepping does not allocate

        /// <summary>Sets up the agent for the plane the subclass works in (rotation, up axis).</summary>
        protected abstract void ConfigureAgent(NavMeshAgent agent);

        /// <summary>World-space random candidate: <paramref name="origin"/> moved by <paramref name="offset"/> in the subclass plane.</summary>
        protected abstract Vector3 RandomCandidate(Vector3 origin, Vector2 offset);

        /// <summary>True if <paramref name="point"/> is inside the optional patrol zone (always true without a zone).</summary>
        protected abstract bool IsInPatrolZone(Vector3 point);

        protected virtual void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _isValidPoint = IsValidPoint;

            ConfigureAgent(_agent);

            // Equal priorities make RVO avoidance symmetric: two converging agents can block
            // each other forever. Randomizing breaks the tie so one of them yields.
            if (randomizeAvoidancePriority)
                _agent.avoidancePriority = Random.Range(AvoidancePriorityMin, AvoidancePriorityMax + 1);

            // Set in Awake (not OnEnable) so the teleport happens once, never on re-enable.
            _pendingStartWarp = startAtFirstPoint && nextPointMode == NextPointMode.Path;
        }

        protected virtual void OnEnable()
        {
            // A deactivated agent loses its path: head back to the waypoint it was walking to instead of skipping it.
            _resumePoint = _index >= 0 && !_waiting;
            _waiting = false;
            _waitTimer = 0f;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            // The agent may not be on the NavMesh yet; defer the first destination to Update
            // (which is guarded by isOnNavMesh) instead of touching the agent here.
            _needsDestination = true;
        }

        protected virtual void Update()
        {
            // Runs before the isOnNavMesh guard: Warp can also place an agent spawned off-mesh.
            if (_pendingStartWarp)
                TryWarpToFirstPoint();

            if (!_agent.isOnNavMesh)
                return;

            // Frozen (e.g. during a dialogue): do not patrol or pick new destinations.
            if (!_movementEnabled)
                return;

            if (_needsDestination)
            {
                AcquireDestination();
                return;
            }

            // If we are waiting, count down and pick when done.
            if (_waiting)
            {
                _waitTimer -= Time.deltaTime;
                if (_waitTimer <= 0f)
                {
                    MUPLogger.Info("Wait over, picking next destination.");
                    _waiting = false;
                    AcquireDestination();
                }
                return;
            }

            if (HasReachedDestination(_agent, ReachedThreshold))
            {
                MUPLogger.Info("Reached destination, starting wait.");
                StartWait();
                return;
            }

            UpdateStuckWatchdog();
        }

        // Teleports the agent onto the first valid waypoint (empty slots skipped, like the path stepping)
        // so the patrol starts there instead of walking to it. Retried each frame until the NavMesh is loaded.
        private void TryWarpToFirstPoint()
        {
            int dir = 1;
            int first = points == null ? -1 : PathStepper.NextValidIndex(-1, points.Length, ToFollowMode(pathMode), ref dir, _isValidPoint);
            if (first < 0)
            {
                _pendingStartWarp = false;
                MUPLogger.Warning("startAtFirstPoint is enabled but no path point is assigned; starting from the placed position.", this);
                return;
            }

            Transform firstPoint = points[first];
            if (!NavMesh.SamplePosition(firstPoint.position, out NavMeshHit hit, StartWarpSampleRadius, _agent.areaMask))
            {
                // Agent already on a NavMesh: the mesh is loaded, so the waypoint itself is off-mesh. Give up.
                if (_agent.isOnNavMesh)
                {
                    _pendingStartWarp = false;
                    MUPLogger.Warning($"First path point {firstPoint.name} is off the NavMesh; starting from the placed position.", this);
                }
                return;
            }

            if (!_agent.Warp(hit.position))
                return;

            _pendingStartWarp = false;
            // The agent stands on the first valid point: the first destination becomes the next one.
            _index = first;
            _dir = dir;
            _lastPosition = transform.position;
            MUPLogger.Info($"Teleported onto first path point {firstPoint.name}.", this);
        }

        bool HasReachedDestination(NavMeshAgent agent, float threshold)
        {
            // remainingDistance is meaningless while the path is still being computed.
            if (agent.pathPending)
                return false;

            if (agent.remainingDistance > Mathf.Max(agent.stoppingDistance, threshold))
                return false;

            // Optional but strongly recommended
            if (agent.velocity.sqrMagnitude > 0.01f)
                return false;

            return true;
        }

        private void StartWait()
        {
            MUPLogger.Info("Starting wait timer.");
            _waitTimer = Random.Range(waitMin, waitMax);
            _waiting = true;
            _stuckTimer = 0f;
        }

        // Detects an agent kept motionless by other agents (RVO deadlock) and unsticks it.
        // Uses actual displacement, not desiredVelocity: a blocked agent still "wants" to move.
        private void UpdateStuckWatchdog()
        {
            Vector3 pos = transform.position;

            if (stuckTimeout <= 0f || _agent.pathPending || !_agent.hasPath)
            {
                _stuckTimer = 0f;
                _lastPosition = pos;
                return;
            }

            float minStep = StuckMinSpeed * Time.deltaTime;
            bool moved = (pos - _lastPosition).sqrMagnitude > minStep * minStep;
            _lastPosition = pos;
            _stuckTimer = moved ? 0f : _stuckTimer + Time.deltaTime;

            float tolerance = BlockedArrivalTolerance(_agent.stoppingDistance, ReachedThreshold, _agent.radius);
            switch (EvaluateStuck(_stuckTimer, stuckTimeout, _agent.remainingDistance, tolerance))
            {
                case StuckResolution.TreatAsArrived:
                    MUPLogger.Info($"Stuck near destination (remaining {_agent.remainingDistance:F2} <= tolerance {tolerance:F2}), treating as arrived.", this);
                    StartWait();
                    break;
                case StuckResolution.Repath:
                    MUPLogger.Info("Stuck en route, picking a new destination.", this);
                    _stuckTimer = 0f;
                    _needsDestination = true;
                    break;
            }
        }

        // Picks the next destination and makes sure the agent is allowed to move toward it
        // (clearing a lingering isStopped left by a previous Stop()).
        private void AcquireDestination()
        {
            _needsDestination = false;
            _stuckTimer = 0f;
            _lastPosition = transform.position;
            _agent.isStopped = false;
            PickNextDestination();
        }

        private void PickNextDestination()
        {
            if (nextPointMode == NextPointMode.Path)
                PickPathPoint();
            else
                PickRandomPoint();
        }

        private void PickPathPoint()
        {
            if (points == null || points.Length == 0)
            {
                _agent.ResetPath();
                MUPLogger.Warning($"No path points assigned for {GetType().Name}.", this);
                return;
            }

            // Shared rules with the NavMesh-free movers: skips empty slots, and a ping-pong bounce on
            // an empty end never targets the point the agent already stands on.
            bool resume = _resumePoint && _index < points.Length && IsValidPoint(_index);
            _resumePoint = false;
            if (!resume)
                _index = PathStepper.NextValidIndex(_index, points.Length, ToFollowMode(pathMode), ref _dir, _isValidPoint);
            if (_index < 0)
            {
                _agent.ResetPath();
                MUPLogger.Warning($"All path points are null for {GetType().Name}.", this);
                return;
            }

            // Try to set this waypoint as destination
            Vector3 target = points[_index].position;
            _agent.SetDestination(target);
        }

        /// <summary>
        /// Pure waypoint index stepper, shared with the NavMesh-free movers (<see cref="PathStepper.NextIndex"/>).
        /// <paramref name="pointCount"/> &lt;= 0 returns -1; a single point always returns 0; an
        /// out-of-range index restarts at 0. A seed of -1 yields the first waypoint (index 0) for both modes.
        /// </summary>
        internal static int NextIndex(int currentIndex, int pointCount, PathMode mode, ref int pingPongDirection) =>
            PathStepper.NextIndex(currentIndex, pointCount, ToFollowMode(mode), ref pingPongDirection);

        private static PathFollowMode ToFollowMode(PathMode mode) =>
            mode == PathMode.PingPong ? PathFollowMode.PingPong : PathFollowMode.Loop;

        private bool IsValidPoint(int index) => points[index] != null;

#if UNITY_EDITOR
        private const float GizmoPointRadius = 0.2f;

        // Draws the waypoint path (Path mode): numbered points, segments, and the closing leg in Loop.
        protected virtual void OnDrawGizmosSelected()
        {
            if (nextPointMode != NextPointMode.Path || points == null)
                return;

            Transform first = null;
            Transform previous = null;
            for (int i = 0; i < points.Length; i++)
            {
                Transform point = points[i];
                if (point == null)
                    continue;

                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(point.position, GizmoPointRadius);
                UnityEditor.Handles.Label(point.position + Vector3.up * GizmoPointRadius, i.ToString());

                Gizmos.color = Color.cyan;
                if (previous != null)
                    Gizmos.DrawLine(previous.position, point.position);

                if (first == null)
                    first = point;
                previous = point;
            }

            if (pathMode == PathMode.Loop && first != null && previous != first)
                Gizmos.DrawLine(previous.position, first.position);
        }
#endif

        internal enum StuckResolution { NotStuck, TreatAsArrived, Repath }

        /// <summary>
        /// Pure stuck-decision rule. A non-positive <paramref name="stuckTimeout"/> disables the
        /// watchdog. Once the timer reaches the timeout: within tolerance of the destination the
        /// agent counts as arrived (patrol continues), otherwise it should re-pick a destination.
        /// An infinite remaining distance (invalid/partial path) therefore resolves to Repath.
        /// </summary>
        internal static StuckResolution EvaluateStuck(float stuckTimer, float stuckTimeout, float remainingDistance, float blockedArrivalTolerance)
        {
            if (stuckTimeout <= 0f || stuckTimer < stuckTimeout)
                return StuckResolution.NotStuck;

            return remainingDistance <= blockedArrivalTolerance
                ? StuckResolution.TreatAsArrived
                : StuckResolution.Repath;
        }

        /// <summary>
        /// Distance from the destination under which a blocked agent counts as arrived: the normal
        /// arrival band plus two agent radii (a same-size blocker camped on the destination keeps
        /// the remaining distance plateaued at roughly two radii).
        /// </summary>
        internal static float BlockedArrivalTolerance(float stoppingDistance, float reachedThreshold, float agentRadius)
            => Mathf.Max(stoppingDistance, reachedThreshold) + 2f * agentRadius;

        private void PickRandomPoint()
        {
            Vector3 origin = transform.position;
            int mask = _agent.areaMask;
            float minHop = Mathf.Min(randomRadiusMin, randomRadiusMax);

            for (int i = 0; i < tries; i++)
            {
                // Candidate = a potential destination (not validated yet)
                Vector2 rnd = Random.insideUnitCircle * Random.Range(randomRadiusMin, randomRadiusMax);
                // Last tries: any length, for a patrol zone smaller than the minimum radius.
                if (i <= tries / 2)
                    rnd = AtLeast(rnd, minHop);
                Vector3 candidate = RandomCandidate(origin, rnd);

                // Snap candidate onto NavMesh within sampleRadius
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, sampleRadius, mask))
                    continue;

                if (!IsInPatrolZone(hit.position))
                    continue;

                // Reject points too close to the NavMesh border
                if (NavMesh.FindClosestEdge(hit.position, out NavMeshHit edgeHit, mask))
                {
                    if (edgeHit.distance < _agent.radius )
                    {
                        continue;
                    }
                }

                if (_agent.SetDestination(hit.position))
                    return;
            }
            MUPLogger.Warning($"Failed to find a valid random destination for {GetType().Name}.", this);
            _agent.ResetPath();
        }

        /// <summary>Pure hop rule: <paramref name="offset"/> lengthened to <paramref name="minLength"/> when shorter.</summary>
        internal static Vector2 AtLeast(Vector2 offset, float minLength) =>
            offset.sqrMagnitude < minLength * minLength ? offset.normalized * minLength : offset;

        // ---- IMovementControl -----------------------------------------

        /// <inheritdoc />
        public bool MovementEnabled => _movementEnabled;

        /// <inheritdoc />
        public bool IsMoving => _agent != null && _agent.hasPath && _agent.velocity.sqrMagnitude > MovingEpsilonSqr;

        /// <inheritdoc />
        public void SetMovementEnabled(bool enabled)
        {
            if (_movementEnabled == enabled)
                return;

            _movementEnabled = enabled;

            if (!enabled)
            {
                // Pause, not Stop(): keep the path, the wait timer and the current waypoint so the
                // patrol carries on where it left off (a dialogue must not change the agent's route).
                if (_agent != null && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                    _agent.velocity = Vector3.zero; // otherwise the agent brakes over its acceleration and glides
                }
                return;
            }

            _stuckTimer = 0f;
            if (_agent != null)
            {
                _lastPosition = transform.position;
                if (_agent.isOnNavMesh)
                    _agent.isStopped = false;
            }

            // Nothing to resume (stopped by Stop(), or never had a destination): pick one,
            // deferred so it works even if the agent is briefly off-mesh.
            if (NeedsNewDestinationOnResume(_waiting, _agent != null && (_agent.hasPath || _agent.pathPending)))
                _needsDestination = true;
        }

        /// <summary>
        /// Pure resume rule: an agent that was waiting at a waypoint or was walking a path resumes it;
        /// only an agent with neither picks a new destination.
        /// </summary>
        internal static bool NeedsNewDestinationOnResume(bool waiting, bool hasPathOrPending)
            => !waiting && !hasPathOrPending;

        /// <summary>
        /// Interrupts the current path immediately. While movement stays enabled the agent
        /// resumes patrol after its normal wait; use <see cref="SetMovementEnabled"/> with
        /// <c>false</c> for a durable freeze that keeps the current path.
        /// </summary>
        public void Stop()
        {
            _waiting = false;
            _waitTimer = 0f;
            _stuckTimer = 0f;
            _needsDestination = false;

            if (_agent == null || !_agent.isOnNavMesh)
                return;

            _agent.isStopped = true;
            _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }
    }
}
