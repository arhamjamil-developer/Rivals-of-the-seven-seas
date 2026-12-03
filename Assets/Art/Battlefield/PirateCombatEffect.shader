Shader "Rivals/Pirate Combat Effect"
{
    Properties
    {
        _Tint ("Effect Tint", Color) = (1,.52,.1,1)
        _Phase ("Frame Progress", Range(0,1)) = .3
        _Shape ("Effect Shape", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Combat Effect"
            Tags { "LightMode"="Universal2D" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Phase, _Shape;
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

            float Band(float distance, float width)
            {
                return 1.0 - smoothstep(width * .27, width, abs(distance));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float t = _Phase;
                float radius = length(p);
                float angle = atan2(p.y, p.x + 1e-5);
                float life = smoothstep(0.0, .10, t) * (1.0 - smoothstep(.35, 1.0, t));
                float mask, hot;
                if (_Shape < .5) // Orange impact and splinter sparks.
                {
                    float grain = pow(saturate(.5 + .5 * sin(angle * 9.0 + .52 * sin(angle * 4.0))), 7.0);
                    float sparks = grain * Band(radius - (.22 + t * .63), .11 + grain * .14);
                    float core = (1 - smoothstep(.05, .4, radius)) * (1 - smoothstep(.16, .53, t));
                    hot = sparks + core;
                    mask = saturate(hot + Band(radius - (.18 + .58 * t), .065) * .56);
                }
                else if (_Shape < 1.5) // Cut with a sharp white edge and tapered trail.
                {
                    float2 arcPoint = p + float2(.23 + t * .19, .03);
                    float arc = length(arcPoint * float2(.86, 1.23)) - (.55 + t * .12);
                    float taper = smoothstep(-.22, .37, p.x) * (1 - smoothstep(.54, .93, abs(p.y)));
                    hot = Band(arc, .075) * taper;
                    mask = saturate(hot + Band(arc + .07, .18) * taper * .52);
                }
                else if (_Shape < 2.5) // Cannon trail or thrown projectile.
                {
                    float head = length((p - float2(.35, 0)) * float2(2.5, .9));
                    hot = 1 - smoothstep(.04, .48, head);
                    float trail = Band(p.y + (.12 + .11 * t) * sin(p.x * 15), .28) *
                        smoothstep(-1.0, -.02, p.x) * (1 - smoothstep(.23, .7, p.x));
                    mask = saturate(hot + trail * .80);
                    life = smoothstep(0, .08, t) * (1 - smoothstep(.82, 1, t));
                }
                else if (_Shape < 3.5) // Foamy water and wake rings.
                {
                    float ripple = radius - (.23 + .62 * t) + sin(angle * 11.0 + t * 5.4) * .055;
                    float crests = smoothstep(-.43, .78, sin(angle * 15.0 - t * 6.0));
                    hot = Band(ripple, .070) * crests;
                    mask = saturate(hot + Band(ripple + .12, .14) * .67 + Band(ripple - .17, .08) * crests * .32);
                }
                else if (_Shape < 4.5) // Salt magic, runes, and bell harmonics.
                {
                    float glyph = radius - (.51 + .20 * t);
                    float glyphTicks = smoothstep(.64, .99, sin(angle * 10 + t * 2));
                    hot = Band(glyph, .054) * (.67 + .33 * glyphTicks);
                    mask = saturate(hot + Band(glyph + .13, .048) * .53 + Band(glyph - .074, .11) * glyphTicks * .57);
                }
                else if (_Shape < 5.5) // Ship fittings, shield, and bracing.
                {
                    float2 face = abs(p);
                    float hex = max(face.x, .50 * face.x + .86 * face.y) - (.54 + .16 * t);
                    hot = Band(hex, .06) * smoothstep(-.70, .30, p.y + p.x * .36);
                    mask = saturate(hot + Band(hex, .23) * .28 + (1 - smoothstep(.12, .58, radius)) * .22);
                }
                else if (_Shape < 6.5) // Barrel smoke and cannon recoil.
                {
                    float bulges = radius + .075 * sin(angle * 5.0 + t * 2) + .054 * sin(angle * 9.0);
                    mask = (1 - smoothstep(.22 + .09*t, .53 + .28*t, bulges)) * .70;
                    hot = (1 - smoothstep(.06, .41, bulges)) * (1 - smoothstep(.1, .45, t)) * .50;
                }
                else if (_Shape < 7.5) // Spirit chains and electric tether.
                {
                    float2 links = float2((frac(p.x * 2.4 - t * .9) - .5) * 2, p.y * 2.2);
                    hot = Band(length(links * float2(.88, 1.3)) - .62, .12) * (1 - smoothstep(.79, .97, abs(p.x)));
                    mask = saturate(hot + Band(p.y, .29) * (1 - smoothstep(.3, 1.0, abs(p.x))) * .30);
                }
                else if (_Shape < 8.5) // Inset warning stripes and a low-opacity countdown fill.
                {
                    float edge = max(abs(p.x), abs(p.y));
                    float stripes = smoothstep(.28, .72, frac((p.x + p.y) * 5));
                    float border = Band(edge - .80, .059);
                    float fill = (1 - smoothstep(.72, .77, edge)) * (1 - smoothstep(t * 1.54 - .77, t * 1.54 - .69, p.y));
                    hot = border * stripes;
                    mask = saturate(border * (.42 + .58 * stripes) + fill * .22);
                    life = 1;
                }
                else if (_Shape < 9.5) // Short directional cannon flash.
                {
                    float taper = smoothstep(-.42, .04, p.x) * (1 - smoothstep(.22, .94, p.x));
                    float plume = abs(p.y) / max(.14, .49 - p.x * .30);
                    hot = taper * (1 - smoothstep(.10, .53, plume));
                    mask = max(hot, taper * (1 - smoothstep(.35, 1, plume)) * .7);
                }
                else // Pointed wood fragment with a narrow highlight.
                {
                    float shard = abs(p.y - .18 * p.x) + .65 * abs(p.x);
                    mask = 1 - smoothstep(.48, .71, shard);
                    hot = mask * .21 * smoothstep(-.25, .30, p.y);
                }
                half opacity = saturate(mask * life * _Tint.a) * (1 - smoothstep(.88, 1.0, max(abs(p.x), abs(p.y))));
                half3 color = lerp(_Tint.rgb, half3(1,.95,.84), saturate(hot * .78));
                return half4(color * opacity, opacity);
            }
            ENDHLSL
        }
    }
}
