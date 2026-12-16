// Zombi: luz principal suave y color por vértice. El alfa del vértice dice qué parte es:
// 1 piel, 0,66 camisa, 0,33 pantalón y 0 color fijo (sangre, dientes, pelo…).
Shader "AulaZero/Zombi"
{
    Properties
    {
        _SkinColor ("Piel", Color) = (0.45, 0.62, 0.38, 1)
        _ShirtColor ("Camisa", Color) = (0.45, 0.35, 0.32, 1)
        _PantsColor ("Pantalón", Color) = (0.21, 0.27, 0.43, 1)
        [HDR] _Glow ("Brillo propio", Color) = (0, 0, 0, 1)
        _Flash ("Destello al recibir daño", Range(0, 1)) = 0
        _OutlineColor ("Contorno", Color) = (0.35, 1, 0.35, 1)
        _FadeNear ("Transparente de cerca", Range(0, 1)) = 1
        _Dissolve ("Desintegración en ceniza", Range(0, 1)) = 0
        _Blood ("Sangre en el cuerpo", Range(0, 1)) = 0
        _BloodColor ("Color de la sangre (alfa: semilla)", Color) = (0.5, 0, 0.01, 0)
        _ClipPlane ("Plano de corte (normal, distancia)", Vector) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _SkinColor, _ShirtColor, _PantsColor, _Glow, _OutlineColor, _BloodColor;
            half _Flash, _Dissolve, _FadeNear, _Blood;
            float4 _ClipPlane;   // lo que queda detrás no se ve: sale de la pared
        CBUFFER_END

        // Globales, desde GameSettings
        float2 _ZombieNearFade;   // distancias a los ojos: casi invisible y opaco
        half _ZombieSilhouette;

        struct Attributes
        {
            float4 position : POSITION;
            float3 normal : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            float3 normal : TEXCOORD0;
            float3 view : TEXCOORD1;
            half3 albedo : TEXCOORD2;
            float clipDistance : TEXCOORD3;
            float3 local : TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(world);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.view = GetWorldSpaceViewDir(world);
            output.clipDistance = dot(_ClipPlane.xyz, world) + _ClipPlane.w;
            output.local = input.position.xyz;
            half part = input.color.a;
            half3 tint = part > 0.8 ? _SkinColor.rgb : part > 0.5 ? _ShirtColor.rgb : part > 0.16 ? _PantsColor.rgb : half3(1, 1, 1);
            output.albedo = input.color.rgb * tint;
            return output;
        }

        float Hash(float3 p) { return frac(sin(dot(p, float3(12.99, 78.23, 37.72))) * 43758.55); }

        float Noise(float3 p)
        {
            float3 c = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            float4 low = float4(Hash(c), Hash(c + float3(1, 0, 0)), Hash(c + float3(0, 1, 0)), Hash(c + float3(1, 1, 0)));
            float4 high = float4(Hash(c + float3(0, 0, 1)), Hash(c + float3(1, 0, 1)), Hash(c + float3(0, 1, 1)), Hash(c + float3(1, 1, 1)));
            float4 z = lerp(low, high, f.z);
            return lerp(lerp(z.x, z.y, f.x), lerp(z.z, z.w, f.x), f.y);
        }

        // Corte al salir de la pared, ceniza y transparencia de cerca (por tramado: escribe profundidad y no hay que ordenar)
        half Discard(Varyings input)
        {
            clip(input.clipDistance);
            half ash = Hash(floor(input.local * 45)) - _Dissolve * 1.05;
            clip(ash + 0.001);
            float seen = smoothstep(_ZombieNearFade.x, max(_ZombieNearFade.y, _ZombieNearFade.x + 0.01), length(input.view)) * 0.9 + 0.1;
            seen = lerp(1, seen, _FadeNear);
            clip(seen - frac(52.98 * frac(dot(input.position.xy, float2(0.0671, 0.00584)))));
            return _Dissolve > 0 ? 1 - smoothstep(0, 0.12, ash) : 0;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 1 Comp Always Pass Replace }   // donde se ve el cuerpo no se dibuja la silueta
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half ember = Discard(input);
                half3 normal = normalize(input.normal);
                Light light = GetMainLight();
                half wrap = dot(normal, light.direction) * 0.5 + 0.5;
                half rim = pow(1 - saturate(dot(normal, normalize(input.view))), 3);
                half outline = smoothstep(0.25, 0.75, rim);
                half3 albedo = input.albedo;
                half shine = 0;
                if (_Blood > 0)
                {
                    // Salpicones que crecen con el daño, estirados hacia abajo como si chorrearan
                    float3 p = input.local * float3(13, 6, 13) + _BloodColor.a * 50;
                    half wet = smoothstep(0, 0.07, Noise(p) * 0.7 + Noise(p * 2.7) * 0.3 - (1 - _Blood * 0.75));
                    albedo = lerp(albedo, _BloodColor.rgb, wet * 0.95);
                    shine = wet * pow(saturate(dot(normal, normalize(light.direction + normalize(input.view)))), 40) * 0.6;
                }
                half3 color = albedo * (light.color * (0.2 + 0.8 * wrap * wrap) + 0.2) + _OutlineColor.rgb * outline * 0.75 + _Glow.rgb + shine;
                color = lerp(color, half3(1, 0.9, 0.85), _Flash * 0.75);
                color = lerp(color, half3(1, 0.45, 0.1), ember);
                return half4(color, 1);   // opaco: tapa el passthrough
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings input) : SV_Target { Discard(input); return input.position.z; }
            ENDHLSL
        }

        // Silueta de lo que queda detrás de un mueble real
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Stencil { Ref 0 Comp Equal Pass IncrSat }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                Discard(input);
                half rim = pow(1 - saturate(abs(dot(normalize(input.normal), normalize(input.view)))), 2);
                return half4(_OutlineColor.rgb, saturate(0.3 + rim) * _ZombieSilhouette);
            }
            ENDHLSL
        }
    }
}
