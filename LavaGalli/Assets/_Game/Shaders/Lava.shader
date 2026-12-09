// Molten lava: two layers of cooling crust drift in different directions over glowing cracks,
// warped by each other so the surface looks like it is slowly flowing. HDR output feeds the bloom.
// LavaRiser drives _BaseMap's offset and _EmissionColor (pulse / surge), same names as URP Lit.
Shader "LavaGalli/Lava"
{
    Properties
    {
        [MainTexture] _BaseMap ("Crust", 2D) = "white" {}
        [MainColor] _BaseColor ("Crust Tint", Color) = (1, 1, 1, 1)
        _EmissionMap ("Glow Mask", 2D) = "black" {}
        [HDR] _EmissionColor ("Glow Colour", Color) = (2.6, 0.8, 0.12, 1)
        _FlowSpeed ("Flow Speed", Float) = 0.035
        _Distort ("Flow Warp", Float) = 0.12
        _CrustBrightness ("Crust Brightness", Float) = 0.45
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            float _FlowSpeed;
            float _Distort;
            half _CrustBrightness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 uv = i.uv;

                // slow large-scale warp so the two layers seem to churn
                half2 warp = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv * 0.31 + float2(t * 0.6, -t * 0.8)).rg - 0.5;
                float2 w = warp * _Distort;
                float2 uvA = uv + w + float2(t, t * 0.45);
                float2 uvB = uv * 1.63 - w + float2(-t * 0.7, t * 0.3);

                half3 crustA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvA).rgb;
                half3 crustB = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvB).rgb;
                // the bright parts of the crust texture are its cracks: only those glow
                half glowA = smoothstep(0.3, 0.85, crustA.r);
                half glowB = smoothstep(0.3, 0.85, crustB.r);
                half pools = smoothstep(0.97, 1.0, SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv * 0.5 + w).r) * 0.35;

                half glow = saturate(max(glowA, glowB * 0.85) + glowA * glowB + pools);
                half shimmer = 0.85 + 0.15 * sin(_Time.y * 1.9 + (uv.x * 1.3 + uv.y) * 7.0);

                // cracks run from deep orange at the edges to a yellow core
                half3 edge = _EmissionColor.rgb * 0.8;
                half3 core = _EmissionColor.rgb * half3(1.1, 1.7, 2.6) + 0.15;
                half3 hot = lerp(edge, core, smoothstep(0.65, 1.0, glow));

                // dark cooling crust, lit faintly red from the heat underneath
                half3 crust = (crustA + crustB) * 0.5 * _BaseColor.rgb * _CrustBrightness + _EmissionColor.rgb * 0.035;
                half3 col = lerp(crust, hot * shimmer, glow);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
