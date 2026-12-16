// Mancha de sangre dibujada por código: centro irregular, gotas sueltas y, en vertical, regueros que bajan.
Shader "AulaZero/Mancha"
{
    Properties
    {
        _Color ("Color", Color) = (0.42, 0.01, 0.015, 0.95)
        _Seed ("Semilla", Float) = 0
        _Born ("Momento en que aparece", Float) = -100
        _Dies ("Momento en que desaparece", Float) = 1000000
        _Drip ("Chorrea", Range(0, 1)) = 0
        _Pool ("Segundos que tarda en extenderse un charco", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Color;
            float _Seed, _Born, _Dies;
            half _Drip;
            float _Pool;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 p : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.p = v.uv * 2 - 1;
                return o;
            }

            float hash(float n) { return frac(sin(n * 91.345 + _Seed * 17.13) * 47453.5453); }

            half4 frag(v2f i) : SV_Target
            {
                float age = max(0, _Time.y - _Born);
                float grow = _Pool > 0 ? 0.25 + 0.75 * (1 - exp(-3 * age / _Pool)) : saturate(age * 8 + 0.2);
                float2 p = i.p;
                float2 c = p - float2(0, _Drip * 0.4);   // si chorrea, la mancha va arriba y deja sitio abajo
                float size = lerp(0.5, 0.33, _Drip) * grow;

                float a = atan2(c.y, c.x), s = _Seed * 6.28;
                float rim = size * (1 + 0.16 * sin(3 * a + s) + 0.10 * sin(7 * a + s * 2.3) + 0.07 * sin(13 * a + s * 1.7));
                float shape = size > 0 ? (rim - length(c)) : -1;

                [unroll] for (int k = 0; k < 14; k++)
                {
                    float angle = hash(k) * 6.28, away = size * lerp(1.15, 1.9, hash(k + 20));
                    float2 drop = c - float2(cos(angle), sin(angle)) * away;
                    shape = max(shape, lerp(0.015, 0.085, hash(k + 40) * hash(k + 41)) * grow - length(drop));
                }
                [unroll] for (int d = 0; d < 6; d++)
                {
                    // Cada reguero baja a su ritmo, se va frenando y acaba en una gota
                    float x = lerp(-0.7, 0.7, (d + hash(d + 60)) / 6) * size;
                    float run = lerp(0.35, 1.2, hash(d + 80)) * (1 - exp(-age * lerp(0.15, 0.5, hash(d + 70))));
                    float tip = max(-run, -1.3);
                    float width = lerp(0.018, 0.035, hash(d + 90));
                    float along = clamp(c.y, tip, 0);
                    float bulb = width * (1 + 0.7 * saturate(1 - (c.y - tip) * 12));
                    shape = max(shape, _Drip > 0.5 ? bulb - length(c - float2(x, along)) : -1);
                }

                float soft = max(fwidth(shape), 0.004);
                float alpha = smoothstep(-soft, soft, shape);
                // Más oscura hacia dentro y al secarse
                half3 color = _Color.rgb * lerp(1.25, 0.6, saturate(shape * 5)) * lerp(1, 0.65, saturate(age / 40));
                // Fresca, brilla por el borde, como un líquido con grosor
                float2 slope = float2(ddx(shape), ddy(shape)) / max(soft, 1e-5);
                half wet = (1 - saturate(age / 45)) * smoothstep(0.004, 0.03, shape) * (1 - smoothstep(0.03, 0.1, shape));
                color += wet * pow(saturate(dot(normalize(slope + 1e-5), float2(0.45, 0.89))), 5) * 0.45 * step(0.02, dot(_Color.rgb, 0.33));
                return half4(color, alpha * _Color.a * saturate((_Dies - _Time.y) / 1.5));
            }
            ENDCG
        }
    }
}
