Shader "Rivals/Ship Hull"
{
    Properties
    {
        [PerRendererData] _MainTex ("Ship Sprite", 2D) = "white" {}
        [PerRendererData] _AdmiralPennant ("Admiral Pennant", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half _AdmiralPennant;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 hull = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half cloth = smoothstep(.025h, .14h, min(hull.g, hull.b) - hull.r);
                half gold = max(hull.g, hull.b);
                hull.rgb = lerp(hull.rgb, half3(gold * 1.40h, gold * .88h, gold * .24h), cloth * _AdmiralPennant);
                half alpha = smoothstep(.22h, .58h, hull.a);
                half gleam = .976h + .024h * sin(input.uv.x * 8.0 - _Time.y * 1.15);
                return half4(hull.rgb * (alpha * gleam), alpha);
            }
            ENDHLSL
        }
    }
}
