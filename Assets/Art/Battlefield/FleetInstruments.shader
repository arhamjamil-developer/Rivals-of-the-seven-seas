Shader "Rivals/Fleet Instruments"
{
    Properties
    {
        [PerRendererData] _MainTex ("Canvas Texture", 2D) = "white" {}
        _Mode ("Frame / Hull / Energy", Float) = 0
        _Size ("Canvas Size", Vector) = (640,80,0,0)
        _Value ("Current", Float) = 1
        _After ("After Spending / Previous Hull", Float) = 1
        _Segments ("Marks", Float) = 18
        _Recharge ("Next Energy", Range(0,1)) = 0
        _Pulse ("Hull Impact", Range(0,1)) = 0
        _Motion ("Motion", Range(0,1)) = 1
        _Critical ("Critical Hull", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Size;
            float _Mode, _Value, _After, _Segments, _Recharge, _Pulse, _Motion, _Critical;

            struct Vertex
            {
                float4 position : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Surface
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Surface Vert(Vertex input)
            {
                Surface output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half Hash(float2 seed)
            {
                return frac(sin(dot(seed, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 Frame(Surface input)
            {
                float2 uv = input.uv;
                float2 size = max(_Size.xy, 1);
                float2 edge = min(uv, 1 - uv) * size;
                float outline = min(min(edge.x, edge.y), (edge.x + edge.y - 8) * 0.7071);
                half inside = smoothstep(0.0, 1.4, outline);
                half grain = Hash(floor(uv * size * 0.83));
                half wood = 0.5h + 0.5h * sin(uv.y * 133 + sin(uv.x * 9) * 0.9);
                half3 navy = lerp(half3(.006,.017,.026), half3(.024,.048,.06), uv.y);
                navy += (wood * 0.012 + grain * .008) * half3(1,.65,.38);
                half light = smoothstep(1.3, 2.4, outline) * (1 - smoothstep(3.8, 5.2, outline));
                half shade = smoothstep(0.5, 1.5, outline) * (1 - smoothstep(6, 8, outline));
                half3 brass = lerp(half3(.28,.125,.028), half3(.92,.61,.22), saturate(uv.y * .78 + grain * .22));
                half3 color = lerp(navy, half3(.095,.044,.013), shade);
                color = lerp(color, brass, light);
                color += (1 - smoothstep(0.35, 1.15, abs(outline - 9))) * half3(.105,.055,.016);
                float stud = length(edge - float2(15, 15));
                color = lerp(color, lerp(half3(.13,.053,.01), half3(.91,.62,.26), saturate((edge.y - 11) / 7)),
                    (1 - smoothstep(2.3, 3.5, stud)) * smoothstep(29, 38, min(size.x, size.y)));
                return half4(color, inside);
            }

            half4 Hull(Surface input)
            {
                float2 uv = input.uv;
                float2 size = max(_Size.xy, 1);
                float2 edge = min(uv, 1 - uv) * size;
                half boundary = min(min(edge.x, edge.y), (edge.x + edge.y - 4) * .7071);
                half frame = 1 - smoothstep(1.6, 3.8, boundary);
                float units = uv.x * _Segments;
                half seam = smoothstep(.012, .05, min(frac(units), 1 - frac(units)));
                half fill = 1 - smoothstep(_Value - .004, _Value + .004, uv.x);
                half trail = (1 - smoothstep(_After - .004, _After + .004, uv.x)) * (1 - fill);
                half3 teak = lerp(half3(.015,.015,.014), half3(.082,.044,.019), .26 + .74 * uv.y);
                half3 teal = lerp(half3(.014,.105,.11), half3(.06,.37,.31), uv.y);
                half3 crimson = lerp(half3(.155,.022,.012), half3(.6,.10,.028), uv.y);
                half glint = (1 - smoothstep(.02, .09, abs(uv.x - frac(_Time.y * .19)))) * .19 * _Motion;
                half3 paint = lerp(teal, crimson, _Critical) + glint * half3(.4,.73,.61);
                half3 color = lerp(teak, paint, fill * (.66 + .34 * seam));
                color = lerp(color, half3(.49,.16,.052), trail * .78 * seam);
                color = lerp(color, half3(.76,.26,.064), _Pulse * fill * .55);
                color = lerp(color, lerp(half3(.22,.10,.024), half3(.68,.39,.12), uv.y), frame);
                return half4(color, smoothstep(0, 1.1, boundary));
            }

            half4 Energy(Surface input)
            {
                float2 uv = input.uv;
                float cell = uv.x * _Segments;
                float index = floor(cell);
                float gemX = abs(frac(cell) - 0.5) * 2;
                float gemY = abs(uv.y - 0.5) * 2;
                float shell = max(max(gemX * .95, gemY * .85), (gemX + gemY) * .68);
                half gem = 1 - smoothstep(.83, .93, shell);
                half bevel = smoothstep(.64, .83, shell);
                half charged = step(index + .5, _Value * _Segments);
                half held = charged * step(_After * _Segments, index);
                half next = step(abs(index - round(_Value * _Segments)), .25);
                half charging = next * (1 - charged) * smoothstep(uv.y - .055, uv.y + .04, _Recharge);
                half3 socket = lerp(half3(.008,.022,.033), half3(.024,.059,.073), uv.y);
                half3 lantern = lerp(half3(.015,.24,.27), half3(.26,.81,.70), uv.y);
                half3 spent = lerp(half3(.30,.112,.016), half3(1,.59,.15), uv.y);
                half shine = smoothstep(.51,.9,uv.y) * (1-smoothstep(.10,.38,gemX));
                half3 color = lerp(socket, lantern, max(charged, charging * .66));
                color = lerp(color, spent, held);
                color += shine * (charged + .25 * charging) * .16;
                color = lerp(color, lerp(half3(.11,.052,.018), half3(.58,.32,.089), uv.y), bevel * .83);
                return half4(color, gem);
            }

            half4 Frag(Surface input) : SV_Target
            {
                half4 result;
                if (_Mode < .5) result = Frame(input);
                else if (_Mode < 1.5) result = Hull(input);
                else result = Energy(input);
                return result * input.color;
            }
            ENDCG
        }
    }
}
