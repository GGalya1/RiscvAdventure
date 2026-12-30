using UnityEngine;

/// <summary>
/// Entrance to another scene and at the same time the place where one comes out when returning.
/// <br/>Two portals belong together: the target of one is the <see cref="portalId"/> of the other and vice versa.
/// <br/>The blue arrow (local Z) points in the direction the player walks when coming out.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ScenePortal : MonoBehaviour
{
    [Tooltip("Name of this portal, unique within its scene.")]
    [SerializeField] private string portalId;

    [Header("Leads to")]
    [SerializeField] private string targetScene;
    [Tooltip("Portal Id in the target scene. The player appears at its exit point.")]
    [SerializeField] private string targetPortalId;

    [Header("Coming back")]
    [Tooltip("The player appears here. Has to be outside of the trigger.")]
    [SerializeField] private Transform exitPoint;

    /// <summary>Survives loading: the portal in the new scene the player arrives at.</summary>
    private static string s_arrivalPortalId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => s_arrivalPortalId = null;

    private void Start()
    {
        if (string.IsNullOrEmpty(portalId) || s_arrivalPortalId != portalId) return;
        s_arrivalPortalId = null;

        var player = GameObject.FindWithTag("Player");
        if (player == null || !player.TryGetComponent<PlayerMovement>(out var movement)) return;

        movement.SetSpawnPoint(exitPoint.position, exitPoint.rotation);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent<PlayerMovement>(out var player)) return;

        if (!SceneTransition.Load(targetScene)) return;

        s_arrivalPortalId = targetPortalId;
        player.LockControls(this); // no walking around behind the dark screen. The new scene has its own player.
    }

    private void OnDrawGizmos()
    {
        if (exitPoint == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(exitPoint.position + Vector3.up, 0.5f);
        Gizmos.DrawRay(exitPoint.position + Vector3.up, exitPoint.forward);
    }
}
