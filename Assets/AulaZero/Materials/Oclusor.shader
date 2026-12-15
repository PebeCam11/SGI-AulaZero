// Solo profundidad: no pinta nada, así que se sigue viendo el passthrough, pero tapa lo virtual que queda detrás.
Shader "AulaZero/Oclusor"
{
    Properties
    {
        _Push ("Alejar de la cámara (m)", Range(0, 0.2)) = 0.05
        _Stencil ("Marca: 1 impide ver la silueta del zombi que tapa", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-10" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Push, _Stencil;
        CBUFFER_END

        struct Attributes { float4 position : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 position : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 world = TransformObjectToWorld(input.position.xyz);
            world += normalize(world - GetCameraPositionWS()) * _Push;
            output.position = TransformWorldToHClip(world);
            return output;
        }

        half4 Frag(Varyings input) : SV_Target { return 0; }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ColorMask 0
            Cull Off
            Stencil { Ref [_Stencil] Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
