using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Third-person platformer controller built on CharacterController.
    /// Pivot is at the feet. Features: camera-relative movement, coyote time, jump buffering,
    /// variable jump height, double jump power-up, bounce, and riding moving platforms.
    /// Runs after platforms (execution order) so platform deltas are up to date.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(50)]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public float moveSpeed = 6.5f;
        public float groundAcceleration = 45f;
        [Range(0f, 1f)] public float airControl = 0.65f;
        public float turnSpeed = 720f;

        [Header("Jump")]
        public float jumpHeight = 1.7f;
        public float gravity = -25f;
        public float fallGravityMultiplier = 1.4f;
        public float lowJumpGravityMultiplier = 2.5f;   // applied while rising with jump released
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.12f;
        public float maxFallSpeed = -30f;

        [Header("References")]
        public Transform cameraTransform;

        public bool InputEnabled { get; set; } = true;
        public bool IsGrounded { get; private set; }
        public Platform CurrentPlatform { get; private set; }
        public bool HasDoubleJump => Time.time < doubleJumpUntil;
        public float DoubleJumpRemaining => Mathf.Max(0f, doubleJumpUntil - Time.time);
        public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;

        CharacterController controller;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float lastGroundedTime = -10f;
        float lastJumpPressedTime = -10f;
        bool usedGroundJump;
        int airJumpsUsed;
        bool bouncing;
        float doubleJumpUntil;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // 1. Ride whatever we were standing on last frame.
            if (IsGrounded && CurrentPlatform != null)
            {
                Vector3 d = CurrentPlatform.Delta;
                if (d.sqrMagnitude > 0f) controller.Move(d);
            }

            // 2. Read input.
            Vector2 input = InputEnabled ? GameInput.Move : Vector2.zero;
            bool jumpHeld = InputEnabled && GameInput.JumpHeld;
            if (InputEnabled && GameInput.JumpPressed) lastJumpPressedTime = Time.time;

            // 3. Horizontal movement relative to camera.
            Vector3 fwd = cameraTransform != null ? cameraTransform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = transform.forward;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 wish = (fwd * input.y + right * input.x) * moveSpeed;
            float accel = IsGrounded ? groundAcceleration : groundAcceleration * airControl;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wish, accel * dt);

            // 4. Jumping (buffered + coyote), double jump in air.
            if (Time.time - lastJumpPressedTime <= jumpBufferTime)
            {
                bool canGroundJump = !usedGroundJump && Time.time - lastGroundedTime <= coyoteTime;
                if (canGroundJump)
                {
                    LaunchUp(jumpHeight);
                    usedGroundJump = true;
                    lastJumpPressedTime = -10f;
                }
                else if (!IsGrounded && HasDoubleJump && airJumpsUsed < 1)
                {
                    LaunchUp(jumpHeight);
                    airJumpsUsed++;
                    lastJumpPressedTime = -10f;
                }
            }

            // 5. Gravity (heavier when falling or when jump released early).
            float g = gravity;
            if (verticalVelocity < 0f) { g *= fallGravityMultiplier; bouncing = false; }
            else if (!jumpHeld && !bouncing) g *= lowJumpGravityMultiplier;
            verticalVelocity = Mathf.Max(verticalVelocity + g * dt, maxFallSpeed);

            // 6. Move.
            CollisionFlags flags = controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * dt);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

            // 7. Ground state + platform detection.
            IsGrounded = controller.isGrounded && verticalVelocity <= 0.01f;
            Platform platformBelow = null;
            if (IsGrounded)
            {
                lastGroundedTime = Time.time;
                usedGroundJump = false;
                airJumpsUsed = 0;
                if (verticalVelocity < 0f) verticalVelocity = -2f; // keep snapped to ground
                platformBelow = ProbePlatform();
            }

            if (platformBelow != CurrentPlatform)
            {
                if (CurrentPlatform != null) CurrentPlatform.PlayerLeft(this);
                CurrentPlatform = platformBelow;
                if (CurrentPlatform != null) CurrentPlatform.PlayerLanded(this); // may call Bounce()
            }
            else if (CurrentPlatform != null)
            {
                CurrentPlatform.PlayerStay(this);
            }

            // 8. Face movement direction.
            Vector3 flat = new Vector3(horizontalVelocity.x, 0f, horizontalVelocity.z);
            if (flat.sqrMagnitude > 0.2f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), turnSpeed * dt);
        }

        Platform ProbePlatform()
        {
            float r = controller.radius * 0.9f;
            Vector3 origin = transform.position + Vector3.up * (r + 0.1f);
            if (Physics.SphereCast(origin, r, Vector3.down, out RaycastHit hit, 0.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<Platform>();
            }
            return null;
        }

        void LaunchUp(float height)
        {
            verticalVelocity = Mathf.Sqrt(-2f * gravity * height);
            IsGrounded = false;
        }

        /// <summary>Launch the player upward to roughly the given height (used by awnings).</summary>
        public void Bounce(float height)
        {
            LaunchUp(height);
            bouncing = true;
            usedGroundJump = true;   // no extra ground jump on the same frame
            airJumpsUsed = 0;
        }

        public void GrantDoubleJump(float seconds)
        {
            doubleJumpUntil = Mathf.Max(doubleJumpUntil, Time.time) + seconds;
        }

        public void Teleport(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = true;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            if (CurrentPlatform != null) CurrentPlatform.PlayerLeft(this);
            CurrentPlatform = null;
            IsGrounded = false;
            doubleJumpUntil = 0f;
        }
    }
}
