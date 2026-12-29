using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds an invisible ramp to the stairs of the KayKit dungeon pack, exactly along the step edges.
/// <br/>The steps are 0.5 m high. A capsule either gets stuck on them or hops from step to step, on the ramp it
/// walks smoothly. The visible mesh stays untouched and every stair dragged into a scene has the ramp already.
/// <br/>Runs on import. If a stair has no child 'Ramp': right click Models/KayKit_Dungeon_Pack → Reimport.
/// </summary>
public class DungeonStairsPostprocessor : AssetPostprocessor
{
    private const string Folder = "Assets/Models/KayKit_Dungeon_Pack/";
    private const float Rise = 4f;              // every stair is one storey high
    private const int StepCount = 8;
    private const float Thickness = 0.3f;

    /// <summary>Upper side of a ramp: from the edge of the top step down to the floor in front of the stair.</summary>
    private readonly struct Ramp
    {
        public readonly Vector3 Top;
        public readonly Vector3 Bottom;
        public readonly float Width;

        public Ramp(Vector3 top, Vector3 bottom, float width)
        {
            Top = top;
            Bottom = bottom;
            Width = width;
        }
    }

    // Width = walkable part between the railings.
    private static readonly Dictionary<string, Ramp> Ramps = new()
    {
        { "stairs", AlongZ(4f, 3.4f) },
        { "stairs_narrow", AlongZ(4f, 2.4f) },
        { "stairs_wide", AlongZ(4f, 5.4f) },
        { "stairs_walled", AlongZ(4f, 3f) },
        { "stairs_modular_left", AlongZ(4f, 0.7f, 1.35f) },
        { "stairs_modular_center", AlongZ(4f, 2f) },
        { "stairs_modular_right", AlongZ(4f, 0.7f, -1.35f) },
        { "stairs_long", AlongZ(8f, 3.4f) },
        { "stairs_long_modular_left", AlongZ(8f, 0.7f, 1.35f) },
        { "stairs_long_modular_center", AlongZ(8f, 2f) },
        { "stairs_long_modular_right", AlongZ(8f, 0.7f, -1.35f) },
        // The planks are uneven, so the ramp lies on the ones that stick out most.
        { "stairs_wood", new Ramp(new Vector3(0f, 4.05f, 0.96f), new Vector3(0f, 0f, 7.03f), 2.8f) },
        { "stairs_wood_decorated", new Ramp(new Vector3(0f, 4.05f, 0.96f), new Vector3(0f, 0f, 7.03f), 2.8f) },
        // These two run along the wall, i.e. along X.
        { "stairs_wall_left", new Ramp(new Vector3(1.5f, Rise, 2.05f), new Vector3(-2.5f, 0f, 2.05f), 3f) },
        { "stairs_wall_right", new Ramp(new Vector3(-1.5f, Rise, 2.05f), new Vector3(2.5f, 0f, 2.05f), 3f) },
    };

    /// <summary>Normal stair: pivot at the top, descends along +Z.</summary>
    private static Ramp AlongZ(float length, float width, float centerX = 0f)
    {
        var stepDepth = length / StepCount;
        return new Ramp(new Vector3(centerX, Rise, stepDepth), new Vector3(centerX, 0f, length + stepDepth), width);
    }

    // Changing the number re-imports the models with the new code.
    public override uint GetVersion() => 1;

    private void OnPostprocessModel(GameObject root)
    {
        if (!assetPath.StartsWith(Folder)) return;

        var modelName = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (!Ramps.TryGetValue(modelName, out var ramp)) return;

        var along = ramp.Bottom - ramp.Top;
        var rotation = Quaternion.LookRotation(along);

        var child = new GameObject("Ramp");
        child.transform.SetParent(root.transform, false);
        child.transform.localRotation = rotation;
        // The upper side of the box lies on the line, the thickness goes into the stair.
        child.transform.localPosition =
            (ramp.Top + ramp.Bottom) * 0.5f - rotation * Vector3.up * (Thickness * 0.5f);

        var box = child.AddComponent<BoxCollider>();
        box.size = new Vector3(ramp.Width, Thickness, along.magnitude);
    }
}
