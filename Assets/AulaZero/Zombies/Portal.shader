// Portal: resplandor que late y grieta al avisar, y remolino oscuro al abrirse.
// _Square: 0 hueco ovalado, 1 rectangular (puerta), 2 solo resplandor redondo (suelo).
Shader "AulaZero/Portal"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.75, 0.12, 1, 1)
        _WarningColor ("Color del aviso", Color) = (1, 0.12, 0.05, 1)
        _Open ("Apertura", Range(0, 1)) = 1
        _Warning ("Aviso", Range(0, 1)) = 1
        _Square ("Forma", Range(0, 2)) = 0
        _Idle ("Marcado sin abrir", Range(0, 1)) = 0
        _Ground ("Altura del suelo: por debajo no se dibuja", Float) = -1000
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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

            half4 _Color, _WarningColor;
            half _Open, _Warning, _Square, _Idle;
            float _Ground;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; float height : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                // Solo la profundidad se acerca 12 cm: la malla escaneada sobresale a veces de la pared
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.height = world.y - _Ground;
                float3 toCamera = _WorldSpaceCameraPos - world;
                float4 near = mul(UNITY_MATRIX_VP, float4(world + toCamera * (0.12 / max(length(toCamera), 0.24)), 1));
                o.pos.z = near.z / near.w * o.pos.w;
                o.p = (v.uv * 2 - 1) * 1.6;   // ±1 es el borde del hueco; hasta ±1,6, resplandor
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                clip(i.height);
                float2 p = i.p;
                float pulse = 0.65 + 0.35 * sin(_Time.y * 9);
                half3 tint = lerp(_WarningColor.rgb, _Color.rgb, _Open);

                if (_Square > 1.5)
                {
                    float glow = pow(saturate(1 - length(p) / 1.6), 2);
                    return half4(tint, glow * _Warning * lerp(pulse, 1, _Open) * 0.7);
                }

                // Distancia al borde del hueco: negativa dentro
                float wobble = (noise(p * 4 + _Time.y) - 0.5) * 0.12;
                float oval = length(p) - 1 + wobble;
                float box = max(abs(p.x), abs(p.y)) - 1;
                float edge = _Square > 0.5 ? box : oval;
                float hole = edge + (1 - _Open) * 1.05;   // el hueco crece desde el centro

                // Grieta vertical quebrada que se va abriendo durante el aviso
                float crackX = p.x + (noise(float2(p.y * 5, 3)) - 0.5) * 0.35;
                float crack = saturate(1 - abs(crackX) / (0.02 + 0.05 * _Warning)) * step(abs(p.y), _Warning) * (1 - _Open);

                // Remolino
                float radius = length(p), turn = radius * 4 - _Time.y * 1.5, sn, cs;
                sincos(turn, sn, cs);
                float swirl = noise(float2(p.x * cs - p.y * sn, p.x * sn + p.y * cs) * 3 + 20);
                half3 inside = lerp(half3(0.02, 0, 0.04), _Color.rgb * 0.55, smoothstep(0.45, 0.95, swirl) * saturate(radius + 0.2));

                float rim = exp(-abs(hole) * 14) * step(0.01, _Open);
                float halo = exp(-max(edge, 0) * 5) * step(0, edge) * 0.5 * lerp(pulse, 1, _Open) * _Warning;
                // Al avisar también se ilumina el contorno, muy fino en los colocados en reposo
                float outline = exp(-abs(edge) * 30) * max(_Warning * pulse, _Idle * 0.5);

                float fill = smoothstep(0.02, -0.02, hole) * step(0.01, _Open);
                float light = saturate(rim + halo + crack * 1.2 + outline);
                half3 color = lerp(tint * (1 + crack), inside, fill * (1 - saturate(rim)));
                float fade = saturate((1.6 - max(abs(p.x), abs(p.y))) * 4);   // sin cortes en el borde del dibujo
                return half4(color, saturate(max(fill, light)) * fade);
            }
            ENDCG
        }
    }
}
