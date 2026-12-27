using UnityEngine;

/// <summary>
/// Isometric style camera (Tunic, MOBAs): fixed angle from above, follows the player, never rotates.
/// <br/>A perspective camera far away with a small field of view: looks almost orthographic but keeps some depth.
/// <br/><see cref="PlayerMovement"/> moves relative to the camera, so W is always 'up' on the screen.
/// </summary>
[RequireComponent(typeof(Camera))]
public class IsometricCamera : MonoBehaviour
{
    [SerializeField] private PlayerMovement target;

    [Header("Angle")]
    [Tooltip("Tilt from above. 90 = straight down, 35 = classic isometric, MOBAs are around 55.")]
    [SerializeField, Range(20f, 89f)] private float pitch = 48f;
    [Tooltip("Direction the camera looks in. 45 = diagonally through the room.")]
    [SerializeField, Range(0f, 360f)] private float yaw = 45f;

    [Header("Zoom")]
    [Tooltip("Distance to the player. How much is visible depends on this and on the field of view of the camera.")]
    [SerializeField, Min(1f)] private float distance = 19f;
    [Tooltip("Height of the point in the middle of the screen, measured from the feet.")]
    [SerializeField] private float pivotHeight = 1f;

    [Header("Follow")]
    [SerializeField, Range(0f, 1f)] private float horizontalSmoothTime = 0.12f;
    [Tooltip("Bigger than the horizontal one, so the picture stays calm while jumping.")]
    [SerializeField, Range(0f, 1f)] private float verticalSmoothTime = 0.25f;
    [Tooltip("The camera looks this many metres ahead at full sprint, one sees more of where one is going.")]
    [SerializeField, Min(0f)] private float lookAhead = 1.5f;
    [SerializeField, Range(0f, 2f)] private float lookAheadSmoothTime = 0.45f;

    private Vector3 _pivot;
    private Vector3 _pivotVelocity;     // for SmoothDamp
    private Vector3 _ahead;
    private Vector3 _aheadVelocity;     // for SmoothDamp

    private void Awake()
    {
        if (target != null) return;
        Debug.LogError("IsometricCamera: assign the player in the inspector.", this);
        enabled = false;
    }

    private void OnEnable()
    {
        if (target != null) target.Respawned += SnapToTarget;
    }

    private void OnDisable()
    {
        if (target != null) target.Respawned -= SnapToTarget;
    }

    private void Start() => SnapToTarget();

    private void LateUpdate()
    {
        var deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return; // paused

        var direction = target.Velocity;
        direction.y = 0f;
        _ahead = Vector3.SmoothDamp(_ahead, direction.normalized * (lookAhead * target.NormalizedSpeed),
            ref _aheadVelocity, lookAheadSmoothTime, Mathf.Infinity, deltaTime);

        var goal = Goal();
        _pivot.x = Mathf.SmoothDamp(_pivot.x, goal.x, ref _pivotVelocity.x, horizontalSmoothTime, Mathf.Infinity, deltaTime);
        _pivot.z = Mathf.SmoothDamp(_pivot.z, goal.z, ref _pivotVelocity.z, horizontalSmoothTime, Mathf.Infinity, deltaTime);
        _pivot.y = Mathf.SmoothDamp(_pivot.y, goal.y, ref _pivotVelocity.y, verticalSmoothTime, Mathf.Infinity, deltaTime);

        Place();
    }

    private void SnapToTarget()
    {
        _ahead = Vector3.zero;
        _aheadVelocity = Vector3.zero;
        _pivotVelocity = Vector3.zero;
        _pivot = Goal();
        Place();
    }

    private Vector3 Goal() => target.transform.position + Vector3.up * pivotHeight + _ahead;

    private void Place()
    {
        var rotation = Quaternion.Euler(pitch, yaw, 0f);
        transform.SetPositionAndRotation(_pivot + rotation * Vector3.back * distance, rotation);
    }
}
