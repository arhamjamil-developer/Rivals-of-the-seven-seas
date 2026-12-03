Shader "Rivals/Harbor Water"
{
    Properties
    {
        [PerRendererData] _MainTex ("Harbor Painting", 2D) = "white" {}
        _Motion ("Motion", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Motion;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            float WaterMask(float2 uv)
            {
                // These soft boundaries follow the open water in the Harbor at Dusk painting.
                float foreground = 1 - smoothstep(.350, .366, uv.y);

                float leftShore = .448 + .16 * smoothstep(.09, .35, uv.x);
                float leftOfShip = lerp(.257, .335, smoothstep(.39, .59, uv.y));
                float leftWater = (1 - smoothstep(leftShore - .014, leftShore, uv.y)) *
                    (1 - smoothstep(leftOfShip - .015, leftOfShip, uv.x));

                float rightOfShip = lerp(.53, .60, smoothstep(.39, .52, uv.y));
                float rightShore = lerp(.77, .665, smoothstep(.46, .62, uv.y));
                float channel = smoothstep(rightOfShip, rightOfShip + .015, uv.x) *
                    (1 - smoothstep(rightShore - .016, rightShore, uv.x)) *
                    (1 - smoothstep(.626, .645, uv.y));

                return max(foreground, max(leftWater, channel));
            }

            float LanternHalo(float2 uv, float2 center, float radius)
            {
                float2 offset = (uv - center) * float2(1, 1.78) / radius;
                return 1 - smoothstep(0, 1, dot(offset, offset));
            }

            float WarmLight(half3 color)
            {
                return smoothstep(.04, .22, color.r - color.b) * smoothstep(.09, .4, color.r);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                half4 painting = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float warmLight = WarmLight(painting.rgb);

                // Anchor the glow to lanterns in the painting's original UV coordinates.
                float lanternGlow = LanternHalo(uv, float2(.117, .781), .038);
                lanternGlow += LanternHalo(uv, float2(.125, .566), .027);
                lanternGlow += LanternHalo(uv, float2(.320, .476), .028);
                lanternGlow += LanternHalo(uv, float2(.434, .461), .030);
                lanternGlow += LanternHalo(uv, float2(.661, .583), .026);
                lanternGlow += LanternHalo(uv, float2(.877, .407), .025);
                half3 glow = half3(.12, .061, .018) * lanternGlow;

                // Keep painted gold highlights stationary and move the cooler water and foam.
                float motion = WaterMask(uv) * (1 - saturate(max(warmLight, lanternGlow))) * _Motion;
                if (motion <= 0) return half4(saturate(painting.rgb + glow), painting.a) * input.color;

                float time = _Time.y;
                float depth = 1 - smoothstep(.22, .65, uv.y);
                float swell = sin(uv.y * 92 + uv.x * 13 - time * 1.28);
                float chop = sin(uv.y * 209 - uv.x * 31 - time * 2.45);
                float2 ripples = float2(swell + .42 * chop, sin(uv.x * 43 + uv.y * 62 + time * .9));
                ripples *= lerp(float2(.0009, .00045), float2(.0030, .0015), depth);

                // Follow the pale foam diagonally behind the foreground ship.
                float wakeCenter = lerp(.09, .54, smoothstep(.245, .435, uv.y));
                float wake = (1 - smoothstep(.065, .155, abs(uv.x - wakeCenter))) *
                    smoothstep(.22, .27, uv.y) * (1 - smoothstep(.44, .48, uv.y)) *
                    smoothstep(.12, .52, min(painting.r, painting.g));
                float wakeWave = sin(uv.y * 170 - uv.x * 64 + time * 3.15);
                ripples += float2(-.0032, -.0017) * wakeWave * wake;

                float2 warpedUV = saturate(uv + ripples * motion);
                half4 animated = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUV);
                float waterBlend = motion * WaterMask(warpedUV) * (1 - WarmLight(animated.rgb));
                painting.rgb = lerp(painting.rgb, animated.rgb, waterBlend);
                painting.rgb *= 1 + waterBlend * (.027 * swell + .10 * wake * wakeWave);
                return half4(saturate(painting.rgb + glow), painting.a) * input.color;
            }
            ENDHLSL
        }
    }
}
