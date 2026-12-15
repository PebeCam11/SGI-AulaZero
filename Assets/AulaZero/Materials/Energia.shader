// Energía de los poderes. _Style: 0 esfera, 1 escudo con rejilla hexagonal, 2 onda (solo el borde), 3 anillo en un quad.
Shader "AulaZero/Energia"
{
    Properties
    {
        _Color ("Color", Color) = (0.35, 0.8, 1, 1)
        _Power ("Intensidad", Range(0, 1)) = 1
        _Style ("Estilo", Float) = 0
        _Hit ("Destello", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Color;
            half _Power, _Style, _Hit;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 view : TEXCOORD1; float2 uv : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                return o;
            }

            // Distancia al borde del hexágono que contiene el punto
            float hexagon(float2 p)
            {
                const float2 s = float2(1, 1.7320508);
                float2 a = p - s * floor(p / s + 0.5), b = p - s * (floor(p / s) + 0.5);
                float2 g = abs(dot(a, a) < dot(b, b) ? a : b);
                return 0.5 - max(dot(g, s * 0.5), g.x);
            }

            half4 frag(v2f i) : SV_Target
            {
                half facing = abs(dot(normalize(i.normal), normalize(i.view)));
                half3 color = _Color.rgb;
                half alpha;
                if (_Style < 0.5)        // esfera: núcleo blanco y halo
                {
                    half core = smoothstep(0.35, 1, facing);
                    color = lerp(color, half3(1, 1, 1), core * 0.85);
                    alpha = 0.25 + 0.75 * core + 0.2 * sin(_Time.y * 30 + i.uv.y * 20) * (1 - core);
                }
                else if (_Style < 1.5)   // escudo
                {
                    half grid = 1 - smoothstep(0.02, 0.07, hexagon(i.uv * float2(9, 7)));
                    float2 side = min(i.uv, 1 - i.uv);
                    half border = 1 - smoothstep(0.0, 0.06, min(side.x, side.y));
                    half sweep = smoothstep(0.85, 1, sin(i.uv.y * 6 - _Time.y * 4));
                    alpha = 0.07 + grid * 0.4 + border * 0.7 + sweep * 0.12 + _Hit * 0.6;
                    color = lerp(color, half3(1, 1, 1), saturate(_Hit * 0.7 + border * 0.3));
                }
                else if (_Style < 2.5) alpha = pow(1 - facing, 2.5);
                else
                {
                    float r = length(i.uv * 2 - 1);
                    alpha = smoothstep(0.7, 0.95, r) * (1 - smoothstep(0.95, 1, r));
                }
                return half4(color * 1.2, saturate(alpha) * _Power);
            }
            ENDCG
        }
    }
}
