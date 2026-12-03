Shader "Rivals/Battle Grid"
{
    Properties
    {
        _EnemyFill ("Enemy Water Tint", Color) = (0.47, 0.16, 0.23, 1)
        _CrewFill ("Crew Water Tint", Color) = (0.04, 0.35, 0.52, 1)
        _EnemyLine ("Enemy Grid Lines", Color) = (1, 0.43, 0.43, 1)
        _CrewLine ("Crew Grid Lines", Color) = (0.32, 0.83, 1, 1)
        _Gold ("Divider Light", Color) = (1, 0.65, 0.22, 1)
        [PerRendererData] _WarningDim ("Warning Dim", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Name "BattleGrid"
            Tags { "LightMode" = "Universal2D" }
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _EnemyFill;
                half4 _CrewFill;
                half4 _EnemyLine;
                half4 _CrewLine;
                half4 _Gold;
                half _WarningDim;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half Stroke(float distance, float radius)
            {
                return 1.0h - smoothstep(max(0, radius - 0.55), radius + 0.55, distance);
            }

            half Glow(float distance, float radius)
            {
                half falloff = saturate(1.0 - distance / radius);
                return falloff * falloff;
            }

            half4 Over(half4 under, half3 tint, half opacity)
            {
                return under * (1.0h - opacity) + half4(tint * opacity, opacity);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 board = (input.uv - 0.5) * 1.10 + 0.5;
                float2 pixel = max(fwidth(board), 0.00001);
                float size = clamp(_ScaledScreenParams.y / 1500.0, 0.76, 2.0);
                float2 inset = min(board, 1.0 - board) / pixel;
                float edge = min(inset.x, inset.y);
                half inside = smoothstep(-0.6, 0.6, edge);
                half enemySide = step(0.5, board.y);
                half3 fill = lerp(_CrewFill.rgb, _EnemyFill.rgb, enemySide);
                half3 light = lerp(_CrewLine.rgb, _EnemyLine.rgb, enemySide);

                float2 tileUV = frac(board * float2(4, 8));
                float2 cellPixel = pixel * float2(4, 8);
                float2 lineXY = min(tileUV, 1.0 - tileUV) / cellPixel;
                half fillOpacity = inside * lerp(0.31h, 0.27h, enemySide);
                half4 color = half4(fill * 0.70h * fillOpacity, fillOpacity);

                // Keep the grid visible while leaving the pieces and deployment markers brightest.
                float borderDistance = abs(edge);
                float lineDistance = lerp(borderDistance, min(lineXY.x, lineXY.y), inside);
                float radius = lerp(0.80, 0.95, Glow(borderDistance, 2.6 * size)) * size;
                half junction = inside * Glow(max(lineXY.x, lineXY.y), 3.4 * size);
                half3 core = lerp(light, 1.0h, 0.47h + 0.19h * junction);
                color = Over(color, light, Glow(lineDistance, 4.0 * size) * 0.34h);
                color = Over(color, core, Stroke(lineDistance, radius) * 0.82h);

                float divider = abs(board.y - 0.5) / pixel.y;
                half dividerMask = smoothstep(-2.5 * size, 0.3, inset.x);
                half3 goldCore = lerp(_Gold.rgb, half3(1.0h, 1.0h, 0.70h), 0.78h);
                color = Over(color, _Gold.rgb, Glow(divider, 7.0 * size) * dividerMask * 0.74h);
                color = Over(color, goldCore, Stroke(divider, 1.03 * size) * dividerMask * 0.99h);
                return color * lerp(0.67h, 0.44h, _WarningDim);
            }
            ENDHLSL
        }
    }
}
