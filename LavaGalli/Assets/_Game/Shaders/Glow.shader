// Soft additive glow. _Shape 0 = round halo that always faces the camera (street lamps, bulbs);
// _Shape 1 = a fixed light shaft that fades out along its length and at its edges (sunbeams in the lane).
Shader "LavaGalli/Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.8, 0.5, 1)
        _Shape ("Shape (0 halo, 1 shaft)", Float) = 0
        _Softness ("Softness", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Off
        Blend One One

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape;
                float _Softness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 p;
                if (_Shape < 0.5)
                {
                    // camera-facing billboard
                    float3 center = TransformObjectToWorld(float3(0, 0, 0));
                    float s = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    p = center + (right * i.positionOS.x + up * i.positionOS.y) * s;
                }
                else p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a;
                if (_Shape < 0.5)
                {
                    half d = saturate(1.0 - length(i.uv - 0.5) * 2.0);
                    a = pow(d, _Softness);
                }
                else
                {
                    half across = 1.0 - abs(i.uv.x - 0.5) * 2.0;
                    half along = smoothstep(0.0, 0.25, i.uv.y) * smoothstep(1.0, 0.45, i.uv.y);
                    a = pow(saturate(across), _Softness) * along;
                }
                half3 c = _Color.rgb * a;
                c = MixFogColor(c, half3(0, 0, 0), i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
