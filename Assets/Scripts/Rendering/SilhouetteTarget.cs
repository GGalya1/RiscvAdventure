using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Everything with this component stays visible behind walls: as a colored silhouette with an outline.
/// <br/>Drawn by the <see cref="SilhouetteFeature"/> of the active URP renderer.
/// </summary>
public class SilhouetteTarget : MonoBehaviour
{
    [SerializeField] private Color color = Color.white;
    [Tooltip("Empty = all meshes of this object and its children.")]
    [SerializeField] private Renderer[] renderers;

    /// <summary>All targets of the loaded scenes.</summary>
    public static readonly List<SilhouetteTarget> Active = new();

    public Color Color => color;

    /// <summary>The meshes with their number of materials (asking the renderer for it every frame makes garbage).</summary>
    public IReadOnlyList<(Renderer renderer, int materials)> Parts => _parts;

    private readonly List<(Renderer renderer, int materials)> _parts = new();

    private void Awake() => FindParts();

    private void OnEnable() => Active.Add(this);

    private void OnDisable() => Active.Remove(this);

    /// <summary>Box around all visible parts in world space.</summary>
    /// <returns>False if nothing of this object is shown at the moment.</returns>
    public bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        var found = false;

        foreach (var (part, _) in _parts)
        {
            if (!IsShown(part)) continue;
            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }

        return found;
    }

    public static bool IsShown(Renderer part) => part != null && part.enabled && part.gameObject.activeInHierarchy;

    /// <summary>Call this if the model was replaced while the game is running.</summary>
    public void FindParts()
    {
        _parts.Clear();
        var candidates = renderers != null && renderers.Length > 0 ? renderers : GetComponentsInChildren<Renderer>(true);

        foreach (var part in candidates)
        {
            // no particles and trails
            if (part is MeshRenderer or SkinnedMeshRenderer) _parts.Add((part, part.sharedMaterials.Length));
        }
    }
}
