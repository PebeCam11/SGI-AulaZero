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
            half4 _SkinColor, _ShirtColor, _PantsColor, _Glow;
            half _Flash;
            float4 _ClipPlane;   // lo que queda detrás no se ve: sale de la pared
        CBUFFER_END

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
            half part = input.color.a;
            half3 tint = part > 0.8 ? _SkinColor.rgb : part > 0.5 ? _ShirtColor.rgb : part > 0.16 ? _PantsColor.rgb : half3(1, 1, 1);
            output.albedo = input.color.rgb * tint;
            return output;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                clip(input.clipDistance);
                half3 normal = normalize(input.normal);
                Light light = GetMainLight();
                half wrap = dot(normal, light.direction) * 0.5 + 0.5;
                half rim = pow(1 - saturate(dot(normal, normalize(input.view))), 3);
                half3 color = input.albedo * (light.color * (0.2 + 0.8 * wrap * wrap) + 0.2) + rim * 0.1 + _Glow.rgb;
                color = lerp(color, half3(1, 0.25, 0.2), _Flash * 0.7);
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
            half Frag(Varyings input) : SV_Target { clip(input.clipDistance); return input.position.z; }
            ENDHLSL
        }
    }
}
