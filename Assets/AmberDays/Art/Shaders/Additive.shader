// 창문 빛줄기(가산 혼합 볼륨)와 먼지·반딧불 입자용. 정점 색 × _Color × _Opacity를 더함.
// _SoftDot을 켜면 UV 중심에서 부드럽게 사라지는 점(입자 스프라이트 대신).
Shader "AmberDays/Additive"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1
        [Toggle(_SOFTDOT)] _SoftDot ("Soft dot (particles)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SOFTDOT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = i.color * _Color;
                half k = _Opacity * c.a;
                #if defined(_SOFTDOT)
                    half d = length(i.uv * 2.0 - 1.0);
                    k *= saturate(1.0 - d) * saturate(1.0 - d);
                #endif
                return half4(c.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
