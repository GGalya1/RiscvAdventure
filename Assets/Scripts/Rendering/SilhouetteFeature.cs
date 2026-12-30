using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Shows characters behind walls (<see cref="SilhouetteTarget"/>) and the outline of tiles that were hidden for the
/// camera (<see cref="HiddenTiles"/>). Added to the renderers in Assets/Settings, the look is set there as well.
/// <br/>Costs nothing as long as none of them is on the screen. Otherwise the expensive part, the search for edges,
/// only runs in the rectangles around them and not on the whole screen.
/// </summary>
public class SilhouetteFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader shader;

    [Header("Characters behind something")]
    [Tooltip("How strongly the body is filled with its color. The outline is always solid.")]
    [SerializeField, Range(0f, 1f)] private float fill = 0.35f;
    [Tooltip("In pixels on a 1080p screen, other resolutions are scaled.")]
    [SerializeField, Range(0f, 8f)] private float outlineWidth = 3f;

    [Header("Hidden tiles")]
    [SerializeField] private Color tileColor = new(0.7f, 0.82f, 1f, 0.55f);
    [SerializeField, Range(0f, 8f)] private float tileOutlineWidth = 2f;
    [Tooltip("0 = only the outline, higher = the tile looks like glass.")]
    [SerializeField, Range(0f, 1f)] private float tileFill = 0.05f;

    private Material _material;
    private SilhouettePass _pass;

    /// <summary>Also called by Unity after every change in the inspector.</summary>
    public override void Create()
    {
        CoreUtils.Destroy(_material);
        if (shader == null) return;

        _material = CoreUtils.CreateEngineMaterial(shader);
        _material.SetFloat(SilhouettePass.FillId, fill);
        _material.SetFloat(SilhouettePass.TileFillId, tileFill);
        _material.SetVector(SilhouettePass.TileColorId, CoreUtils.ConvertSRGBToActiveColorSpace(tileColor));

        _pass = new SilhouettePass(_material, outlineWidth, tileOutlineWidth)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing,
            requiresIntermediateTexture = true
        };
        _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_material == null) return;
        if (SilhouetteTarget.Active.Count == 0 && HiddenTiles.All.Count == 0) return;

        ref var cameraData = ref renderingData.cameraData;
        if (cameraData.cameraType != CameraType.Game && cameraData.cameraType != CameraType.SceneView) return;
        if (cameraData.renderType != CameraRenderType.Base || UniversalRenderer.IsOffscreenDepthTexture(ref cameraData)) return;

        if (_pass.FindVisible(cameraData.GetProjectionMatrix() * cameraData.GetViewMatrix())) renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

    private class SilhouettePass : ScriptableRenderPass
    {
        public static readonly int FillId = Shader.PropertyToID("_SilhouetteFill");
        public static readonly int TileFillId = Shader.PropertyToID("_TileFill");
        public static readonly int TileColorId = Shader.PropertyToID("_TileColor");
        private static readonly int WidthsId = Shader.PropertyToID("_SilhouetteWidths");
        private static readonly int TintId = Shader.PropertyToID("_SilhouetteTint");
        private static readonly int ColorId = Shader.PropertyToID("_SilhouetteColor");
        private static readonly int ShapeId = Shader.PropertyToID("_SilhouetteShape");
        private static readonly int AreaId = Shader.PropertyToID("_SilhouetteArea");

        // order of the passes in Silhouette.shader
        private const int CharacterMaskPass = 0;
        private const int TileMaskPass = 1;
        private const int TileResultPass = 2;
        private const int CharacterResultPass = 3;

        private readonly Material _material;
        private readonly float _outlineWidth;
        private readonly float _tileOutlineWidth;

        // What the current camera sees. Filled by FindVisible, the lists are reused: no garbage every frame.
        private readonly List<SilhouetteTarget> _targets = new();
        private readonly List<Rect> _targetAreas = new();
        private readonly List<Rect> _resultAreas = new();
        private Rect _tileArea;
        private bool _hasTiles;

        private class MaskData
        {
            public Material Material;
            public List<SilhouetteTarget> Targets;
            public bool HasTiles;
        }

        private class ResultData
        {
            public readonly MaterialPropertyBlock Properties = new();
            public Material Material;
            public TextureHandle Color;
            public TextureHandle Shape;
            public Vector4 Widths;
            public List<Rect> CharacterAreas;
            public Rect TileArea;
            public bool HasTiles;
        }

        public SilhouettePass(Material material, float outlineWidth, float tileOutlineWidth)
        {
            _material = material;
            _outlineWidth = outlineWidth;
            _tileOutlineWidth = tileOutlineWidth;
        }

        /// <summary>Looks for everything that has to be drawn for this camera.</summary>
        /// <returns>False if there is nothing on the screen, then the pass is not needed at all.</returns>
        public bool FindVisible(Matrix4x4 viewProjection)
        {
            _targets.Clear();
            _targetAreas.Clear();
            _hasTiles = false;

            foreach (var target in SilhouetteTarget.Active)
            {
                if (!target.TryGetBounds(out var bounds)) continue;
                if (!ScreenArea.TryGet(bounds, viewProjection, out var area)) continue;
                _targets.Add(target);
                _targetAreas.Add(area);
            }

            for (var i = 0; i < HiddenTiles.All.Count; i++)
            {
                var tile = HiddenTiles.All[i].Renderer;
                if (tile == null || !ScreenArea.TryGet(tile.bounds, viewProjection, out var area)) continue;
                _tileArea = _hasTiles ? ScreenArea.Union(_tileArea, area) : area;
                _hasTiles = true;
            }

            return _targets.Count > 0 || _hasTiles;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;

            var target = resources.activeColorTexture;
            var size = renderGraph.GetTextureDesc(target).CalculateFinalDimensions();

            var color = CreateMask(renderGraph, target, "_SilhouetteColor", GraphicsFormat.R8G8B8A8_UNorm);
            var shape = CreateMask(renderGraph, target, "_SilhouetteShape", GraphicsFormat.R8G8_UNorm);
            var depth = CreateMask(renderGraph, target, "_SilhouetteDepth", CoreUtils.GetDefaultDepthOnlyFormat());

            using (var builder = renderGraph.AddRasterRenderPass<MaskData>("Silhouette Masks", out var data))
            {
                data.Material = _material;
                data.Targets = _targets;
                data.HasTiles = _hasTiles;
                builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(color, 0);
                builder.SetRenderAttachment(shape, 1);
                builder.SetRenderAttachmentDepth(depth);
                builder.AllowGlobalStateModification(true); // for the color of each character
                builder.SetRenderFunc(static (MaskData d, RasterGraphContext context) => DrawMasks(d, context.cmd));
            }

            using (var builder = renderGraph.AddRasterRenderPass<ResultData>("Silhouette Result", out var data))
            {
                var scale = size.y / 1080f;
                FindResultAreas(size, _outlineWidth * scale);

                data.Material = _material;
                data.Color = color;
                data.Shape = shape;
                data.Widths = new Vector4(
                    _outlineWidth * scale / size.x, _outlineWidth * scale / size.y,
                    _tileOutlineWidth * scale / size.x, _tileOutlineWidth * scale / size.y);
                data.CharacterAreas = _resultAreas;
                data.TileArea = _tileArea;
                data.HasTiles = _hasTiles;
                builder.UseTexture(color);
                builder.UseTexture(shape);
                builder.SetRenderAttachment(target, 0);
                builder.SetRenderFunc(static (ResultData d, RasterGraphContext context) => DrawResult(d, context.cmd));
            }
        }

        /// <summary>
        /// The outline lies outside of the character, so its area has to grow. Areas that overlap become one,
        /// otherwise the outline would be blended twice there.
        /// </summary>
        private void FindResultAreas(Vector2Int size, float outlinePixels)
        {
            const float filterPixels = 2f; // the masks are read with a bilinear filter
            var margin = new Vector2((outlinePixels + filterPixels) / size.x, (outlinePixels + filterPixels) / size.y);

            _resultAreas.Clear();
            foreach (var targetArea in _targetAreas)
            {
                var area = ScreenArea.Grow(targetArea, margin);
                for (var i = _resultAreas.Count - 1; i >= 0; i--)
                {
                    if (!area.Overlaps(_resultAreas[i])) continue;
                    area = ScreenArea.Union(area, _resultAreas[i]);
                    _resultAreas.RemoveAt(i);
                    i = _resultAreas.Count; // it is bigger now, check all of them again
                }
                _resultAreas.Add(area);
            }
        }

        /// <summary>Same size as the image, but without MSAA and empty at the start.</summary>
        private static TextureHandle CreateMask(RenderGraph renderGraph, TextureHandle image, string name, GraphicsFormat format)
        {
            var desc = renderGraph.GetTextureDesc(image);
            desc.name = name;
            desc.format = format;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.filterMode = FilterMode.Bilinear;
            desc.wrapMode = TextureWrapMode.Clamp;
            desc.clearBuffer = true;
            desc.clearColor = Color.clear;
            return renderGraph.CreateTexture(desc);
        }

        private static void DrawMasks(MaskData data, RasterCommandBuffer cmd)
        {
            foreach (var target in data.Targets)
            {
                cmd.SetGlobalVector(TintId, CoreUtils.ConvertSRGBToActiveColorSpace(target.Color));

                // "for" instead of "foreach": over an interface foreach makes garbage every frame
                for (var p = 0; p < target.Parts.Count; p++)
                {
                    var (part, materials) = target.Parts[p];
                    if (!SilhouetteTarget.IsShown(part)) continue;
                    for (var i = 0; i < materials; i++) cmd.DrawRenderer(part, data.Material, i, CharacterMaskPass);
                }
            }

            if (!data.HasTiles) return;

            for (var t = 0; t < HiddenTiles.All.Count; t++)
            {
                var tile = HiddenTiles.All[t];
                if (tile.Renderer == null) continue;
                var matrix = tile.Renderer.localToWorldMatrix; // not the one of the Transform, because of static batching
                for (var i = 0; i < tile.SubMeshCount; i++)
                {
                    cmd.DrawMesh(tile.Mesh, matrix, data.Material, tile.FirstSubMesh + i, TileMaskPass);
                }
            }
        }

        private static void DrawResult(ResultData data, RasterCommandBuffer cmd)
        {
            data.Properties.SetTexture(ColorId, data.Color);
            data.Properties.SetTexture(ShapeId, data.Shape);
            data.Properties.SetVector(WidthsId, data.Widths);

            // The tiles first: the characters lie on top of them.
            if (data.HasTiles) DrawArea(data, cmd, data.TileArea, TileResultPass);
            foreach (var area in data.CharacterAreas) DrawArea(data, cmd, area, CharacterResultPass);
        }

        private static void DrawArea(ResultData data, RasterCommandBuffer cmd, Rect area, int shaderPass)
        {
            data.Properties.SetVector(AreaId, new Vector4(area.xMin, area.yMin, area.xMax, area.yMax));
            cmd.DrawProcedural(Matrix4x4.identity, data.Material, shaderPass, MeshTopology.Triangles, 6, 1, data.Properties);
        }
    }
}
