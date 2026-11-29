// 호수 물: 반투명 + 프레넬로 하늘색 반사 + 잔물결(사인 노멀) + 해 반짝임. 조명은 메인 라이트만 대충.
Shader "AmberDays/LakeWater"
{
    Properties
    {
        _DeepColor ("Deep", Color) = (0.12, 0.32, 0.38, 0.92)
        _ShallowColor ("Shallow", Color) = (0.32, 0.58, 0.56, 0.7)
        _SkyColor ("Sky Reflection", Color) = (0.86, 0.9, 0.92, 1)
        _Center ("Lake Center (xz) / radius (z,w)", Vector) = (0, 0, 8, 6)
        _WaveScale ("Wave Scale", Float) = 1.6
        _WaveSpeed ("Wave Speed", Float) = 0.6
        _Sparkle ("Sparkle", Range(0, 4)) = 1.4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor, _ShallowColor, _SkyColor;
                float4 _Center;
                float _WaveScale, _WaveSpeed;
                half _Sparkle;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 정사영 쿼터뷰라 시선 방향이 화면 전체에서 같음 → 노멀로 프레넬·스펙큘러를 흔들면 큰 얼룩이 생김.
                // 그래서 반사는 평평한 수면 기준의 고른 하늘빛 + 가는 물결 줄무늬 + 드문드문 반짝임으로만 표현.
                float2 wp = i.positionWS.xz;
                float t = _Time.y * _WaveSpeed;

                // 깊이: 가장자리(타원 거리)일수록 얕은 색, 가운데로 갈수록 천천히 깊어짐
                float2 d = (wp - _Center.xy) / max(_Center.zw, 0.01);
                half dist = length(d);
                half shallow = smoothstep(0.45, 1.0, dist);
                half4 col = lerp(_DeepColor, _ShallowColor, shallow);

                // 고른 하늘 반사(평평한 수면 프레넬)
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half fres = pow(1.0 - saturate(v.y), 4.0);
                col.rgb = lerp(col.rgb, _SkyColor.rgb, 0.12 + fres * 0.25);

                // 가는 물결 줄무늬: 휘어진 띠 두 겹의 꼭대기만
                float2 p = wp * _WaveScale;
                float w1 = sin(p.x * 2.3 + p.y * 0.9 + sin(p.y * 0.7 + t * 0.8) * 1.6 + t * 1.6);
                float w2 = sin(p.x * -1.1 + p.y * 2.6 + sin(p.x * 0.6 - t * 0.6) * 1.4 - t * 1.2);
                half lines = smoothstep(0.93, 0.995, w1) * 0.55 + smoothstep(0.95, 0.997, w2) * 0.4;
                // 군데군데만 보이게 큰 무늬로 가림
                half mask = smoothstep(-0.2, 0.7, sin(wp.x * 0.45 + t * 0.3) * sin(wp.y * 0.5 - t * 0.25) + 0.25);
                lines *= mask * (1.0 - shallow * 0.5);

                // 해 반짝임: 줄무늬가 겹치는 곳에서만 아주 작게
                Light L = GetMainLight();
                half glint = smoothstep(0.985, 1.0, w1 * w2) * _Sparkle * mask;

                // 물가 거품 테두리
                half foam = smoothstep(0.93, 0.99, dist) * (0.55 + 0.45 * sin(atan2(d.y, d.x) * 14.0 + t * 1.5));

                col.rgb += _SkyColor.rgb * lines * 0.35 + L.color * glint * 0.6;
                col.rgb = lerp(col.rgb, _SkyColor.rgb, saturate(foam) * 0.55);
                col.rgb *= lerp(0.8, 1.0, saturate(L.direction.y + 0.3));
                col.a = saturate(col.a + lines * 0.1 + foam * 0.2);
                return col;
            }
            ENDHLSL
        }
    }
}
