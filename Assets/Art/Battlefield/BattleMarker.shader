Shader "Rivals/Battle Marker"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,.6,.1,.7)
        _Burst ("Burst", Range(0,1)) = 0
        _Target ("Drop Target", Range(0,1)) = 0
        _Motion ("Motion", Range(0,1)) = 1
        _Preview ("Preview Style", Float) = 0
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Burst;
                half _Target;
                half _Motion;
                half _Preview;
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
                float2 centered = input.uv * 2 - 1;
                float2 p = abs(centered);
                float rim = max(p.x,p.y);
                half fill = (1.0h - smoothstep(.75,1.0,rim)) * .19h;
                half corner = (1.0h - smoothstep(.03,.10,abs(rim-.84))) * smoothstep(.5,.73,min(p.x,p.y));
                half stroke = fill + corner * (.75h + .15h * sin(_Time.y * 5) * _Motion);
                float inset = abs(rim - .72);
                half bracket = (1 - smoothstep(.024, .062, inset)) * smoothstep(.31, .39, min(p.x,p.y));
                half inner = (1 - smoothstep(.008, .045, abs(rim - .57))) * .23h;
                half compass = (1 - smoothstep(.025, .072, abs(p.x + p.y - .24))) * (1 - smoothstep(.31, .38, rim));
                half sheen = .9h + .1h * sin(_Time.y * 4) * _Motion;
                stroke = lerp(stroke, saturate(fill * 1.65h + bracket + inner + compass * .72h) * sheen, _Target);
                half ring = 1.0h - smoothstep(.025,.17,abs(length(p)-.58));
                half alpha = saturate(lerp(stroke, ring, _Burst)) * _Tint.a;
                half3 color = lerp(_Tint.rgb, lerp(_Tint.rgb, half3(.98,.94,.77), bracket * .32h), _Target);
                if (_Preview > 1.5h)
                {
                    float chevron = abs(centered.y - (p.x - .27));
                    alpha = (1 - smoothstep(.065, .12, chevron)) * (1 - smoothstep(.46, .58, p.x)) * .78h * _Tint.a;
                }
                else if (_Preview > 0)
                {
                    float diamond = abs(p.x + p.y - .44);
                    float outline = 1 - smoothstep(.025, .067, diamond);
                    alpha = (outline * .70h + fill * .48h) * _Preview * _Tint.a;
                }
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
