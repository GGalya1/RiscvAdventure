using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hides everything between the camera and the player (ceilings, walls, pillars) and shows it again afterwards.
/// <br/>Hidden objects still cast their shadow and keep their collider, so neither light nor physics change.
/// <br/>Sits on the camera.
/// </summary>
[DefaultExecutionOrder(10)] // after the camera has moved
public class OccluderHider : MonoBehaviour
{
    [SerializeField] private PlayerMovement target;
    [SerializeField] private LayerMask occluderLayers = ~0;

    [Tooltip("Radius of the free tunnel between player and camera.")]
    [SerializeField, Min(0.05f)] private float radius = 0.9f;
    [Tooltip("The tunnel starts above the player, so low things like railings stay visible.")]
    [SerializeField, Min(0f)] private float startDistance = 1.2f;
    [SerializeField] private float pivotHeight = 1.2f;
    [Tooltip("An object stays hidden this long after it was last in the way. Prevents flickering at edges.")]
    [SerializeField, Range(0f, 1f)] private float showDelay = 0.2f;

    private class Occluder
    {
        public ShadowCastingMode OriginalMode;
        public float TimeLeft;
    }

    private readonly RaycastHit[] _hits = new RaycastHit[32];
    private readonly Dictionary<Renderer, Occluder> _hidden = new();
    private readonly List<Renderer> _finished = new();

    private void LateUpdate()
    {
        if (target == null) return;

        FindOccluders();
        ShowFinished(Time.deltaTime);
    }

    private void OnDisable()
    {
        foreach (var pair in _hidden)
        {
            if (pair.Key != null) pair.Key.shadowCastingMode = pair.Value.OriginalMode;
        }
        _hidden.Clear();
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
            if (occluder != null) Hide(occluder);
        }
    }

    private void Hide(Renderer occluder)
    {
        if (!_hidden.TryGetValue(occluder, out var entry))
        {
            entry = new Occluder { OriginalMode = occluder.shadowCastingMode };
            _hidden[occluder] = entry;
            occluder.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        entry.TimeLeft = showDelay;
    }

    private void ShowFinished(float deltaTime)
    {
        _finished.Clear();
        foreach (var pair in _hidden)
        {
            pair.Value.TimeLeft -= deltaTime;
            if (pair.Key == null || pair.Value.TimeLeft < 0f) _finished.Add(pair.Key);
        }

        foreach (var occluder in _finished)
        {
            if (occluder != null) occluder.shadowCastingMode = _hidden[occluder].OriginalMode;
            _hidden.Remove(occluder);
        }
    }
}
