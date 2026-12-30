using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Responsive third person movement on top of the built-in <see cref="CharacterController"/> (the capsule).
/// <br/>Knows nothing about how the player looks: <see cref="PlayerVisual"/> (or an Animator later) listens to
/// the events and properties below, so the cube can be replaced by a real model without touching this script.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-10)] // move first, the camera and the visuals follow in LateUpdate
public class PlayerMovement : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("InputSystem_Actions. The map 'Player' with Move, Jump and Sprint is used.")]
    [SerializeField] private InputActionAsset inputActions;

    [Tooltip("Movement is relative to this transform. Empty = main camera.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Speed (m/s)")]
    [SerializeField, Min(0f)] private float walkSpeed = 5.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 8.5f;

    [Header("Acceleration (m/s²)")]
    [Tooltip("Big values = the character reacts immediately, small values = heavy / ice.")]
    [SerializeField, Min(0f)] private float groundAcceleration = 60f;
    [SerializeField, Min(0f)] private float groundDeceleration = 75f;
    [Tooltip("Used on the ground when the stick points against the current velocity.")]
    [SerializeField, Min(0f)] private float turnAcceleration = 110f;
    [SerializeField, Min(0f)] private float airAcceleration = 30f;
    [Tooltip("Braking in the air without input. Small = the momentum of the jump is kept.")]
    [SerializeField, Min(0f)] private float airDeceleration = 8f;
    [Tooltip("How quickly the character turns towards the movement direction. Bigger = faster.")]
    [SerializeField, Min(0f)] private float turnSharpness = 18f;

    [Header("Jump")]
    [Tooltip("Height of a fully held jump in metres.")]
    [SerializeField, Min(0.1f)] private float jumpHeight = 1.8f;
    [Tooltip("Seconds until the highest point. Gravity is calculated from this and the height.")]
    [SerializeField, Min(0.05f)] private float timeToApex = 0.38f;
    [Tooltip("Gravity multiplier while falling. >1 removes the 'floating' feeling.")]
    [SerializeField, Min(1f)] private float fallGravityMultiplier = 1.7f;
    [Tooltip("Gravity multiplier while rising with the button released (short tap = low jump).")]
    [SerializeField, Min(1f)] private float jumpCutMultiplier = 3f;
    [SerializeField, Min(1f)] private float maxFallSpeed = 25f;
    [Tooltip("Jumping is still possible this long after walking off an edge.")]
    [SerializeField, Range(0f, 0.3f)] private float coyoteTime = 0.12f;
    [Tooltip("A jump pressed this long before landing is executed on landing.")]
    [SerializeField, Range(0f, 0.3f)] private float jumpBufferTime = 0.15f;

    [Header("Ground")]
    [SerializeField] private LayerMask groundLayers = ~0;
    [Tooltip("How far the character is pulled down to stay on stairs and slopes instead of hopping down.")]
    [SerializeField, Range(0f, 1f)] private float groundSnapDistance = 0.35f;

    [Header("Physics objects")]
    [Tooltip("Force (N) used to push rigidbodies. Heavy objects need more.")]
    [SerializeField, Min(0f)] private float pushForce = 350f;

    [Header("Safety")]
    [Tooltip("Falling below this height puts the player back to the start.")]
    [SerializeField] private float respawnHeight = -15f;

    private const float MaxDeltaTime = 0.05f;   // no huge steps after a hiccup
    private const float StickSpeed = 2f;        // light pressure to the ground, keeps isGrounded stable
    private const float InputDeadZone = 0.01f;

    private CharacterController _controller;
    private InputAction _moveAction;
    private InputAction _jumpAction;
    private InputAction _sprintAction;

    private Vector3 _planarVelocity;            // x/z only, along the ground
    private float _verticalVelocity;            // only used in the air
    private Vector3 _groundNormal = Vector3.up;
    private float _coyoteTimer;
    private float _jumpBufferTimer;
    private float _stepOffset;
    private bool _isJumping;                    // rising because of a jump
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private readonly HashSet<object> _controlLocks = new(); // everyone who wants the player to stand still

    /// <summary>Raised in the frame the player leaves the ground by jumping.</summary>
    public event Action Jumped;

    /// <summary>Raised on touchdown. Parameter: fall speed in m/s (positive).</summary>
    public event Action<float> Landed;

    /// <summary>Raised after the player was put back to the start.</summary>
    public event Action Respawned;

    /// <summary>
    /// False = the player ignores the input, but gravity and braking go on (dialogues, cutscenes, portals).
    /// Disabling the whole component would leave the player hanging in the air.
    /// </summary>
    public bool ControlsEnabled => _controlLocks.Count == 0;

    public bool IsGrounded { get; private set; }
    public bool IsSprinting { get; private set; }

    /// <summary>Current velocity in world space (vertical part only in the air).</summary>
    public Vector3 Velocity => _planarVelocity + Vector3.up * _verticalVelocity;

    /// <summary>0 = standing, 1 = full sprint. Handy as an Animator parameter.</summary>
    public float NormalizedSpeed => sprintSpeed > 0f ? Mathf.Clamp01(_planarVelocity.magnitude / sprintSpeed) : 0f;

    private float Gravity => 2f * jumpHeight / (timeToApex * timeToApex);
    private float JumpVelocity => 2f * jumpHeight / timeToApex;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _stepOffset = _controller.stepOffset;
        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;

        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;

        if (inputActions == null)
        {
            Debug.LogError("PlayerMovement: assign InputSystem_Actions in the inspector.", this);
            enabled = false;
            return;
        }

        _moveAction = inputActions.FindAction("Player/Move", true);
        _jumpAction = inputActions.FindAction("Player/Jump", true);
        _sprintAction = inputActions.FindAction("Player/Sprint", true);
    }

    private void OnEnable()
    {
        _moveAction?.Enable();
        _jumpAction?.Enable();
        _sprintAction?.Enable();
    }

    private void OnDisable()
    {
        _moveAction?.Disable();
        _jumpAction?.Disable();
        _sprintAction?.Disable();
    }

    private void Update()
    {
        var deltaTime = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (deltaTime <= 0f) return; // paused

        if (transform.position.y < respawnHeight)
        {
            Respawn();
            return;
        }

        UpdateTimers(deltaTime);

        var wishDirection = ReadWishDirection();
        UpdatePlanarVelocity(wishDirection, deltaTime);
        TryJump();
        Move(deltaTime);
        TurnTowards(wishDirection, deltaTime);
    }

    /// <summary>
    /// Takes the controls away until the same owner calls <see cref="UnlockControls"/>. Several owners don't disturb
    /// each other: the player can move again when the last one is done.
    /// </summary>
    /// <param name="owner">Usually "this".</param>
    public void LockControls(object owner) => _controlLocks.Add(owner);

    public void UnlockControls(object owner) => _controlLocks.Remove(owner);

    /// <summary>Moves the player there. From now on this is also the place to come back to after falling.</summary>
    public void SetSpawnPoint(Vector3 position, Quaternion rotation)
    {
        _spawnPosition = position;
        _spawnRotation = rotation;
        Respawn();
    }

    /// <summary>Puts the player back to the spawn point (where the scene started, if nobody changed it).</summary>
    public void Respawn()
    {
        // The controller overwrites transform.position, so it has to be off while teleporting.
        _controller.enabled = false;
        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
        _controller.enabled = true;

        _planarVelocity = Vector3.zero;
        _verticalVelocity = 0f;
        _isJumping = false;
        Respawned?.Invoke();
    }

    private void UpdateTimers(float deltaTime)
    {
        _coyoteTimer = IsGrounded ? coyoteTime : _coyoteTimer - deltaTime;
        _jumpBufferTimer = ControlsEnabled && _jumpAction.WasPressedThisFrame() ? jumpBufferTime : _jumpBufferTimer - deltaTime;
    }

    /// <summary>Stick / WASD turned into a world direction. The length is 0..1 (analog sticks).</summary>
    private Vector3 ReadWishDirection()
    {
        if (!ControlsEnabled) return Vector3.zero;

        var input = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
        var yaw = cameraTransform != null ? cameraTransform.eulerAngles.y : 0f;
        return Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
    }

    private void UpdatePlanarVelocity(Vector3 wishDirection, float deltaTime)
    {
        var hasInput = wishDirection.sqrMagnitude > InputDeadZone;
        IsSprinting = hasInput && _sprintAction.IsPressed();

        var target = hasInput ? wishDirection * (IsSprinting ? sprintSpeed : walkSpeed) : Vector3.zero;

        float rate;
        if (!IsGrounded) rate = hasInput ? airAcceleration : airDeceleration;
        else if (!hasInput) rate = groundDeceleration;
        else rate = Vector3.Dot(_planarVelocity, target) < 0f ? turnAcceleration : groundAcceleration;

        _planarVelocity = Vector3.MoveTowards(_planarVelocity, target, rate * deltaTime);
    }

    private void TryJump()
    {
        if (_jumpBufferTimer <= 0f || _coyoteTimer <= 0f) return;

        _jumpBufferTimer = 0f;
        _coyoteTimer = 0f;
        _verticalVelocity = JumpVelocity;
        _isJumping = true;
        IsGrounded = false;
        Jumped?.Invoke();
    }

    private void Move(float deltaTime)
    {
        var wasGrounded = IsGrounded;
        Vector3 motion;

        if (wasGrounded)
        {
            // Follow the slope with constant speed instead of running into it or flying off.
            var alongGround = Vector3.ProjectOnPlane(_planarVelocity, _groundNormal).normalized;
            motion = (alongGround * _planarVelocity.magnitude + Vector3.down * StickSpeed) * deltaTime;
        }
        else
        {
            // Average of old and new velocity: the jump height doesn't depend on the frame rate.
            var oldVertical = _verticalVelocity;
            _verticalVelocity = Mathf.Max(oldVertical - CurrentGravity() * deltaTime, -maxFallSpeed);
            motion = (_planarVelocity + Vector3.up * ((oldVertical + _verticalVelocity) * 0.5f)) * deltaTime;
            if (_verticalVelocity <= 0f) _isJumping = false;
        }

        // Without this the capsule 'pops' onto ledges it only brushes in the air.
        _controller.stepOffset = wasGrounded ? _stepOffset : 0f;
        var heightBefore = transform.position.y;
        var flags = _controller.Move(motion);

        if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
        {
            _verticalVelocity = 0f; // hit the ceiling: fall immediately
            _isJumping = false;
        }

        // Wedged between two steep surfaces: no walkable ground below, but we don't fall either.
        // Has to count as ground, otherwise the player could never jump out again.
        var isWedged = (flags & CollisionFlags.Below) != 0 && motion.y < 0f &&
                       transform.position.y - heightBefore > motion.y * 0.1f;

        UpdateGrounded(wasGrounded, isWedged);
    }

    private float CurrentGravity()
    {
        if (_verticalVelocity <= 0f) return Gravity * fallGravityMultiplier;
        return _isJumping && !_jumpAction.IsPressed() ? Gravity * jumpCutMultiplier : Gravity;
    }

    private void UpdateGrounded(bool wasGrounded, bool isWedged)
    {
        var canStand = !_isJumping && _verticalVelocity <= 0f;
        var probeDistance = wasGrounded ? groundSnapDistance : _controller.skinWidth * 2f;

        var foundGround = ProbeGround(probeDistance, out var hit) && canStand;

        if (foundGround && wasGrounded && !_controller.isGrounded) _controller.Move(Vector3.down * hit.distance);

        IsGrounded = foundGround || (canStand && isWedged);
        _groundNormal = foundGround ? hit.normal : Vector3.up;
        if (!IsGrounded) return;

        if (!wasGrounded) Landed?.Invoke(-_verticalVelocity);
        _verticalVelocity = 0f;
    }

    /// <summary>Looks for walkable ground below the capsule. hit.distance = gap between the feet and the ground.</summary>
    private bool ProbeGround(float distance, out RaycastHit hit)
    {
        var radius = _controller.radius * 0.95f;    // slightly thinner, so walls next to us are not 'ground'
        var origin = transform.TransformPoint(_controller.center);
        var toFeet = _controller.height * 0.5f - radius;

        if (!Physics.SphereCast(origin, radius, Vector3.down, out hit, toFeet + _controller.skinWidth + distance,
                groundLayers, QueryTriggerInteraction.Ignore)) return false;

        hit.distance = Mathf.Max(0f, hit.distance - toFeet);
        return Vector3.Angle(hit.normal, Vector3.up) <= _controller.slopeLimit;
    }

    private void TurnTowards(Vector3 wishDirection, float deltaTime)
    {
        if (wishDirection.sqrMagnitude <= InputDeadZone) return;

        // 1 - e^(-k*t) instead of k*t: the same speed at 30 and at 144 fps.
        var t = 1f - Mathf.Exp(-turnSharpness * deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wishDirection), t);
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var body = hit.rigidbody;
        if (body != null && !body.isKinematic)
        {
            Push(body, hit);
            return;
        }

        // Running into a wall: drop the speed into the wall, keep the speed along it.
        // Otherwise the character 'sticks' for a moment when the player turns away.
        var isWall = Vector3.Angle(hit.normal, Vector3.up) > _controller.slopeLimit;
        var isStep = IsGrounded && hit.point.y - transform.position.y < _stepOffset;
        if (!isWall || isStep) return;

        var wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
        var intoWall = Vector3.Dot(_planarVelocity, wallNormal);
        if (intoWall < 0f) _planarVelocity -= wallNormal * intoWall;
    }

    private void Push(Rigidbody body, ControllerColliderHit hit)
    {
        if (hit.moveDirection.y < -0.3f) return; // standing on it

        var direction = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z).normalized;
        var missingSpeed = _planarVelocity.magnitude - Vector3.Dot(body.linearVelocity, direction);
        if (missingSpeed <= 0f) return;

        var speedChange = Mathf.Min(missingSpeed, pushForce / body.mass * Time.deltaTime);
        body.AddForceAtPosition(direction * (speedChange * body.mass), hit.point, ForceMode.Impulse);
    }
}
