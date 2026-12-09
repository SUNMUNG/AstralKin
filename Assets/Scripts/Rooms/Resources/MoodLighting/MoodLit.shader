// 분위기 조명 (SH 12/8): 맵 바닥·벽·소품에만 쓰는 스프라이트 셰이더.
// 방 전체를 맵 색으로 살짝 어둡게(_Ambient) 깔고, 빛나는 소품 둘레만 그 빛 색으로 다시 밝힌다.
// URP Light2D를 쓰지 않고 이 셰이더가 직접 계산한다. 그래서 이 재질을 쓰지 않는 것(캐릭터, 적, 투사체, 예고 표시, 문, UI)은 조금도 어두워지지 않는다.
// - 빛 목록(_AKMood*)은 MoodLighting이 매 프레임 넣는다 (화면에 걸치는 빛 최대 24개).
// - 요철: 노멀맵 그림 없이 그림 밝기를 높이로 보고 둘레 8픽셀로 기울기를 잰다. 빛을 향한 면이 조금 더 밝아진다.
//   타일 시트(_Cell = 32)는 칸 밖 픽셀을 읽지 않게 칸 안으로 묶는다 (시트에서 옆 칸은 다른 타일이라서).
// - 빛 계산은 그림 픽셀 단위로 맞춰서, 화면을 키워도 도트 한 칸 안에서 밝기가 번지지 않는다.
// - _AKMoodAdd(마을 전용, 던전은 0): 빛 색을 조금 더해서 어두운 바닥 위에도 빛 웅덩이 색이 보이게 한다.
// - 눈부심 막기: 밝기 합은 _AKMoodCap(1.28배)에서 자르고, 원래 밝은 픽셀(수정, 용암, 등불)은 어두워지지 않되 1.1배까지만, 어떤 픽셀도 흰색으로 날아가지 않게 한다.
// - _AKMoodGlow(12/9 "화면 생동감" 2번, PostFx가 넣는다): 스스로 빛나는 픽셀만 1보다 밝게(HDR) 내서 블룸이 거기에만 걸리게 한다. 0이면 예전과 같다.
// 식과 값은 12/8에 SH가 확인한 '중간 세기' 목업과 같다. 배수는 모두 sRGB 기준 (Linear로 바꿔 곱한다).
Shader "AstralKin/Rooms/MoodLit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Ambient ("바탕 밝기 (sRGB 배수, 색 공간 변환 없이 Vector로 넣는다)", Vector) = (0.57, 0.60, 0.72, 1)
        _EmisLo ("이 밝기부터 스스로 빛나는 픽셀로 본다", Range(0, 1)) = 0.62
        _EmisHi ("이 밝기 이상은 전혀 어두워지지 않는다", Range(0, 1)) = 0.85
        _EmisSat ("스스로 빛나는 픽셀의 최소 채도 (밝은 회색 돌을 빼려고)", Range(0, 1)) = 0.2
        _Bump ("요철 세기", Range(0, 6)) = 3
        _Cell ("타일 칸 크기 (픽셀). 0이면 그림 한 장", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #define AK_MOOD_MAX 24

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 positionWS : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            // 그림 크기는 _MainTex_TexelSize가 아니라 텍스처에서 직접 읽는다 (12/9 마을 그림 바뀜 버그).
            // _MainTex_TexelSize를 UnityPerMaterial 밖에 두면 셰이더가 SRP Batcher 비호환이 되고, 그 경로에서는 재질 하나를 나눠 쓰는
            // 스프라이트들 사이에 그림(_MainTex)이 다시 묶이지 않아 소품이 앞서 그린 다른 소품 그림으로 그려졌다.
            float4 MainTexelSize()
            {
                uint w, h;
                _MainTex.GetDimensions(w, h);
                return float4(1.0 / w, 1.0 / h, w, h);
            }
            #define _MainTex_TexelSize MainTexelSize()

            CBUFFER_START(UnityPerMaterial)
                float4 _Ambient;
                float _EmisLo;
                float _EmisHi;
                float _EmisSat;
                float _Bump;
                float _Cell;
            CBUFFER_END

            // MoodLighting이 매 프레임 넣는 값 (재질 값이 아니라 전역 값)
            float4 _AKMoodPos[AK_MOOD_MAX]; // xy 빛 위치(월드), z 빛 높이(유닛), w 1/반지름
            float4 _AKMoodCol[AK_MOOD_MAX]; // rgb 색×세기 (sRGB 배수), a 요철 반영(1)·무시(0)
            float _AKMoodCount;
            float _AKMoodStrength;          // 0 끔 ~ 1 켬
            float _AKMoodCap;
            float _AKMoodAdd;               // 빛 둘레에 색을 '더하는' 양 (0 = 곱하기만. 마을처럼 분위기 있게 깔 때만 켠다)
            float _AKMoodGlow;              // 스스로 빛나는 픽셀을 1보다 밝게 내는 양 (블룸용, 0 = 끔)

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.positionWS = TransformObjectToWorld(v.positionOS).xy;
                o.color = v.color * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }

            // 높이 = 밝기 × 알파. texel은 그림 픽셀 좌표, lo~hi는 읽어도 되는 범위 (타일 한 칸 또는 그림 전체).
            half HeightAt(float2 texel, float2 lo, float2 hi)
            {
                float2 uv = clamp(texel, lo + 0.5, hi - 0.5) * _MainTex_TexelSize.xy;
                half4 s = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
                return sqrt(dot(s.rgb, half3(0.3, 0.59, 0.11))) * s.a; // 프로젝트는 Linear 색 공간: sqrt로 sRGB 밝기에 가깝게
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;

                // UV 한 칸이 월드에서 얼마인지 잰다 (회전 없는 그림 기준). 부호가 음수면 그림이 뒤집힌 것(flipX, 타일 무작위 뒤집기)이라 기울기 방향도 뒤집는다.
                float2 dux = ddx(i.uv), duy = ddy(i.uv);
                float2 dwx = ddx(i.positionWS), dwy = ddy(i.positionWS);
                float kx = (dux.x * dwx.x + duy.x * dwy.x) / max(dux.x * dux.x + duy.x * duy.x, 1e-12);
                float ky = (dux.y * dwx.y + duy.y * dwy.y) / max(dux.y * dux.y + duy.y * duy.y, 1e-12);
                float sx = kx < 0.0 ? -1.0 : 1.0;
                float sy = ky < 0.0 ? -1.0 : 1.0;

                float2 size = _MainTex_TexelSize.zw;
                float2 texel = i.uv * size;
                float2 lo = float2(0.0, 0.0), hi = size;
                if (_Cell > 0.5)
                {
                    lo = floor(texel / _Cell) * _Cell;
                    hi = lo + _Cell;
                }
                half gx = (HeightAt(texel + float2(2, 0), lo, hi) + HeightAt(texel + float2(1, 0), lo, hi)
                         - HeightAt(texel - float2(1, 0), lo, hi) - HeightAt(texel - float2(2, 0), lo, hi)) / 6.0;
                half gy = (HeightAt(texel + float2(0, 2), lo, hi) + HeightAt(texel + float2(0, 1), lo, hi)
                         - HeightAt(texel - float2(0, 1), lo, hi) - HeightAt(texel - float2(0, 2), lo, hi)) / 6.0;
                float3 n = normalize(float3(-gx * sx * _Bump, -gy * sy * _Bump, 1.0));

                // 그림 픽셀 한 칸 안에서는 같은 밝기: 이 픽셀이 속한 그림 픽셀의 한가운데 자리로 빛을 계산한다.
                // (월드 격자로 끊으면 반 픽셀 어긋나 놓인 소품에서 그림 픽셀 한 칸이 둘로 갈린다)
                float2 uvCenter = (floor(texel) + 0.5) * _MainTex_TexelSize.xy;
                float2 wp = i.positionWS + (uvCenter - i.uv) * float2(kx, ky);

                float3 L = _Ambient.rgb;
                float3 A = float3(0.0, 0.0, 0.0); // 더하는 빛: 어두운 풀밭 위에서도 등불 색이 보이게
                int count = (int)min(_AKMoodCount, (float)AK_MOOD_MAX);
                for (int k = 0; k < count; k++)
                {
                    float4 lp = _AKMoodPos[k];
                    float4 lc = _AKMoodCol[k];
                    float2 d = lp.xy - wp;
                    float t = saturate(1.0 - length(d) * lp.w);
                    float att = t * t * (3.0 - 2.0 * t);
                    float ndl = saturate(dot(n, normalize(float3(d, lp.z)))) * 1.35;
                    L += lc.rgb * (att * lerp(1.0, ndl, lc.a));
                    A += lc.rgb * (att * att);
                }
                L = min(L, _AKMoodCap);

                // 원래 밝은 픽셀(스스로 빛나는 부분)은 어둡게 하지 않는다. 대신 빛을 받아도 1.1배까지만.
                float3 srgb = pow(max(c.rgb, 0.0001), 1.0 / 2.2);
                float v = max(srgb.r, max(srgb.g, srgb.b));
                float sat = (v - min(srgb.r, min(srgb.g, srgb.b))) / v;
                float e = smoothstep(_EmisLo, _EmisHi, v) * smoothstep(_EmisSat - 0.05, _EmisSat + 0.05, sat);
                L = lerp(L, clamp(L, 1.0, 1.1), e);
                // 원래 밝은 픽셀(얼음 수정의 흰 면 등)이 빛을 받아 하얗게 날아가지 않게, 가장 밝은 채널이 0.96을 넘지 않는 만큼만 밝힌다
                L = min(L, max(1.0, 0.96 / v));

                float strength = saturate(_AKMoodStrength);
                L = lerp(float3(1.0, 1.0, 1.0), L, strength);
                if (_AKMoodAdd > 0.0)
                {
                    // sRGB에서 '곱하고 더한 뒤' Linear로 되돌린다. 스스로 빛나는 픽셀에는 더하지 않는다.
                    float3 outS = srgb * L + A * (_AKMoodAdd * strength * (1.0 - e));
                    c.rgb = pow(min(outS, 1.0), 2.2);
                }
                else
                    c.rgb *= pow(max(L, 0.0001), 2.2); // sRGB 배수를 Linear 색에 곱하기
                // 블룸용: 스스로 빛나는 픽셀만 HDR로 (화면에는 거의 같고, 블룸 기준 1을 넘는 만큼만 번진다)
                c.rgb *= 1.0 + max(_AKMoodGlow, 0.0) * e * strength;
                return c;
            }
            ENDHLSL
        }
    }
}
