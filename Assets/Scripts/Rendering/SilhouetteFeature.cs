using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Shows characters behind walls (<see cref="SilhouetteTarget"/>) and the outline of tiles that were hidden for the
/// camera (<see cref="HiddenTiles"/>). Added to the renderers in Assets/Settings, the look is set there as well.
/// <br/>Costs nothing in scenes that have neither of them.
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

        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

    private class SilhouettePass : ScriptableRenderPass
    {
        public static readonly int FillId = Shader.PropertyToID("_SilhouetteFill");
        public static readonly int TileFillId = Shader.PropertyToID("_TileFill");
        public static readonly int TileColorId = Shader.PropertyToID("_TileColor");
        private static readonly int WidthsId = Shader.PropertyToID("_SilhouetteWidths");
        private static readonly int TintId = Shader.PropertyToID("_SilhouetteTint");
        private static readonly int ShapeId = Shader.PropertyToID("_SilhouetteShape");

        // order of the passes in Silhouette.shader
        private const int CharacterPass = 0;
        private const int TilePass = 1;
        private const int CompositePass = 2;

        private readonly Material _material;
        private readonly float _outlineWidth;
        private readonly float _tileOutlineWidth;

        private class PassData
        {
            public Material Material;
            public TextureHandle Color;
            public TextureHandle Shape;
        }

        public SilhouettePass(Material material, float outlineWidth, float tileOutlineWidth)
        {
            _material = material;
            _outlineWidth = outlineWidth;
            _tileOutlineWidth = tileOutlineWidth;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.cameraDepthTexture.IsValid()) return;

            var target = resources.activeColorTexture;
            var size = renderGraph.GetTextureDesc(target).CalculateFinalDimensions();
            SetWidths(size);

            var color = CreateMask(renderGraph, target, "_SilhouetteColor", GraphicsFormat.R8G8B8A8_UNorm);
            var shape = CreateMask(renderGraph, target, "_SilhouetteShape", GraphicsFormat.R8G8_UNorm);
            var depth = CreateMask(renderGraph, target, "_SilhouetteDepth", CoreUtils.GetDefaultDepthOnlyFormat());

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Silhouette Masks", out var data))
            {
                data.Material = _material;
                builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(color, 0);
                builder.SetRenderAttachment(shape, 1);
                builder.SetRenderAttachmentDepth(depth);
                builder.AllowGlobalStateModification(true); // for the color of each character
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) => DrawMasks(d, context.cmd));
            }

            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Silhouette Composite", out var data))
            {
                data.Material = _material;
                data.Color = color;
                data.Shape = shape;
                builder.UseTexture(color);
                builder.UseTexture(shape);
                builder.SetRenderAttachment(target, 0);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext context) =>
                {
                    d.Material.SetTexture(ShapeId, d.Shape);
                    Blitter.BlitTexture(context.cmd, d.Color, new Vector4(1f, 1f, 0f, 0f), d.Material, CompositePass);
                });
            }
        }

        private void SetWidths(Vector2Int size)
        {
            var scale = size.y / 1080f;
            _material.SetVector(WidthsId, new Vector4(
                _outlineWidth * scale / size.x, _outlineWidth * scale / size.y,
                _tileOutlineWidth * scale / size.x, _tileOutlineWidth * scale / size.y));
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

        private static void DrawMasks(PassData data, RasterCommandBuffer cmd)
        {
            // "for" instead of "foreach": no garbage every frame
            var targets = SilhouetteTarget.Active;
            for (var t = 0; t < targets.Count; t++)
            {
                var target = targets[t];
                cmd.SetGlobalVector(TintId, CoreUtils.ConvertSRGBToActiveColorSpace(target.Color));

                for (var p = 0; p < target.Parts.Count; p++)
                {
                    var (part, materials) = target.Parts[p];
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                    for (var i = 0; i < materials; i++) cmd.DrawRenderer(part, data.Material, i, CharacterPass);
                }
            }

            for (var t = 0; t < HiddenTiles.All.Count; t++)
            {
                var tile = HiddenTiles.All[t];
                if (tile.Renderer == null) continue;
                var matrix = tile.Renderer.localToWorldMatrix; // not the one of the Transform, because of static batching
                for (var i = 0; i < tile.SubMeshCount; i++)
                {
                    cmd.DrawMesh(tile.Mesh, matrix, data.Material, tile.FirstSubMesh + i, TilePass);
                }
            }
        }
    }
}
