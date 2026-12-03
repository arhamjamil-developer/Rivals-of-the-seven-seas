Shader "Rivals/Pirate Unit Flash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unit Sprite", 2D) = "white" {}
        _Hit ("Impact Flash", Range(0,1)) = 0
        _Charge ("Windup", Range(0,1)) = 0
        _Fade ("Opacity", Range(0,1)) = 1
        _Spirit ("Revive Tint", Range(0,1)) = 0
        _Strike ("Strike Highlight", Range(0,1)) = 0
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
                half _Hit, _Charge, _Fade, _Spirit, _Strike;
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
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half3 light = lerp(sprite.rgb, sprite.rgb * half3(1.21h, 1.045h, .88h) + half3(.03h,.014h,0), _Charge);
                light = lerp(light, half3(1.0h,.81h,.53h), _Hit * .73h);
                light = lerp(light, half3(.71h,.51h,1.0h), _Spirit * .81h);
                half metal = smoothstep(.24h,.69h,max(sprite.r,max(sprite.g,sprite.b)));
                light += metal * _Strike * _Strike * half3(.27h,.13h,.035h);
                light = saturate(light * 1.12h + .025h);
                half alpha = sprite.a * _Fade;
                return half4(light * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
