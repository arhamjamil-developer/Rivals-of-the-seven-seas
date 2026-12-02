Shader "Rivals/Broadside Wake"
{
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
                float x = input.uv.x * 2.0 - 1.0;
                float t = _Time.y;
                float bowShape = .37 + .34 * x * x;
                float band = input.uv.y - bowShape;
                float run = sin(x * 35.0 - t * 1.9 + sin(x * 13.0 + t * .85) * 1.4);
                float foam = sin(x * 88.0 + input.uv.y * 41.0 + t * 2.9)
                    * sin(x * 43.0 - input.uv.y * 26.0 - t * 1.6);
                half edge = (1.0h - smoothstep(.83, 1.0, abs(x))) * smoothstep(.02, .14, input.uv.y);
                half breakLine = smoothstep(.18, .74, run * .55 + foam * .55);
                half crest = (1.0h - smoothstep(.015, .095, abs(band + run * .045))) * breakLine;
                half churn = (1.0h - smoothstep(.04, .33, abs(band))) * (.14h + .16h * breakLine);
                half opacity = saturate(crest * .74h + churn) * edge;
                half3 color = lerp(half3(.025h,.31h,.48h), half3(.69h,.94h,1.0h), crest);
                return half4(color * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
