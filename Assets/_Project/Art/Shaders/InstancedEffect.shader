// Particles and trails drawn with Graphics.RenderMeshInstanced (death puffs, sparks, muzzle flashes, blade trails).
// Unlit, no depth write. Per instance: _InstanceColor (rgb may be HDR, a = opacity). _InstanceParams is unused.
// Blend mode per material: alpha blend (SrcAlpha / OneMinusSrcAlpha) or additive (SrcAlpha / One).
Shader "Toypocalypse/InstancedEffect"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Emission ("Brightness", Range(0, 8)) = 1
        _Shading ("Fake Shading", Range(0, 1)) = 0.35
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Effect"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Emission;
                float _Shading;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(EffectProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceParams)
            UNITY_INSTANCING_BUFFER_END(EffectProps)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 instanceColor = UNITY_ACCESS_INSTANCED_PROP(EffectProps, _InstanceColor);

                // Cheap top light so tumbling pieces read as solid bits instead of flat blobs.
                float shade = lerp(1.0, 0.55 + 0.45 * saturate(normalize(input.normalWS).y * 0.5 + 0.5), _Shading);
                float3 color = _BaseColor.rgb * instanceColor.rgb * _Emission * shade;
                return half4(color, saturate(_BaseColor.a * instanceColor.a));
            }
            ENDHLSL
        }
    }
}
