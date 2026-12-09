// Heat shimmer: an upright sheet that always turns to face the camera (around the vertical axis)
// and wobbles whatever is behind it by re-reading the camera's opaque texture with a scrolling offset.
// Strongest at the bottom (the lava surface), fading out towards the top and sides.
Shader "LavaGalli/HeatHaze"
{
    Properties
    {
        _NoiseTex ("Noise", 2D) = "gray" {}
        _Strength ("Distortion", Float) = 0.012
        _Speed ("Rise Speed", Float) = 0.35
        _Tint ("Warm Tint", Color) = (1, 0.92, 0.85, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Haze"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float _Strength;
                float _Speed;
                half4 _Tint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 screenPos : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float sx = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float sy = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                float3 toCam = GetCameraPositionWS() - center;
                toCam.y = 0;
                float3 right = normalize(cross(float3(0, 1, 0), normalize(toCam + float3(1e-4, 0, 0))));
                float3 p = center + right * i.positionOS.x * sx + float3(0, 1, 0) * (i.positionOS.y + 0.5) * sy;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float2 nuv = i.positionWS.xz * 0.08 + float2(i.positionWS.y * 0.25 - _Time.y * _Speed * 0.3, i.positionWS.y * 0.35 - _Time.y * _Speed);
                half2 n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv).rg - 0.5;
                half2 n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nuv * 2.3 + 0.37).gr - 0.5;
                half side = smoothstep(0.0, 0.25, i.uv.x) * smoothstep(1.0, 0.75, i.uv.x);
                half fade = side * pow(saturate(1.0 - i.uv.y), 1.5);
                suv += (n + n2 * 0.5) * _Strength * fade;
                half3 c = SampleSceneColor(suv) * lerp(half3(1, 1, 1), _Tint.rgb, fade * 0.5);
                return half4(c, saturate(fade * 1.5));
            }
            ENDHLSL
        }
    }
}
