// 프로토타입 body 배경(CSS)을 스카이박스로 옮김:
//   linear-gradient(180deg, top 0%, mid 55%, bottom 100%)
//   + radial-gradient(80% 60% at 50% 35%, glow → 투명 70%)  (낮에만)
//   + #stars 점 패턴(300×230px 반복)                        (밤에만)
// 하늘 테마(SeasonLook)용 추가: 촘촘한 별밭(_StarField), 달(_Moon, _MoonPos), 은하수 띠(_Galaxy). 전부 화면 좌표 기준
Shader "AmberDays/GradientSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.914, 0.843, 0.722, 1)
        _Mid ("Mid (55%)", Color) = (0.851, 0.749, 0.604, 1)
        _Bottom ("Bottom", Color) = (0.722, 0.580, 0.435, 1)
        _Glow ("Glow (rgb, a = strength)", Color) = (1, 0.941, 0.843, 0.5)
        _Stars ("Stars", Range(0, 1)) = 0
        _StarField ("Star Field (dense random stars)", Range(0, 1)) = 0
        _Moon ("Moon", Range(0, 1)) = 0
        _MoonPos ("Moon (x, y = screen 0..1 from top-left, z = radius / screen height)", Vector) = (0.8, 0.18, 0.055, 0)
        _Galaxy ("Milky Way", Range(0, 1)) = 0
        _Clouds ("Moonlit clouds", Range(0, 1)) = 0
        _Meteors ("Shooting stars", Range(0, 1)) = 0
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
                half _Stars, _StarField, _Moon, _Galaxy, _Clouds, _Meteors;
                float4 _MoonPos;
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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float a = Hash21(i), b = Hash21(i + float2(1, 0)), c = Hash21(i + float2(0, 1)), d = Hash21(i + 1);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * Noise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            // 칸마다 하나씩 무작위 별(밝기·크기 제각각, 살짝 반짝임)
            half StarField(float2 px, float density, float cellSize)
            {
                float2 cell = floor(px / cellSize);
                if (Hash21(cell) > density) return 0;
                float2 c = (cell + float2(Hash21(cell + 3.1), Hash21(cell + 7.7))) * cellSize;
                float r = lerp(0.7, 1.9, Hash21(cell + 11.3) * Hash21(cell + 2.9));
                half tw = 0.75 + 0.25 * sin(_Time.y * (1.0 + 3.0 * Hash21(cell + 5.1)) + Hash21(cell) * 6.28);
                return saturate(1.0 - length(px - c) / r) * lerp(0.35, 1.0, Hash21(cell + 5.5)) * tw;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float t = 1.0 - uv.y; // 0 = 화면 위
                half3 col = t < 0.55 ? lerp(_Top.rgb, _Mid.rgb, t / 0.55) : lerp(_Mid.rgb, _Bottom.rgb, (t - 0.55) / 0.45);

                float2 e = float2((uv.x - 0.5) / 0.8, (t - 0.35) / 0.6);
                half g = _Glow.a * saturate(1.0 - length(e) / 0.7);
                col = lerp(col, _Glow.rgb, g);

                float2 px = float2(uv.x, t) * _ScreenParams.xy;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = float2(uv.x * aspect, t); // 가로세로 같은 단위(화면 높이 = 1)

                // 은하수: 왼쪽 아래 → 오른쪽 위로 비스듬한 띠, 구름 같은 빛 + 어두운 먼지 줄 + 띠 근처에 별이 더 많음
                half band = 0;
                if (_Galaxy > 0.001)
                {
                    float2 dir = normalize(float2(1.0, -0.62));
                    float2 n = float2(-dir.y, dir.x);
                    float2 q = p - float2(0.5 * aspect, 0.48);
                    float along = dot(q, dir);
                    float d = dot(q, n) + 0.06 * sin(along * 3.1) + 0.05 * (Fbm(float2(along * 2.0, 1.7)) - 0.5);
                    float w = 0.16 + 0.05 * Fbm(float2(along * 1.5, 4.2));
                    band = exp(-d * d / (w * w));
                    float cloud = Fbm(p * 4.0 + float2(2.3, 0.7));
                    float dust = smoothstep(0.45, 0.75, Fbm(p * 7.0 + float2(9.1, 3.3))) * exp(-d * d / (w * w * 0.25));
                    half3 tint = lerp(half3(0.42, 0.36, 0.78), half3(0.96, 0.74, 0.86), Fbm(p * 2.2 + 5.0));
                    tint = lerp(tint, half3(0.45, 0.80, 0.85), smoothstep(0.55, 0.8, Fbm(p * 1.7 + 11.0)) * 0.6); // 군데군데 청록 성운
                    tint = lerp(tint, half3(1.0, 0.93, 0.80), exp(-d * d / (w * w * 0.12)) * 0.7); // 가운데는 밝은 크림빛
                    col += tint * band * (0.35 + 0.85 * cloud) * (1.0 - 0.75 * dust) * _Galaxy;
                    // 띠 밖에도 옅은 성운 얼룩
                    col += half3(0.55, 0.30, 0.65) * smoothstep(0.6, 0.85, Fbm(p * 1.3 + 21.0)) * 0.12 * _Galaxy;
                }

                // 달빛 구름: 천천히 흐르는 옅은 구름, 달 쪽 가장자리는 은빛
                if (_Clouds > 0.001)
                {
                    float2 cp = p * float2(1.4, 3.2) + float2(_Time.y * 0.012, 0);
                    float c = smoothstep(0.52, 0.78, Fbm(cp));
                    float2 mc = float2(_MoonPos.x * aspect, _MoonPos.y);
                    half rim = saturate(1.0 - length(p - mc) * 1.6) * (c * (1.0 - c) * 4.0);
                    col = lerp(col, half3(0.20, 0.23, 0.38), c * 0.55 * _Clouds);
                    col += half3(0.75, 0.80, 0.95) * rim * 0.35 * _Clouds;
                }

                // 별똥별: 3.5초마다 한 줄, 0.6초 동안 비스듬히 지나가며 꼬리가 흐려짐
                if (_Meteors > 0.001)
                {
                    float period = 3.5;
                    float k = floor(_Time.y / period);
                    float f = (_Time.y - k * period) / 0.6;
                    if (f < 1.0)
                    {
                        float2 s0 = float2(lerp(0.1, 0.9, Hash21(float2(k, 1.3))) * aspect, lerp(0.05, 0.35, Hash21(float2(k, 7.1))));
                        float2 md = normalize(float2(-0.8, 0.45));
                        float2 head = s0 + md * f * 0.35;
                        float2 rel = p - head;
                        float along = dot(rel, -md);
                        float across = abs(dot(rel, float2(-md.y, md.x)));
                        half m = step(0.0, along) * saturate(1.0 - along / 0.12) * saturate(1.0 - across / 0.0025) * sin(f * 3.14159);
                        col += half3(1.0, 0.95, 0.85) * m * 1.5 * _Meteors;
                    }
                }

                if (_StarField > 0.001)
                {
                    float dens = _StarField * (0.18 + 0.55 * band * _Galaxy);
                    half s = StarField(px, dens, 7.0) + 0.6 * StarField(px + 137.0, dens * 0.6, 3.5);
                    col += saturate(s) * half3(1.0, 0.97, 0.92);
                }

                if (_Stars > 0.001)
                {
                    float2 cell = fmod(px, float2(300.0, 230.0));
                    half s = Dot(cell, float2(20, 30), 1.6) + Dot(cell, float2(120, 80), 1.0) + Dot(cell, float2(210, 150), 1.6)
                           + Dot(cell, float2(60, 190), 1.0) + Dot(cell, float2(265, 40), 1.2) + Dot(cell, float2(170, 205), 1.0);
                    col += saturate(s) * _Stars;
                }

                // 달: 둥근 원판(옅은 무늬) + 부드러운 달무리
                if (_Moon > 0.001)
                {
                    float2 mc = float2(_MoonPos.x * aspect, _MoonPos.y);
                    float r = _MoonPos.z;
                    float dist = length(p - mc);
                    half halo = exp(-max(dist - r, 0.0) / (r * 1.6)) * 0.45 + exp(-max(dist - r, 0.0) / (r * 6.0)) * 0.18;
                    col += half3(0.75, 0.80, 0.95) * halo * _Moon;
                    half disc = smoothstep(r, r * 0.97, dist);
                    float2 mp = (p - mc) / r;
                    half maria = smoothstep(0.55, 0.75, Fbm(mp * 2.6 + 3.0)) * 0.18;
                    half shade = 1.0 - 0.18 * saturate(dot(mp, float2(0.6, 0.5)));      // 한쪽이 살짝 어둡게
                    half3 moonCol = half3(1.0, 0.96, 0.84) * (1.0 - maria) * shade;
                    col = lerp(col, moonCol, disc * _Moon);
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
