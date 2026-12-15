// Malla casi invisible que se ilumina alrededor del punto señalado.
// Escribe profundidad, así que los muebles reales tapan los objetos virtuales que quedan detrás.
Shader "Sala/MallaSutil"
{
    Properties
    {
        _LineColor("Color de las lineas", Color) = (0, 0.9, 1, 1)
        _BaseAlpha("Visibilidad general", Range(0, 1)) = 0.03
        _RevealAlpha("Visibilidad donde se apunta", Range(0, 1)) = 0.7
        _LineWidth("Grosor de linea", Range(0.2, 4)) = 1.2
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-10" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _LineColor;
            half _BaseAlpha, _RevealAlpha, _LineWidth;
            float4 _SalaPointer;   // xyz: punto señalado, w: radio (0 = nada señalado)
            float _SalaShowAll;    // 1 = ver toda la malla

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
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.bary = v.bary.rgb;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 w = max(fwidth(i.bary), 1e-5) * _LineWidth;
                float3 e = smoothstep(0, w, i.bary);
                float edge = 1 - min(e.x, min(e.y, e.z));

                float near = _SalaPointer.w > 0
                    ? 1 - smoothstep(0, _SalaPointer.w, distance(i.world, _SalaPointer.xyz)) : 0;
                float alpha = lerp(_BaseAlpha, _RevealAlpha, max(near, _SalaShowAll));
                return half4(_LineColor.rgb, _LineColor.a * edge * alpha);
            }
            ENDCG
        }
    }
}
