Shader "Doji/Midas/InstancedPoints" {
    Properties {
        _MainTex ("Source (RGB)", 2D) = "white" {}
        _Depth ("Depth (RFloat)", 2D) = "white" {}
        _Scale("(Inverse) Depth Scale", float) = 1
        _Shift("(Inverse) Depth Shift", float) = 0
        _PointScale("Point Scale", float) = 1
    }

    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100

        Pass {
            Name "Unlit"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Depth);
            SAMPLER(sampler_Depth);
            float4 _Depth_TexelSize;

            float _Scale;
            float _Shift;
            float _PointScale;

            // the model matrix of the point cloud renderer
            float4x4 _Transform;

            struct Attributes {
                float4 positionOS : POSITION;
            };

            struct Varyings {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            // DepthPointRenderer draws one instance per depth texel with Graphics.DrawMeshInstancedIndirect.
            Varyings vert(Attributes input, uint instanceID : SV_InstanceID) {
                Varyings output;

                uint width = (uint)_Depth_TexelSize.z;

                // the texel this instance draws
                float2 uv = float2((instanceID % width) + 0.5, (instanceID / width) + 0.5) * _Depth_TexelSize.xy;

                // sample depth
                float depth = SAMPLE_TEXTURE2D_LOD(_Depth, sampler_Depth, uv, 0).r;
                depth = 1 / ((_Scale * depth) + (_Shift));

                // position the quad
                float pointSpacing = _Depth_TexelSize.x * 40;
                float4 pos = float4(input.positionOS.xy * _Depth_TexelSize.xy * _PointScale * 6.5, input.positionOS.zw);
                pos += float4(((uv - float2(0.5, 0.5)) / pointSpacing), depth, 1);
                pos = mul(_Transform, pos);

                output.positionCS = mul(UNITY_MATRIX_VP, pos);
                output.uv = uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
            }

            ENDHLSL
        }
    }
}