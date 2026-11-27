// 프로토타입 body 배경(CSS)을 스카이박스로 옮김:
//   linear-gradient(180deg, top 0%, mid 55%, bottom 100%)
//   + radial-gradient(80% 60% at 50% 35%, glow → 투명 70%)  (낮에만)
//   + #stars 점 패턴(300×230px 반복)                        (밤에만)
Shader "AmberDays/GradientSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.914, 0.843, 0.722, 1)
        _Mid ("Mid (55%)", Color) = (0.851, 0.749, 0.604, 1)
        _Bottom ("Bottom", Color) = (0.722, 0.580, 0.435, 1)
        _Glow ("Glow (rgb, a = strength)", Color) = (1, 0.941, 0.843, 0.5)
        _Stars ("Stars", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Mid, _Bottom, _Glow;
                half _Stars;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            // 한 점: 중심 c(px), 반지름 r(px)
            half Dot(float2 p, float2 c, float r) { return saturate(1.0 - length(p - c) / r); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float t = 1.0 - uv.y; // 0 = 화면 위
                half3 col = t < 0.55 ? lerp(_Top.rgb, _Mid.rgb, t / 0.55) : lerp(_Mid.rgb, _Bottom.rgb, (t - 0.55) / 0.45);

                float2 e = float2((uv.x - 0.5) / 0.8, (t - 0.35) / 0.6);
                half g = _Glow.a * saturate(1.0 - length(e) / 0.7);
                col = lerp(col, _Glow.rgb, g);

                if (_Stars > 0.001)
                {
                    float2 px = float2(uv.x, t) * _ScreenParams.xy;
                    float2 cell = fmod(px, float2(300.0, 230.0));
                    half s = Dot(cell, float2(20, 30), 1.6) + Dot(cell, float2(120, 80), 1.0) + Dot(cell, float2(210, 150), 1.6)
                           + Dot(cell, float2(60, 190), 1.0) + Dot(cell, float2(265, 40), 1.2) + Dot(cell, float2(170, 205), 1.0);
                    col += saturate(s) * _Stars;
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
