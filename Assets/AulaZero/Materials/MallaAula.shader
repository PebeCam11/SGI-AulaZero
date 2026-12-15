// Malla del aula capturada por las gafas: líneas con color según lo que son (suelo, techo, superficies altas y
// paredes), que aparecen con una onda desde el jugador. No escribe profundidad: de tapar se ocupa el oclusor.
Shader "AulaZero/MallaAula"
{
    Properties
    {
        _FloorColor ("Suelo", Color) = (0.25, 1, 0.45, 1)
        _CeilingColor ("Techo", Color) = (0.7, 0.45, 1, 1)
        _TopColor ("Encima de los muebles", Color) = (1, 0.65, 0.2, 1)
        _WallColor ("Paredes y lados", Color) = (0.1, 0.85, 1, 1)
        _LineWidth ("Grosor de línea", Range(0.2, 4)) = 1.3
        _Fill ("Relleno", Range(0, 0.5)) = 0.06
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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

            half4 _FloorColor, _CeilingColor, _TopColor, _WallColor;
            half _LineWidth, _Fill;
            // Globales, desde RoomDebugView
            half _AulaMesh;         // visibilidad
            float4 _AulaWave;       // centro y radio descubierto
            float4 _AulaLevels;     // alturas del suelo y del techo

            struct appdata
            {
                float4 vertex : POSITION;
                float4 bary : COLOR;   // coordenadas baricéntricas que genera EffectMesh
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 bary : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Un poco hacia la cámara, para no parpadear con lo que tiene debajo
                float3 near = o.world + normalize(_WorldSpaceCameraPos - o.world) * 0.01;
                o.pos = mul(UNITY_MATRIX_VP, float4(near, 1));
                o.bary = v.bary.rgb;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 w = max(fwidth(i.bary), 1e-5) * _LineWidth;
                float3 e = smoothstep(0, w, i.bary);
                half edge = 1 - min(e.x, min(e.y, e.z));

                half level = abs(normalize(cross(ddx(i.world), ddy(i.world))).y);
                half3 horizontal = i.world.y < _AulaLevels.x + 0.15 ? _FloorColor.rgb
                                 : i.world.y > _AulaLevels.y - 0.2 ? _CeilingColor.rgb : _TopColor.rgb;
                half3 color = lerp(_WallColor.rgb, horizontal, smoothstep(0.6, 0.8, level));

                float behind = _AulaWave.w - distance(i.world, _AulaWave.xyz);   // por detrás del frente de la onda
                half front = saturate(1 - behind / 0.5) * step(0, behind);
                half alpha = (edge + _Fill) * _AulaMesh * step(0, behind) + front * 0.5 * saturate(_AulaMesh * 4);
                return half4(color + front * 0.6, saturate(alpha));
            }
            ENDCG
        }
    }
}
