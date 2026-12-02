Shader "Rivals/Ship Hull"
{
    Properties { [PerRendererData] _MainTex ("Ship Sprite", 2D) = "white" {} }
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
                half alpha = smoothstep(.22h, .58h, hull.a);
                half gleam = .976h + .024h * sin(input.uv.x * 8.0 - _Time.y * 1.15);
                return half4(hull.rgb * (alpha * gleam), alpha);
            }
            ENDHLSL
        }
    }
}
