// 대시 잔상: 지금 재생 중인 대시 프레임을 그대로 받아 별빛 잔상으로 칠한다.
// - 몸: 원래 픽셀의 밝기를 5단계 팔레트(남색 → 보라 → 하늘색)로 바꾼다. 가장 밝은 단계는 빼서 몸은 보라 위주, 오래된 잔상일수록(_Heat가 낮을수록) 더 어두운 남색 쪽으로 내려간다.
// - 외곽 1px: 투명 픽셀과 맞닿은 픽셀은 테두리 색 (갓 생긴 잔상은 하늘색, 식으면 연보라).
// - 사라질 때: 반투명 대신 그림 픽셀 단위 4x4 디더로 구멍이 늘어나며 사라진다 (1-3 반투명 픽셀 없음). 테두리가 조금 더 오래 남는다.
// _Fade, _Heat는 DashAfterimage가 MaterialPropertyBlock으로 잔상마다 넣는다. 모든 색은 Docs/ArtStyle 팔레트에서 골랐다.
Shader "AstralKin/Vfx/DashGhost"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Fade ("Fade (1 보임, 0 사라짐)", Range(0, 1)) = 1
        _Heat ("Heat (1 갓 생김, 0 식음)", Range(0, 1)) = 1
        _SolidPart ("디더 없이 꽉 찬 구간 (수명 비율)", Range(0, 1)) = 0.4
        _Ramp0 ("몸 1 (가장 어두움)", Color) = (0.1647, 0.1529, 0.3765, 1)
        _Ramp1 ("몸 2", Color) = (0.2902, 0.1686, 0.4824, 1)
        _Ramp2 ("몸 3", Color) = (0.4392, 0.3804, 0.6863, 1)
        _Ramp3 ("몸 4", Color) = (0.4824, 0.7412, 0.9490, 1)
        _Ramp4 ("몸 5 (가장 밝음)", Color) = (0.7529, 0.7569, 0.8588, 1)
        _RimHot ("테두리 (갓 생김)", Color) = (0.5725, 0.9098, 0.9804, 1)
        _RimCool ("테두리 (식음)", Color) = (0.6275, 0.5412, 0.8863, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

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
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _Heat;
                float _SolidPart;
                half4 _Ramp0;
                half4 _Ramp1;
                half4 _Ramp2;
                half4 _Ramp3;
                half4 _Ramp4;
                half4 _RimHot;
                half4 _RimCool;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                SetUpSpriteInstanceProperties();
                v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.color = v.color * unity_SpriteColor;
                o.uv = v.uv;
                return o;
            }

            half AlphaAt(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            }

            // 4x4 Bayer 행렬 (0~1)
            static const float BayerM[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer4(uint2 p)
            {
                return (BayerM[(p.y & 3) * 4 + (p.x & 3)] + 0.5) / 16.0;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(c.a - 0.5);

                float2 ts = _MainTex_TexelSize.xy;
                half around = min(min(AlphaAt(i.uv + float2(ts.x, 0)), AlphaAt(i.uv - float2(ts.x, 0))),
                                  min(AlphaAt(i.uv + float2(0, ts.y)), AlphaAt(i.uv - float2(0, ts.y))));
                bool edge = around < 0.5;

                // 그림 픽셀 단위로 디더 (카메라가 움직여도 무늬가 그림에 붙어 있다)
                uint2 texel = (uint2)floor(i.uv * _MainTex_TexelSize.zw);
                float fade = saturate(_Fade / max(0.001, 1.0 - _SolidPart)) * i.color.a;
                clip((edge ? fade * 1.5 : fade) - Bayer4(texel));

                // 밝기는 그림 원래 색(sRGB) 기준으로 잰다
                half3 srgb = pow(max(c.rgb, 0), 1.0 / 2.2); // 프로젝트는 Linear 색 공간
                half lum = dot(srgb, half3(0.299, 0.587, 0.114));
                half t = saturate((lum - 0.03) / 0.85);
                int idx = (int)floor(t * 4.999);
                idx = clamp(idx - 1 - (int)round((1.0 - _Heat) * 2.0), 0, 4); // 가장 밝은 단계는 쓰지 않아 몸은 보라, 하늘색은 테두리 위주

                half3 col = idx == 0 ? _Ramp0.rgb : idx == 1 ? _Ramp1.rgb : idx == 2 ? _Ramp2.rgb : idx == 3 ? _Ramp3.rgb : _Ramp4.rgb;
                if (edge) col = _Heat > 0.5 ? _RimHot.rgb : _RimCool.rgb;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
