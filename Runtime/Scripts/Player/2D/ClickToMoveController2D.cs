using System;
using MyUnityPackage.Toolkit;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// 2D click-to-move controller driving a <see cref="NavMeshAgent"/> from click input.
    /// Implements <see cref="IPlayerController2D"/> so consumers can pilot the player at
    /// runtime (enable/disable input, stop, pause/resume, move or teleport by code) without
    /// touching the agent directly. Disabling the component via <see cref="Behaviour.enabled"/>
    /// still unsubscribes from input as before (backward compatible).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public class ClickToMoveController2D : MonoBehaviour, IPlayerController2D
    {
        [Tooltip("Max distance allowed to \"snap\" the click point onto the NavMesh")]
        [SerializeField] private float sampleRadius = 1.0f;
        [Tooltip("Optional: raised (in addition to the C# event) when a path completes naturally")]
        [SerializeField] private UnityEvent onDestinationReachedEvent;
        [Tooltip("Ignores clicks caught by UI (buttons, panels, the tutorial's dim layer) so they never move the player. " +
                 "World objects reached through a Physics2DRaycaster do not block.")]
        [SerializeField] private bool ignoreClicksOverUI = true;

        [Header("Options")]
        [Tooltip("Starts frozen: clicks are ignored until SetMovementEnabled(true) is called (e.g. once an intro or a tutorial shows).")]
        [SerializeField] private bool startWithMovementDisabled;
        [Tooltip("Hold to move: while the click/touch stays down, the destination follows the pointer. Needs an input that raises " +
                 "IPlayerMovement.OnClickHeld (the sample's PlayerMovementInput does). Only a press that was a valid move starts it.")]
        [SerializeField] private bool followPointerWhileHeld;
        [Tooltip("Hold to move: minimum time between two destination updates, in seconds (avoids repathing every frame).")]
        [SerializeField, Min(0.02f)] private float holdRepathInterval = 0.15f;
        [Tooltip("Optional marker prefab shown at the destination of each player click, hidden on arrival, stop or freeze. " +
                 "Instantiated at start, outside the player's hierarchy so it does not follow the player.")]
        [SerializeField] private GameObject destinationMarkerPrefab;

        // Squared velocity below which the agent is considered idle (~0.01 units/s).
        private const float MovingEpsilonSqr = 0.0001f;

        private IPlayerMovement input;
        private NavMeshAgent agent;
        private Camera mainCamera;
        private GameObject destinationMarker;

        private bool movementEnabled = true;
        private bool hasActiveDestination;
        private bool holdActive;        // the current press was a valid move: holding it keeps steering
        private float nextHoldRepathTime;

        /// <inheritdoc />
        public bool MovementEnabled => movementEnabled;

        /// <inheritdoc />
        public bool IsMoving => agent != null && agent.hasPath && agent.velocity.sqrMagnitude > MovingEpsilonSqr;

        /// <inheritdoc />
        public event Action OnDestinationReached;

        private void Awake()
        {
            input = GetComponent<IPlayerMovement>();
            agent = GetComponent<NavMeshAgent>();
            mainCamera = Camera.main;

            // 2D-friendly agent setup
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.angularSpeed = 0f;

            // Never re-enable here: SetMovementEnabled(false) may have been called before Awake.
            if (startWithMovementDisabled)
                movementEnabled = false;

            CreateMarker();
        }

        private void CreateMarker()
        {
            if (destinationMarkerPrefab == null)
                return;

            // Not parented to the player: the marker stays where the player clicked.
            destinationMarker = Instantiate(destinationMarkerPrefab);
            destinationMarker.name = $"{destinationMarkerPrefab.name} ({name})";
            destinationMarker.SetActive(false);
        }

        private void OnDestroy()
        {
            if (destinationMarker != null)
                Destroy(destinationMarker);
        }

        private void OnEnable()
        {
            if (input == null)
            {
                MUPLogger.Error("Input source does not implement IPlayerMovement.", this);
                return;
            }

            // Subscribe to click input events
            input.OnClickPressed += handleClickInput;
            input.OnClickHeld += handleClickHeld;
        }

        void OnDisable()
        {
            HideMarker();
            holdActive = false;

            // A deactivated agent loses its path: without this, the idle agent would count as arrived on reactivation.
            // Only the component disabled: the agent keeps walking and its arrival is still reported.
            if (!gameObject.activeInHierarchy)
                hasActiveDestination = false;

            if (input == null) return;

            input.OnClickPressed -= handleClickInput;
            input.OnClickHeld -= handleClickHeld;
        }

        private void Update()
        {
            // Fire OnDestinationReached once when a commanded/clicked path completes naturally.
            if (!hasActiveDestination || agent == null || !agent.isOnNavMesh)
                return;

            if (!agent.pathPending
                && agent.remainingDistance <= agent.stoppingDistance
                && agent.velocity.sqrMagnitude <= MovingEpsilonSqr)
            {
                hasActiveDestination = false;
                HideMarker();
                OnDestinationReached?.Invoke();
                onDestinationReachedEvent?.Invoke();
            }
        }

        private void handleClickInput(Vector2 screenPos)
        {
            // A new press decides whether holding it will keep steering.
            holdActive = TryMoveToScreenPoint(screenPos);
            nextHoldRepathTime = Time.time + holdRepathInterval;
        }

        private void handleClickHeld(Vector2 screenPos)
        {
            if (!followPointerWhileHeld || !holdActive || Time.time < nextHoldRepathTime)
                return;

            nextHoldRepathTime = Time.time + holdRepathInterval;
            // A held pointer over UI or off the NavMesh skips this update but keeps the hold.
            TryMoveToScreenPoint(screenPos);
        }

        // Click/hold to destination. False when the click is ignored (frozen, over UI, off the NavMesh).
        private bool TryMoveToScreenPoint(Vector2 screenPos)
        {
            // Ignore click input while movement is disabled (e.g. during a dialogue).
            if (!movementEnabled || !EnsureCamera())
                return false;

            if (agent == null || !agent.isOnNavMesh)
                return false;

            if (ignoreClicksOverUI && UIPointer.IsOverUI(screenPos))
                return false;

            // Orthographic camera + flat world (z=0): the point under the click is a direct read,
            // no physics involved. The NavMesh alone decides what's reachable.
            Vector3 world = mainCamera.ScreenToWorldPoint(screenPos);
            world.z = 0f;

            // Snap the point onto the NavMesh and move the agent
            if (!NavMesh.SamplePosition(world, out NavMeshHit navHit, sampleRadius, agent.areaMask))
                return false;

            agent.isStopped = false;
            agent.SetDestination(navHit.position);
            hasActiveDestination = true;
            ShowMarker(navHit.position);
            return true;
        }

        private void ShowMarker(Vector3 position)
        {
            // Destroyed with the scene it was created in when the player outlives it.
            if (destinationMarker == null)
                CreateMarker();
            if (destinationMarker == null)
                return;

            destinationMarker.transform.position = position;
            destinationMarker.SetActive(true);
        }

        private void HideMarker()
        {
            if (destinationMarker != null)
                destinationMarker.SetActive(false);
        }

        /// <summary>
        /// Overrides the camera used to convert clicks to world rays. Useful when the main
        /// camera is created/replaced at runtime (additive scenes, camera swaps).
        /// </summary>
        /// <param name="camera">Camera used for click raycasts. If null, falls back to <see cref="Camera.main"/>.</param>
        public void SetCamera(Camera camera)
        {
            mainCamera = camera;
        }

        // Lazily (re)resolve the main camera so clicks keep working if it was recreated.
        private bool EnsureCamera()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            return mainCamera != null;
        }

        // ---- IPlayerController2D control API ----------------------------

        /// <inheritdoc />
        public void SetMovementEnabled(bool enabled)
        {
            if (movementEnabled == enabled)
                return;

            movementEnabled = enabled;

            // Disabling movement must freeze the player immediately (no glide to last click).
            if (!enabled)
                Stop();
        }

        /// <inheritdoc />
        [ContextMenu("Stop")]
        public void Stop()
        {
            hasActiveDestination = false;
            holdActive = false;
            HideMarker();

            if (agent == null || !agent.isOnNavMesh)
                return;

            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero; // otherwise the agent brakes over its acceleration and glides
        }

        /// <inheritdoc />
        public void MoveTo(Vector3 worldPosition)
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            if (NavMesh.SamplePosition(worldPosition, out NavMeshHit navHit, sampleRadius, agent.areaMask))
            {
                agent.isStopped = false;
                agent.SetDestination(navHit.position);
                hasActiveDestination = true;
                // A destination set by code replaces the player's: its marker and hold no longer apply.
                holdActive = false;
                HideMarker();
            }
        }

        /// <inheritdoc />
        public void Warp(Vector3 worldPosition)
        {
            if (agent == null)
                return;

            // The teleport cancels any active path without firing OnDestinationReached.
            hasActiveDestination = false;
            holdActive = false;
            HideMarker();

            // Snap onto the NavMesh when possible so the agent stays valid after teleport.
            Vector3 target = NavMesh.SamplePosition(worldPosition, out NavMeshHit navHit, sampleRadius, agent.areaMask)
                ? navHit.position
                : worldPosition;

            agent.Warp(target);
        }

        /// <inheritdoc />
        public void Pause()
        {
            if (agent == null || !agent.isOnNavMesh)
                return;

            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        /// <inheritdoc />
        public void Resume()
        {
            if (agent != null && agent.isOnNavMesh)
                agent.isStopped = false;
        }

        // Toggle helper for quick testing from the component context menu (play mode).
        [ContextMenu("Toggle Movement")]
        private void ToggleMovementContext() => SetMovementEnabled(!movementEnabled);

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (agent == null || !agent.hasPath)
                return;

            // Destination marker
            Gizmos.color = movementEnabled ? Color.green : Color.red;
            Gizmos.DrawWireSphere(agent.destination, 0.2f);

            // Path corners
            Vector3[] corners = agent.path.corners;
            for (int i = 1; i < corners.Length; i++)
                Gizmos.DrawLine(corners[i - 1], corners[i]);
        }
#endif
    }
}
