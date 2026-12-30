using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hides big things between the camera and the player (ceilings, walls, stairs) and shows it again afterwards.
/// <br/>Hidden objects still cast their shadow and keep their collider, so neither light nor physics change.
/// <br/>Their outline stays visible (<see cref="HiddenTiles"/>). Small things are not hidden at all, behind them
/// the silhouette of the player is enough (<see cref="SilhouetteTarget"/>).
/// <br/>Sits on the camera.
/// </summary>
[DefaultExecutionOrder(10)] // after the camera has moved
public class OccluderHider : MonoBehaviour
{
    [SerializeField] private PlayerMovement target;
    [SerializeField] private LayerMask occluderLayers = ~0;

    [Tooltip("Radius of the free tunnel between player and camera.")]
    [SerializeField, Min(0.05f)] private float radius = 0.5f;
    [Tooltip("The tunnel starts above the player, so low things like railings stay visible.")]
    [SerializeField, Min(0f)] private float startDistance = 1.2f;
    [SerializeField] private float pivotHeight = 1.2f;
    [Tooltip("Things that are narrower than this (meters) stay visible: pillars, barrels, trees.")]
    [SerializeField, Min(0f)] private float minWidth = 3.5f;
    [Tooltip("An object stays hidden this long after it was last in the way. Prevents flickering at edges.")]
    [SerializeField, Range(0f, 1f)] private float showDelay = 0.2f;

    private struct Occluder
    {
        public Renderer Renderer;
        public ShadowCastingMode OriginalMode;
        public float TimeLeft;
    }

    private readonly RaycastHit[] _hits = new RaycastHit[32];
    private readonly List<Occluder> _hidden = new(); // only a handful at once, so a search through it is cheap

    private void LateUpdate()
    {
        if (target == null) return;

        FindOccluders();
        ShowFinished(Time.deltaTime);
    }

    private void OnDisable()
    {
        for (var i = _hidden.Count - 1; i >= 0; i--) Show(i);
    }

    private void FindOccluders()
    {
        var chest = target.transform.position + Vector3.up * pivotHeight;
        var toCamera = transform.position - chest;
        var direction = toCamera.normalized;
        var length = toCamera.magnitude - startDistance;
        if (length <= 0f) return;

        var count = Physics.SphereCastNonAlloc(chest + direction * startDistance, radius, direction, _hits, length,
            occluderLayers, QueryTriggerInteraction.Ignore);

        for (var i = 0; i < count; i++)
        {
            var hit = _hits[i];
            if (hit.rigidbody != null || hit.transform.IsChildOf(target.transform)) continue;

            // In the parent, because the collider can sit on a child (ramp of the stairs).
            var occluder = hit.collider.GetComponentInParent<Renderer>();
            if (occluder != null && IsBig(occluder)) Hide(occluder);
        }
    }

    private bool IsBig(Renderer occluder)
    {
        var size = occluder.bounds.size;
        return Mathf.Max(size.x, size.z) >= minWidth;
    }

    private void Hide(Renderer occluder)
    {
        for (var i = 0; i < _hidden.Count; i++)
        {
            var known = _hidden[i];
            if (known.Renderer != occluder) continue;
            known.TimeLeft = showDelay;
            _hidden[i] = known;
            return;
        }

        _hidden.Add(new Occluder
        {
            Renderer = occluder,
            OriginalMode = occluder.shadowCastingMode,
            TimeLeft = showDelay
        });
        occluder.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        HiddenTiles.Add(occluder);
    }

    private void ShowFinished(float deltaTime)
    {
        for (var i = _hidden.Count - 1; i >= 0; i--) // backwards, because Show removes the entry
        {
            var occluder = _hidden[i];
            occluder.TimeLeft -= deltaTime;
            _hidden[i] = occluder;
            if (occluder.Renderer == null || occluder.TimeLeft < 0f) Show(i);
        }
    }

    private void Show(int index)
    {
        var occluder = _hidden[index];
        _hidden.RemoveAt(index);

        // It may have been destroyed in the meantime, but it still has to leave the list.
        if (occluder.Renderer != null) occluder.Renderer.shadowCastingMode = occluder.OriginalMode;
        HiddenTiles.Remove(occluder.Renderer);
    }
}
