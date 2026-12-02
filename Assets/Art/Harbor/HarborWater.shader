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
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float water = 1 - smoothstep(.39, .59, uv.y);
                float time = _Time.y;
                float y = uv.y * 92 + sin(uv.x * 19 + time * .71) * 2.4;
                uv.x += sin(y - time * 1.36) * .0028 * water * _Motion;
                uv.y += sin(uv.x * 44 + time * .91) * .0014 * water * _Motion;
                half4 paint = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv));
                half motionGlint = (half)(smoothstep(.64, .98, sin(y + time * 1.2)) * water * _Motion * .06);
                paint.rgb *= 1 + motionGlint;
                return paint * input.color;
            }
            ENDHLSL
        }
    }
}
