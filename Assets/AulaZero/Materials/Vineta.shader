// Borde rojo a pantalla completa, o solo del lado del que viene un golpe. Los vértices ya vienen en las esquinas de la vista de cada ojo.
Shader "AulaZero/Vineta"
{
    Properties
    {
        _Strength ("Fuerza", Range(0, 2)) = 0
        _Hit ("Golpe: lado (x, y) y fuerza", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half _Strength;
            half4 _Hit;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 view : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Sin daño se colapsa: no cuesta nada
                o.pos = max(_Strength, _Hit.z) > 0.001 ? float4(v.vertex.xy, UNITY_NEAR_CLIP_VALUE, 1) : float4(0, 0, 0, 0);
                // Según dónde se dibuje, la imagen va boca abajo: la proyección lo dice
                o.view = float2(v.vertex.x, v.vertex.y * sign(UNITY_MATRIX_P._m11));
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half edge = smoothstep(0.35, 1.15, length(i.view));
                half side = smoothstep(0.1, 0.9, dot(normalize(i.view + 0.0001), _Hit.xy));
                return half4(0.65, 0.0, 0.0, saturate(edge * max(_Strength, _Hit.z * 1.1 * side)));
            }
            ENDCG
        }
    }
}
