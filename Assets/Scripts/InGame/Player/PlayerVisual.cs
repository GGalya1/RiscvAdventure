using UnityEngine;

/// <summary>
/// Procedural 'animation' for the placeholder cube: squash and stretch on jump / landing and leaning into the
/// acceleration. Purely cosmetic, the capsule is not affected.
/// <br/>Sits on the object 'Visual' (pivot at the feet). For the real model: delete the cube below 'Visual',
/// put the model there and keep, tone down or remove this script.
/// </summary>
public class PlayerVisual : MonoBehaviour
{
    [SerializeField] private PlayerMovement movement;

    [Header("Squash & stretch")]
    [Tooltip("Stretch when jumping. 0.2 = 20 % taller.")]
    [SerializeField, Range(0f, 0.5f)] private float jumpStretch = 0.2f;
    [Tooltip("Squash for a landing at Full Impact Speed.")]
    [SerializeField, Range(0f, 0.6f)] private float landSquash = 0.35f;
    [SerializeField, Min(0.1f)] private float fullImpactSpeed = 15f;
    [Tooltip("Stiffness of the spring. Bigger = quicker wobble.")]
    [SerializeField, Min(1f)] private float stiffness = 320f;
    [Tooltip("Damping of the spring. Bigger = less wobble.")]
    [SerializeField, Min(0f)] private float damping = 20f;

    [Header("Lean")]
    [Tooltip("Degrees per m/s² of acceleration.")]
    [SerializeField, Min(0f)] private float leanPerAcceleration = 0.25f;
    [SerializeField, Range(0f, 45f)] private float maxLean = 12f;
    [SerializeField, Min(0.1f)] private float leanSharpness = 12f;

    private const float MaxDeltaTime = 1f / 60f; // the spring stays stable at low frame rates

    private float _stretch;          // 0 = normal, + taller, - flatter
    private float _stretchVelocity;
    private Vector3 _lastVelocity;
    private Vector3 _lean;           // smoothed acceleration in world space

    private void OnEnable()
    {
        if (movement == null) return;
        movement.Jumped += OnJumped;
        movement.Landed += OnLanded;
    }

    private void OnDisable()
    {
        if (movement == null) return;
        movement.Jumped -= OnJumped;
        movement.Landed -= OnLanded;
    }

    private void OnJumped() => _stretch = jumpStretch;

    private void OnLanded(float impactSpeed) =>
        _stretch = -landSquash * Mathf.Clamp01(impactSpeed / fullImpactSpeed);

    private void LateUpdate()
    {
        var deltaTime = Time.deltaTime;
        if (movement == null || deltaTime <= 0f) return;

        UpdateSpring(deltaTime);
        UpdateLean(deltaTime);
    }

    private void UpdateSpring(float deltaTime)
    {
        for (var remaining = Mathf.Min(deltaTime, 0.1f); remaining > 0f; remaining -= MaxDeltaTime)
        {
            var step = Mathf.Min(remaining, MaxDeltaTime);
            _stretchVelocity += (-stiffness * _stretch - damping * _stretchVelocity) * step;
            _stretch += _stretchVelocity * step;
        }

        var height = Mathf.Max(0.2f, 1f + _stretch);
        var width = 1f / Mathf.Sqrt(height); // the volume stays the same
        transform.localScale = new Vector3(width, height, width);
    }

    private void UpdateLean(float deltaTime)
    {
        var velocity = movement.Velocity;
        velocity.y = 0f;
        var acceleration = (velocity - _lastVelocity) / deltaTime;
        _lastVelocity = velocity;

        _lean = Vector3.Lerp(_lean, acceleration, 1f - Mathf.Exp(-leanSharpness * deltaTime));

        var local = transform.parent != null ? transform.parent.InverseTransformDirection(_lean) : _lean;
        var tilt = Vector3.ClampMagnitude(new Vector3(local.z, 0f, -local.x) * leanPerAcceleration, maxLean);
        transform.localRotation = Quaternion.Euler(tilt);
    }
}
