using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// List of the objects that are currently hidden for the camera. <see cref="OccluderHider"/> fills it,
/// <see cref="SilhouetteFeature"/> draws their outline.
/// </summary>
public static class HiddenTiles
{
    public readonly struct Tile
    {
        public readonly Renderer Renderer;
        public readonly Mesh Mesh;
        public readonly int FirstSubMesh;
        public readonly int SubMeshCount;

        public Tile(MeshRenderer renderer, Mesh mesh)
        {
            Renderer = renderer;
            Mesh = mesh;
            // Static batching puts many tiles into one mesh, then only a part of it belongs to this tile.
            FirstSubMesh = renderer.subMeshStartIndex;
            SubMeshCount = Mathf.Min(renderer.sharedMaterials.Length, mesh.subMeshCount - FirstSubMesh);
        }
    }

    private static readonly List<Tile> Tiles = new();

    public static IReadOnlyList<Tile> All => Tiles;

    public static void Add(Renderer renderer)
    {
        if (renderer is not MeshRenderer meshRenderer) return;
        if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) return;

        Tiles.Add(new Tile(meshRenderer, filter.sharedMesh));
    }

    public static void Remove(Renderer renderer)
    {
        for (var i = Tiles.Count - 1; i >= 0; i--)
        {
            // Not "==": for Unity every destroyed object is equal to every other one.
            if (ReferenceEquals(Tiles[i].Renderer, renderer)) Tiles.RemoveAt(i);
        }
    }
}
