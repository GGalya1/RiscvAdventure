using UnityEngine;

/// <summary>
/// Rectangles on the screen: (0, 0) = bottom left, (1, 1) = top right, independent of the resolution.
/// <br/>Used by the <see cref="SilhouetteFeature"/> to work only where something is and not on the whole screen.
/// </summary>
public static class ScreenArea
{
    private const float MinDepth = 0.0001f;

    private static readonly Rect FullScreen = new(0f, 0f, 1f, 1f);

    /// <summary>Smallest rectangle that contains the whole box.</summary>
    /// <returns>False if the box is outside of the screen.</returns>
    public static bool TryGet(Bounds bounds, Matrix4x4 viewProjection, out Rect area)
    {
        var min = new Vector2(float.MaxValue, float.MaxValue);
        var max = new Vector2(float.MinValue, float.MinValue);
        var cornersBehind = 0;

        for (var i = 0; i < 8; i++)
        {
            var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            var clip = viewProjection * new Vector4(corner.x, corner.y, corner.z, 1f);

            if (clip.w < MinDepth)
            {
                cornersBehind++;
                continue;
            }

            var point = new Vector2(clip.x / clip.w * 0.5f + 0.5f, clip.y / clip.w * 0.5f + 0.5f);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        // The box reaches behind the camera: its corners say nothing about the screen, so take everything.
        area = cornersBehind > 0 ? FullScreen : Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return cornersBehind < 8 && area.Overlaps(FullScreen);
    }

    public static Rect Union(Rect a, Rect b) => Rect.MinMaxRect(
        Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

    public static Rect Grow(Rect area, Vector2 margin) => Rect.MinMaxRect(
        area.xMin - margin.x, area.yMin - margin.y, area.xMax + margin.x, area.yMax + margin.y);
}
