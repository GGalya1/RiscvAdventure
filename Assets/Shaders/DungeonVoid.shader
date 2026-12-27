// Slowly flowing colors around the level, inspired by the void in Hotline Miami, but cold and muted.
//
// Used as a skybox, so it only costs something where no geometry covers it. No textures, no noise functions,
// just a few sine waves: cheap enough for integrated graphics.
//
// The pattern lives on the screen and not on the sky sphere: our camera never rotates and has a small field of
// view, on a normal skybox one would only ever see one tiny, motionless spot.
Shader "RISCadventure/Dungeon Void"
{
    Properties
    {
        [Header(Colors)]
        _ColorA ("Color A", Color) = (0.055, 0.075, 0.140, 1)
        _ColorB ("Color B", Color) = (0.070, 0.215, 0.255, 1)
        _ColorC ("Color C", Color) = (0.165, 0.150, 0.310, 1)
        _ColorD ("Color D", Color) = (0.105, 0.225, 0.365, 1)
        _Brightness ("Brightness", Range(0, 2)) = 1.1

        [Header(Movement)]
        _CycleSpeed ("Color change speed", Range(0, 0.3)) = 0.045
        _FlowSpeed ("Flow speed", Range(0, 2)) = 0.35

        [Header(Shape)]
        _Scale ("Pattern size (bigger = finer)", Range(0.3, 6)) = 2.2
        _Warp ("Waviness", Range(0, 1.5)) = 0.75
        _ColorSpread ("Colors visible at once", Range(0, 1.5)) = 0.7
        _Bands ("Hard color steps (0 = smooth)", Range(0, 24)) = 0

        [Header(Shimmer)]
        [HDR] _ShimmerColor ("Shimmer color", Color) = (0.300, 0.560, 0.640, 1)
        _Shimmer ("Shimmer strength", Range(0, 1)) = 0.5

        [Header(Depth)]
        _Parallax ("Moves with the camera (0 = glued to the screen)", Range(0, 0.1)) = 0.02
        _Vignette ("Darker towards the edges", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorA;
                float4 _ColorB;
                float4 _ColorC;
                float4 _ColorD;
                float4 _ShimmerColor;
                float _Brightness;
                float _CycleSpeed;
                float _FlowSpeed;
                float _Scale;
                float _Warp;
                float _ColorSpread;
                float _Bands;
                float _Shimmer;
                float _Parallax;
                float _Vignette;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 cameraOffset : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                // Camera position along its own right / up axis = how far the picture has scrolled.
                output.cameraOffset = float2(
                    dot(UNITY_MATRIX_V[0].xyz, _WorldSpaceCameraPos),
                    dot(UNITY_MATRIX_V[1].xyz, _WorldSpaceCameraPos)) * _Parallax;
                return output;
            }

            // Endless loop A -> B -> C -> D -> A, position 1 is the start again.
            float3 Palette(float position)
            {
                float x = frac(position) * 4.0;
                float3 color = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.0, 1.0, x));
                color = lerp(color, _ColorC.rgb, smoothstep(1.0, 2.0, x));
                color = lerp(color, _ColorD.rgb, smoothstep(2.0, 3.0, x));
                return lerp(color, _ColorA.rgb, smoothstep(3.0, 4.0, x));
            }

            // Small fixed noise per pixel, hides the stripes that dark gradients get with 8 bit colors.
            float Dither(float2 pixel)
            {
                return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.5;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float2 centered = (uv - 0.5) * float2(_ScaledScreenParams.x / _ScaledScreenParams.y, 1.0);
                float time = _Time.y * _FlowSpeed;

                // Every wave bends the coordinates for the next one. This turns boring sines into liquid.
                float2 p = (centered + input.cameraOffset) * _Scale;
                p += _Warp * sin(p.yx * 1.7 + float2(time * 0.9, time * 0.7 + 1.3));
                p += _Warp * 0.6 * sin(p.yx * 2.3 + float2(-time * 0.6 + 4.1, time * 0.8));
                p += _Warp * 0.35 * sin(p.yx * 3.9 + float2(time * 0.5, -time * 1.1 + 2.7));

                float flow = 0.5 + 0.5 * sin(p.x * 1.3 + p.y * 0.9 + time * 0.4);
                if (_Bands >= 1.0) flow = floor(flow * _Bands + 0.5) / _Bands;

                // The whole palette moves on with the time, the flow only decides who is ahead.
                float3 color = Palette(flow * _ColorSpread + _Time.y * _CycleSpeed);

                // Thin light veins where a second wave crosses zero.
                float vein = 1.0 - abs(sin(p.x * 0.8 - p.y * 1.4 - time * 0.5));
                vein = vein * vein * vein;
                vein = vein * vein;
                color += _ShimmerColor.rgb * (vein * flow * _Shimmer * 0.35);

                color *= _Brightness * saturate(1.0 - _Vignette * dot(centered, centered));
                color += Dither(input.positionCS.xy) / 255.0 * 0.5;
                return float4(max(color, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
