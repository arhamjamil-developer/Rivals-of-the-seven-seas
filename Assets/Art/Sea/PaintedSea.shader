Shader "Rivals/Painted Sea"
{
    Properties
    {
        [NoScaleOffset] _WaterPaint ("Painted Water", 2D) = "white" {}
        [NoScaleOffset] _VoyagePaint ("Seven Seas Artwork", 2D) = "black" {}
        _VoyageRect ("Voyage Artwork Region", Vector) = (0,0,1,1)
        _VoyageStrength ("Voyage Art Strength", Range(0, 1)) = 0
        _ChartView ("Home View Center and Extents", Vector) = (0,0,0,0)
        _DeepTint ("Deep Water", Color) = (0.027, 0.088, 0.166, 1)
        _CurrentTint ("Turquoise Current", Color) = (0.085, 0.53, 0.66, 1)
        _FoamTint ("Seafoam", Color) = (0.70, 0.92, 0.95, 1)
        _TileSize ("Tile Size in World Units", Float) = 7.4
        _FlowSpeed ("Current Speed", Range(0, 2)) = 1
        _Swell ("Swell Strength", Range(0, 1)) = 0.52
        _FoamAmount ("Foam Strength", Range(0, 1)) = 0.65
        _EdgeCurrent ("Surge at Edges", Range(0, 1)) = 0.72
        _BoardWidth ("Calm Water Half Width", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Opaque" }
        Pass
        {
            Name "PaintedSea"
            Tags { "LightMode" = "Universal2D" }
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_WaterPaint);
            SAMPLER(sampler_WaterPaint);
            TEXTURE2D(_VoyagePaint);
            SAMPLER(sampler_VoyagePaint);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepTint;
                half4 _CurrentTint;
                half4 _FoamTint;
                float _TileSize;
                float _FlowSpeed;
                float _Swell;
                half _FoamAmount;
                half _EdgeCurrent;
                float _BoardWidth;
                float4 _VoyageRect;
                float4 _ChartView;
                half _VoyageStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 seaPosition : TEXCOORD0;
                float4 view : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.view = ComputeScreenPos(position.positionCS);
                output.seaPosition = position.positionWS.xy - TransformObjectToWorld(float3(0, 0, 0)).xy;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 sea = input.seaPosition;
                float time = _Time.y * _FlowSpeed;
                float2 uv = float2(sea.x + sea.y * 0.12, sea.y - sea.x * 0.12)
                    / max(_TileSize, 0.1) + float2(0.51, 0.54);

                // Move the painted ridges at different speeds so the sea swells as it flows.
                float2 swell = sin(float2(sea.y * 1.12 + sea.x * 0.28, sea.x * 1.36 - sea.y * 0.53)
                                   + time * float2(0.54, -0.48));
                float2 waterUV = uv + swell * (0.024 * _Swell) + time * float2(-0.013, 0.009);
                float2 foamUV = float2(uv.x * 0.88 + uv.y * 0.68, uv.y * 0.88 - uv.x * 0.68)
                    + float2(0.48, 0.29) - swell.yx * (0.031 * _Swell) + time * float2(-0.021, 0.015);

                half3 paint = SAMPLE_TEXTURE2D(_WaterPaint, sampler_WaterPaint, waterUV).rgb;
                half3 crossingPaint = SAMPLE_TEXTURE2D(_WaterPaint, sampler_WaterPaint, foamUV).rgb;

                // Stronger broken surf passes beside the quieter staging area.
                float brokenEdge = sea.x + 0.34 * swell.x;
                half edge = smoothstep(_BoardWidth - 0.22, _BoardWidth + 1.02, abs(brokenEdge)) * _EdgeCurrent;
                half current = smoothstep(0.026h, 0.22h, crossingPaint.g);
                half ridges = smoothstep(0.10h, 0.38h, max(paint.g, crossingPaint.g * 0.88h));
                half pulse = 0.72h + 0.28h * sin(sea.x * 1.8 + sea.y * 1.7 - time * 1.35);
                half3 color = lerp(paint, _DeepTint.rgb, 0.22h - edge * 0.13h);
                color = lerp(color, _CurrentTint.rgb, current * (0.10h + edge * 0.35h));
                half foam = ridges * pulse * _FoamAmount * (0.13h + edge * 0.76h);
                half spray = smoothstep(0.30h, 0.57h, paint.g) * edge * pulse * 0.24h;
                color = lerp(color, _FoamTint.rgb, saturate(foam + spray));
                if (_VoyageStrength > 0.5h)
                {
                    float2 frame = input.view.xy / input.view.w;
                    half blend = 1;
                    if (_ChartView.z > 0)
                    {
                        frame = (sea - _ChartView.xy) / max(_ChartView.zw * 2, 0.1) + 0.5;
                        float2 distanceFromCenter = abs(frame - 0.5) * 2;
                        blend = 1 - smoothstep(0.73, 1.07, max(distanceFromCenter.x, distanceFromCenter.y));
                    }
                    frame = saturate(frame + swell * .006);
                    half3 regionalWater = SAMPLE_TEXTURE2D(_VoyagePaint, sampler_VoyagePaint,
                        _VoyageRect.xy + frame * _VoyageRect.zw).rgb;
                    half glint = foam * .26h + spray * .22h;
                    color = lerp(color, lerp(regionalWater * .79h, _FoamTint.rgb, glint), blend);
                }
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
