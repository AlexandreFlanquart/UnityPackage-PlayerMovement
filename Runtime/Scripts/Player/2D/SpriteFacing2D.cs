using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Orients a sprite toward its travel heading, for art with a single looping clip and no
    /// direction blend tree. FlipX mirrors side-view art left/right with a hysteresis so it does not
    /// flicker on near-vertical legs or at the top of a curve; RotateToHeading turns top-down art
    /// toward the heading at a capped turn rate. The facing is kept while the mover waits.
    /// The heading comes from the <see cref="PathMover2D"/> on this GameObject, a parent or a child (exact,
    /// e.g. the spline tangent); otherwise from the renderer's smoothed displacement — so it also works on
    /// NavMesh agents, Rigidbody2D players, SplineAnimate, tweens or a Timeline.
    /// Can sit on the prefab root next to the mover: it orients the renderer, not its own transform.
    /// Optionally starts the renderer's Animator at a random point of its clip (flocks out of sync).
    /// Runs in LateUpdate, after the movers.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Controller/2D/Sprite Facing 2D")]
    public sealed class SpriteFacing2D : MonoBehaviour
    {
        /// <summary>How the sprite follows its heading.</summary>
        public enum FacingMode
        {
            /// <summary>Mirror the sprite horizontally (side-view art).</summary>
            FlipX = 0,

            /// <summary>Rotate the renderer's transform around Z toward the heading (top-down art).</summary>
            RotateToHeading = 1
        }

        [Tooltip("FlipX: mirror side-view art to face its horizontal heading (profile bird, single-clip walker). RotateToHeading: turn top-down art toward its heading (bird seen from above, fish, vehicle).")]
        [SerializeField] private FacingMode mode = FacingMode.FlipX;

        [Tooltip("Renderer to orient. Empty = the SpriteRenderer on this GameObject, else the first one under the mover's Body, else the first one in its children (assign it explicitly when other sprites sit in the hierarchy). FlipX flips it; RotateToHeading rotates ITS transform, so this component can sit on the prefab root.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Flip X")]
        [Tooltip("Tick if the source art faces right, untick if it faces left.")]
        [SerializeField] private bool artFacesRight = true;

        [Tooltip("Horizontal share of the heading (0..1) needed before the sprite flips. Higher = fewer flips on near-vertical paths.")]
        [SerializeField, Range(0f, 0.95f)] private float flipThreshold = 0.25f;

        [Header("Rotate To Heading")]
        [Tooltip("Angle in degrees the source art points toward: 0 = right, 90 = up, 180 = left, -90 = down.")]
        [SerializeField] private float artForwardAngle = 0f;

        [Tooltip("Max turn rate in degrees per second. 0 = snap instantly to the heading.")]
        [SerializeField, Min(0f)] private float turnSpeed = 360f;

        [Header("Animation")]
        [Tooltip("Start the sprite's Animator at a random point of its clip, so copies of this prefab (a flock) do not animate in sync. Applied once, at Start.")]
        [SerializeField] private bool randomizeAnimationStart = false;

        // Speed (units/s) below which the heading is ignored and the current facing kept.
        private const float SpeedEpsilon = 0.01f;

        // Exponential smoothing rate (1/s) of the displacement fallback: frame-time jitter must not flip the sprite.
        private const float DisplacementSmoothingRate = 15f;

        // One-frame displacement (world units) above which the move is a teleport, ignored by the displacement fallback.
        private const float TeleportDistance = 1f;

        // Animator.Play with a state hash of 0 keeps the current state and only changes its time.
        private const int CurrentStateHash = 0;
        private const int BaseLayer = 0;

        private PathMover2D _mover;      // exact velocity source; null = measure the displacement
        private Transform _target;       // rotated transform: the renderer's, or this one without renderer
        private Vector3 _lastPosition;   // displacement fallback
        private Vector2 _smoothedVelocity;
        private bool _facingRight;

        /// <summary>Facing mode, switchable at runtime.</summary>
        public FacingMode Mode
        {
            get => mode;
            set => mode = value;
        }

        /// <summary>True while the sprite faces right (FlipX mode).</summary>
        public bool FacingRight => _facingRight;

        private void Awake()
        {
            // Parents first (mover on the prefab root), then children (this component above the mover).
            _mover = GetComponentInParent<PathMover2D>();
            if (_mover == null)
                _mover = GetComponentInChildren<PathMover2D>();

            if (spriteRenderer == null)
                spriteRenderer = ResolveRenderer();
            if (spriteRenderer == null)
                MUPLogger.Warning($"SpriteFacing2D on {name} found no SpriteRenderer: FlipX does nothing and RotateToHeading turns {name} itself.", this);

            _target = spriteRenderer != null ? spriteRenderer.transform : transform;
            _lastPosition = _target.position;

            _facingRight = spriteRenderer != null && spriteRenderer.flipX ? !artFacesRight : artFacesRight;
        }

        // Own renderer first. On a prefab root, search the mover's Body rather than every child: the
        // path is a sibling of Body and its waypoint markers are SpriteRenderers too.
        private SpriteRenderer ResolveRenderer()
        {
            SpriteRenderer own = GetComponent<SpriteRenderer>();
            if (own != null)
                return own;

            if (_mover != null && _mover.Body.IsChildOf(transform))
            {
                SpriteRenderer bodyRenderer = _mover.Body.GetComponentInChildren<SpriteRenderer>();
                if (bodyRenderer != null)
                    return bodyRenderer;
            }

            return GetComponentInChildren<SpriteRenderer>();
        }

        private void Start()
        {
            // In Start, not Awake: the Animator has entered its default state by then.
            if (randomizeAnimationStart)
                RandomizeAnimationStart();
        }

        private void RandomizeAnimationStart()
        {
            Animator animator = spriteRenderer != null ? spriteRenderer.GetComponent<Animator>() : null;
            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            if (animator == null || animator.runtimeAnimatorController == null)
            {
                MUPLogger.Warning($"SpriteFacing2D on {name}: Randomize Animation Start is ticked but no Animator with a controller was found.", this);
                return;
            }

            float normalizedTime = Random.value;
            animator.Play(CurrentStateHash, BaseLayer, normalizedTime);
            MUPLogger.Info($"SpriteFacing2D on {name}: animation starts at {normalizedTime * 100f:F0}% of its cycle.", this);
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            Vector2 velocity = ReadVelocity(deltaTime);
            float speed = velocity.magnitude;
            if (speed < SpeedEpsilon)
                return;

            Vector2 heading = velocity / speed;
            if (mode == FacingMode.FlipX)
                ApplyFlip(heading.x);
            else
                ApplyRotation(heading, deltaTime);
        }

        // The mover's exact velocity when there is one (zero while it waits, so the facing is kept);
        // otherwise the renderer's displacement, smoothed.
        private Vector2 ReadVelocity(float deltaTime)
        {
            if (_mover)
                return _mover.Velocity;

            Vector3 position = _target.position;
            Vector2 delta = position - _lastPosition;
            _lastPosition = position;

            // A teleport (warp, respawn) is not a heading: skip it rather than let it dominate the smoothing.
            if (deltaTime <= 0f || IsTeleport(delta, TeleportDistance))
                return _smoothedVelocity;

            _smoothedVelocity = Vector2.Lerp(_smoothedVelocity, delta / deltaTime, 1f - Mathf.Exp(-DisplacementSmoothingRate * deltaTime));
            return _smoothedVelocity;
        }

        private void ApplyFlip(float headingX)
        {
            if (spriteRenderer == null)
                return;

            bool facingRight = ResolveFacingRight(_facingRight, headingX, flipThreshold);
            if (facingRight == _facingRight)
                return;

            _facingRight = facingRight;
            spriteRenderer.flipX = facingRight != artFacesRight;
        }

        private void ApplyRotation(Vector2 heading, float deltaTime)
        {
            float target = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - artForwardAngle;
            float current = _target.eulerAngles.z;
            float angle = turnSpeed > 0f ? Mathf.MoveTowardsAngle(current, target, turnSpeed * deltaTime) : target;
            _target.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>
        /// Pure flip rule with hysteresis: turns right above <paramref name="threshold"/>, left below
        /// its opposite, and keeps <paramref name="currentlyRight"/> in between.
        /// </summary>
        internal static bool ResolveFacingRight(bool currentlyRight, float headingX, float threshold)
        {
            if (headingX > threshold)
                return true;
            if (headingX < -threshold)
                return false;
            return currentlyRight;
        }

        /// <summary>True if a one-frame <paramref name="delta"/> is longer than <paramref name="teleportDistance"/>.</summary>
        internal static bool IsTeleport(Vector2 delta, float teleportDistance) => delta.sqrMagnitude > teleportDistance * teleportDistance;
    }
}
