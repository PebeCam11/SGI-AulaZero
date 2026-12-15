// Relleno transparente con borde para ver los planos y muebles detectados.
// Se acerca unos centímetros a la cámara para no parpadear contra la malla o la pared que tiene debajo.
Shader "AulaZero/Depuracion"
{
    Properties
    {
        _Color("Color", Color) = (1, 1, 1, 1)
        _LineWidth("Grosor del borde (px)", Range(1, 6)) = 2
        _Pull("Acercar a la camara (m)", Range(0, 0.2)) = 0.04
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
            half _LineWidth;
            float _Pull;
            half _FillAlpha, _EdgeAlpha;   // globales, desde GameSettings

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 toCamera = _WorldSpaceCameraPos - world;
                world += toCamera * (_Pull / max(length(toCamera), _Pull * 2));
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.uv = v.uv;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 toEdge = min(i.uv, 1 - i.uv) / max(fwidth(i.uv), 1e-5);
                float edge = 1 - smoothstep(_LineWidth - 1, _LineWidth, min(toEdge.x, toEdge.y));
                return half4(_Color.rgb, lerp(_FillAlpha, _EdgeAlpha, edge));
            }
            ENDCG
        }
    }
}
