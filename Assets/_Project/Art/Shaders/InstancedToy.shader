// Placeholder look for everything drawn with Graphics.RenderMeshInstanced (enemies, projectiles, orbs, blades).
// Per instance: _InstanceColor (rgb, a unused) and _InstanceParams (x = hit flash 0..1, y = wobble phase,
// z = wobble scale, w = unused). Vertex animation textures replace the wobble later.
Shader "Toypocalypse/InstancedToy"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _FlashColor ("Hit Flash Color", Color) = (1, 1, 1, 1)
        _Ambient ("Ambient", Range(0, 1)) = 0.45
        _Emission ("Emission", Range(0, 4)) = 0
        _WobbleSpeed ("Wobble Speed", Float) = 9
        _WobbleAmount ("Wobble Amount", Range(0, 0.5)) = 0.1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _FlashColor;
                float _Ambient;
                float _Emission;
                float _WobbleSpeed;
                float _WobbleAmount;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(ToyProps)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceColor)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceParams)
            UNITY_INSTANCING_BUFFER_END(ToyProps)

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

                float4 instanceParams = UNITY_ACCESS_INSTANCED_PROP(ToyProps, _InstanceParams);
                float wobble = sin(_Time.y * _WobbleSpeed + instanceParams.y) * _WobbleAmount * instanceParams.z;

                float3 positionOS = input.positionOS.xyz;
                positionOS.y *= 1.0 + wobble;
                positionOS.xz *= 1.0 - wobble * 0.5;

                output.positionCS = TransformObjectToHClip(positionOS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float4 instanceColor = UNITY_ACCESS_INSTANCED_PROP(ToyProps, _InstanceColor);
                float4 instanceParams = UNITY_ACCESS_INSTANCED_PROP(ToyProps, _InstanceParams);

                float3 albedo = _BaseColor.rgb * instanceColor.rgb;
                Light mainLight = GetMainLight();
                float diffuse = saturate(dot(normalize(input.normalWS), mainLight.direction));
                float3 lit = albedo * (_Ambient + (1.0 - _Ambient) * diffuse * mainLight.color) + albedo * _Emission;
                float3 color = lerp(lit, _FlashColor.rgb, saturate(instanceParams.x));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
