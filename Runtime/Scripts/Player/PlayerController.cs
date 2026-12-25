using System;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// 3D first/third-person controller on a <see cref="CharacterController"/>: camera-relative movement,
    /// custom gravity and drag, jump. Implements <see cref="IMovementControl"/> so game code can freeze it
    /// (dialogue, cutscene, tutorial) like the 2D movers: while disabled, movement and jump input are
    /// ignored and the lateral speed is zero, but gravity still applies and the camera look stays active.
    /// </summary>
    [DefaultExecutionOrder(-1)]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerState))]
    [RequireComponent(typeof(PlayerAnimation))]
    public class PlayerController : MonoBehaviour, IMovementControl
    {
        [Header("Components")]
        [SerializeField] private Camera playerCamera;
        private PlayerState playerState;
        private  IPlayerMovement inputManager;
        private CharacterController characterController;

        [Header("Variable")]
        [SerializeField]private float walkSpeed = 2;
        [SerializeField]private float walkAcceleration = 25;
        [SerializeField]private float runSpeed =4;
        [SerializeField]private float runAcceleration=35;
        [SerializeField]private float sprintSpeed =7;
        [SerializeField]private float sprintAcceleration=50;
        [SerializeField]private float inAirAcceleration = 25f;
        
    
        [SerializeField]private float gravity=25;
        [SerializeField]private float jumpForce=1;
        [SerializeField]private float drag = 20;
        [SerializeField]private float inAirDrag;
        
        private float antiBump ;
        bool isGrounded = false;
        private bool jumpedLastFrame;
        private float verticalVelocity;
        private float stepOffset;
        [SerializeField] private LayerMask groundLayer; 
        [Header("Camera")]
        public float lookSenseHorizontal = 0.1f;
        public float lookSenseVertical = 0.1f;
        public float lookLimitVertical = 89f;

        public float movingThreshold= 0.01f;
        private float cameraPitch;
  
        [Header("EventValue")]
        private Vector2 moveInputValue;    
        private Vector2 lookInputValue;    
        private bool sprintHeld;            // input
        private bool isSprinting = false;   // current state
        private bool isWalking = false;

        private bool movementEnabled = true;
        private bool stopRequested;

        // Movement input actually applied: the raw input stays buffered while frozen (the Input System only
        // sends value changes), so a key held through the freeze works again once movement is re-enabled.
        private Vector2 EffectiveMoveInput => movementEnabled ? moveInputValue : Vector2.zero;

        void Awake()
        {
            inputManager = GetComponent<IPlayerMovement>();
            playerState = GetComponent<PlayerState>();
            characterController = GetComponent<CharacterController>();   
        
            antiBump = sprintSpeed;
            stepOffset = characterController.stepOffset;

            //Event
            inputManager.OnJumpPressed += Jump;
            inputManager.OnMoveEvent += Move;
            inputManager.OnLookEvent += Look;
            inputManager.OnSprintStarted += StartSprint;
            inputManager.OnSprintCanceled += CancelSprint;
            playerState.OnStateChanged += StateChanged;
        }
        // Update is called once per frame
        void Update()
        {
            // Airborne from the takeoff frame: ground drag and run speed would cut a sprint for the whole jump.
            isGrounded = !jumpedLastFrame && IsGrounded();
            UpdateState();
            UpdateMovement();
        }

        private void UpdateState()
        {    
            // On the takeoff frame the controller has not moved up yet: the jump itself decides, not the velocity.
            if(jumpedLastFrame || (!isGrounded && characterController.velocity.y>0f))
            {
                playerState.SetPlayerState(EPlayerState.Jump);
                jumpedLastFrame = false;
                characterController.stepOffset = 0f;
            }
            else if (!isGrounded)
            {
                playerState.SetPlayerState(EPlayerState.Fall);
                characterController.stepOffset = 0f;
            }
            else
            {
                //Different state
                bool canRun = CanRun();
                bool isMovementInput = EffectiveMoveInput != Vector2.zero;
                bool isMovingLaterally = IsMovingLaterally();
                bool isSprinting_ = sprintHeld && isMovingLaterally;
                bool isWalking_ = !canRun && isMovingLaterally ;

                EPlayerState lateralState = isWalking_ ? EPlayerState.Walk :
                                        isSprinting_? EPlayerState.Sprint :
                                        isMovingLaterally || isMovementInput? EPlayerState.Run: EPlayerState.Idle;

                playerState.SetPlayerState(lateralState);
                characterController.stepOffset = stepOffset;
            }          
        }
     
        private void UpdateMovement()
        {
            //Vertical
            verticalVelocity -= gravity*Time.deltaTime;
            if(isGrounded && verticalVelocity<0)
                verticalVelocity = -antiBump;
        
            //Lateral
            float lateralAcceleration = !isGrounded ? inAirAcceleration :
                                isWalking? walkAcceleration : 
                                isSprinting ? sprintAcceleration : runAcceleration;

            float clampLateralMagnitude = !isGrounded ? sprintSpeed :
                                        isWalking ? walkSpeed : 
                                        isSprinting ? sprintSpeed : runSpeed;

            Vector3 cameraForwardXZ = new Vector3(playerCamera.transform.forward.x,0,playerCamera.transform.forward.z).normalized;
            Vector3 cameraRightXZ =new Vector3(playerCamera.transform.right.x,0,playerCamera.transform.right.z).normalized;
            Vector2 moveInput = EffectiveMoveInput;
            Vector3 movementDirection = cameraRightXZ * moveInput.x + cameraForwardXZ * moveInput.y;

            Vector3 movementDelta = movementDirection * lateralAcceleration * Time.deltaTime;

            // Frozen or stopped: start from no lateral speed instead of gliding on the last velocity.
            Vector3 baseVelocity = characterController.velocity;
            if (!movementEnabled || stopRequested)
            {
                baseVelocity.x = 0f;
                baseVelocity.z = 0f;
                stopRequested = false;
            }
            Vector3 newVelocity = baseVelocity + movementDelta;

            // Add drag to player
            float dragMagnitude = isGrounded ? drag : inAirDrag;
            Vector3 currentDrag = newVelocity.normalized * dragMagnitude * Time.deltaTime;

            newVelocity = (newVelocity.magnitude > dragMagnitude * Time.deltaTime) ? newVelocity - currentDrag : Vector3.zero;
            newVelocity = Vector3.ClampMagnitude(new Vector3(newVelocity.x, 0f, newVelocity.z), clampLateralMagnitude);
            newVelocity.y += verticalVelocity;
            newVelocity = !isGrounded ? HandleSteepWalls(newVelocity) : newVelocity;
            //print(newVelocity);
            // Move character (Unity suggests only calling this once per tick)
            characterController.Move(newVelocity * Time.deltaTime);
        
        }

        private Vector3 HandleSteepWalls(Vector3 velocity)
        {
            Vector3 normal = CharacterControllerUtils.GetNormalWithSphereCast(characterController,groundLayer);
            float angle = Vector3.Angle(normal,Vector3.up);

            bool validAngle = angle <= characterController.slopeLimit;
            if(!validAngle && verticalVelocity <0f)
            {
                velocity = Vector3.ProjectOnPlane(velocity,normal);
            }

            return velocity;
        }
        private bool CanRun() => EffectiveMoveInput.y >= Mathf.Abs(EffectiveMoveInput.x);
        private bool IsMovingLaterally()
        {
            Vector3 lateralVelocity = new Vector3(characterController.velocity.x, 0, characterController.velocity.z);

            return lateralVelocity.magnitude > movingThreshold;
        }

        // ---- IMovementControl -----------------------------------------

        /// <inheritdoc />
        public bool MovementEnabled => movementEnabled;

        /// <inheritdoc />
        public bool IsMoving => characterController != null && IsMovingLaterally();

        /// <inheritdoc />
        public void SetMovementEnabled(bool enabled)
        {
            if (movementEnabled == enabled)
                return;

            movementEnabled = enabled;

            if (!enabled)
                Stop();
        }

        /// <inheritdoc />
        /// <remarks>Cancels the lateral speed on the next update; gravity and a held movement input still apply.</remarks>
        public void Stop()
        {
            stopRequested = true;
        }
#region GROUNDED_FUNCTION
        private bool IsGrounded()
        {
            bool grounded = playerState.IsGrounded() ? IsGroundedWhileGrounded() : IsGroundedWhileAirborne();
            return grounded;

        }
        private bool IsGroundedWhileAirborne()
        {
            Vector3 normal = CharacterControllerUtils.GetNormalWithSphereCast(characterController,groundLayer);
            float angle = Vector3.Angle(normal,Vector3.up);
            bool validAngle = angle <= characterController.slopeLimit;
            return characterController.isGrounded && validAngle;
        }
        private bool IsGroundedWhileGrounded()
        {
            Vector3 spherePos = new Vector3(transform.position.x,transform.position.y - characterController.radius,transform.position.z);
        
            bool grounded = Physics.CheckSphere(spherePos,characterController.radius,groundLayer,QueryTriggerInteraction.Ignore);
            return grounded;
        }
#endregion
        

#region EVENT_FUNCTION
        void StartSprint() => sprintHeld = true;
        void CancelSprint() => sprintHeld = false;
        void Move(Vector2 value)
        {
            moveInputValue = value;
        }
        void Look(Vector2 value)
        {
            lookInputValue = value;


            // From the current rotation: a player placed or turned by game code keeps its heading.
            float yaw = transform.eulerAngles.y + lookSenseHorizontal * lookInputValue.x;
            cameraPitch = Mathf.Clamp(cameraPitch-lookSenseVertical * lookInputValue.y,-lookLimitVertical,lookLimitVertical);

            transform.rotation = Quaternion.Euler(0,yaw,0);
            playerCamera.transform.rotation = Quaternion.Euler(cameraPitch,yaw,0);
        
        }
        void Jump()
        {
            // Still subscribed while disabled: without this, every press would be stored for the re-enable.
            if (!enabled || !movementEnabled)
                return;

            if(playerState.IsGrounded())
            {
                verticalVelocity = (float)Math.Sqrt(jumpForce*3*gravity);
                jumpedLastFrame = true;
            }
        }
        void StateChanged()
        {
            isSprinting = playerState.GetPlayerState() == EPlayerState.Sprint;
            isWalking = playerState.GetPlayerState() == EPlayerState.Walk;
        }
#endregion
    }

}