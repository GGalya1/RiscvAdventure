// Used by SilhouetteFeature.cs, not meant for materials of objects.
//
// Pass 0 + 1 draw two small helper textures ("masks"):
//   color: color of the character, only where something covers it
//   shape: r = character (covered or not), g = tile that was hidden for the camera
// Pass 2 looks for the edges in them and draws the result over the finished image.
// Edges are searched in the image and not on the mesh, so low poly models with hard edges have no gaps.
Shader "Hidden/Silhouette"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        // One thing is in front of another only if it is this much closer to the camera (meters).
        // Without it, surfaces that touch each other would flicker.
        #define MIN_DISTANCE 0.1

        float4 _SilhouetteTint;

        struct MaskVaryings
        {
            float4 positionCS : SV_POSITION;
        };

        struct Masks
        {
            float4 color : SV_Target0;
            float4 shape : SV_Target1;
        };

        MaskVaryings MaskVertex(float3 positionOS : POSITION)
        {
            MaskVaryings output;
            output.positionCS = TransformObjectToHClip(positionOS);
            return output;
        }

        float ToMeters(float rawDepth)
        {
            return unity_OrthoParams.w > 0.5 ? LinearDepthToEyeDepth(rawDepth) : LinearEyeDepth(rawDepth, _ZBufferParams);
        }

        // How far this pixel is behind the finished image. Negative = in front of it.
        float MetersBehindScene(float4 positionCS)
        {
            return ToMeters(positionCS.z) - ToMeters(LoadSceneDepth(uint2(positionCS.xy)));
        }
        ENDHLSL

        // ---------------------------------------------------------------- masks
        Pass
        {
            Name "Character Mask"
            // Own depth buffer: only the front of the character counts, so it never covers itself.
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment CharacterFragment

            Masks CharacterFragment(MaskVaryings input)
            {
                float covered = MetersBehindScene(input.positionCS) > MIN_DISTANCE ? 1.0 : 0.0;

                Masks output;
                output.color = float4(_SilhouetteTint.rgb, 1.0) * covered;
                output.shape = float4(1.0, 0.0, 0.0, 0.0);
                return output;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Hidden Tile Mask"
            ZWrite Off
            ZTest Always
            Cull Back
            Blend One One // adds to the shape, the characters stay as they are

            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment TileFragment

            Masks TileFragment(MaskVaryings input)
            {
                // Only where the tile would be in front of everything that is still there.
                if (MetersBehindScene(input.positionCS) > -MIN_DISTANCE) discard;

                Masks output;
                output.color = 0.0;
                output.shape = float4(0.0, 1.0, 0.0, 0.0);
                return output;
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- result
        Pass
        {
            Name "Composite"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One OneMinusSrcAlpha // premultiplied

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CompositeFragment
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define DIRECTIONS 8

            TEXTURE2D_X(_SilhouetteShape);
            float4 _SilhouetteWidths; // xy = size of the character outline in uv, zw = the same for tiles
            float4 _TileColor;
            float _SilhouetteFill;
            float _TileFill;

            float4 SampleColor(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0); }
            float4 SampleShape(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_SilhouetteShape, sampler_LinearClamp, uv, 0); }

            // The strongest color around this pixel = the character made bigger.
            float4 Grow(float2 uv)
            {
                float4 best = 0.0;
                for (int i = 0; i < DIRECTIONS; i++)
                {
                    float2 direction;
                    sincos(i * (TWO_PI / DIRECTIONS), direction.y, direction.x);
                    float4 outer = SampleColor(uv + direction * _SilhouetteWidths.xy);
                    float4 inner = SampleColor(uv + direction * _SilhouetteWidths.xy * 0.5);
                    if (outer.a > best.a) best = outer;
                    if (inner.a > best.a) best = inner;
                }
                return best;
            }

            // 1 at the rim of the hidden tiles, 0 in the middle. Tiles next to each other become one shape.
            float TileEdge(float2 uv, float tile)
            {
                float2 w = _SilhouetteWidths.zw;
                float around = min(
                    min(SampleShape(uv + float2(w.x, 0)).g, SampleShape(uv - float2(w.x, 0)).g),
                    min(SampleShape(uv + float2(0, w.y)).g, SampleShape(uv - float2(0, w.y)).g));
                return saturate(tile - around);
            }

            float4 CompositeFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 shape = saturate(SampleShape(uv).rg);

                float4 outline = Grow(uv) * (1.0 - shape.r); // only outside of the body
                float4 result = outline + SampleColor(uv) * _SilhouetteFill * (1.0 - outline.a);

                float tile = max(TileEdge(uv, shape.g) * _TileColor.a, shape.g * _TileFill) * (1.0 - shape.r);
                return result + float4(_TileColor.rgb * tile, tile) * (1.0 - result.a);
            }
            ENDHLSL
        }
    }
}
