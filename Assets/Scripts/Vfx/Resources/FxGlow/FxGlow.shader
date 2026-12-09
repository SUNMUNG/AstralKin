// 이펙트 발광 (SH 12/9 "화면 생동감" 1~4번): 이펙트 스프라이트용. 보통 스프라이트처럼 그리되, 밝은 픽셀만 1보다 밝게(HDR) 내보낸다.
// 블룸은 이제 밝기 1을 넘는 픽셀만 번지게 하므로(PostFx), 캐릭터·타일은 그대로 두고 이펙트의 밝은 심과 발광 픽셀만 빛난다.
// - 세기는 전역 값 _AKFxGlow (PostFx가 매 프레임 넣는다). 0이면 그냥 스프라이트(빛 안 받는 Unlit)와 똑같다.
// - 어두운 테두리 픽셀은 밝게 하지 않는다 (sRGB 밝기 0.7 ~ 0.95 사이에서 서서히, 가장 밝은 심만).
// - 흰색에 가까운 픽셀은 밝히지 않는다 (채도 0.18 ~ 0.4 사이에서 서서히). 흰 심이 번지면 눈부셔서 (SH 12/9).
// - 재질 하나를 여러 이펙트가 나눠 쓴다. SRP Batcher가 그림을 섞지 않게 재질 값은 모두 UnityPerMaterial 안에 둔다 (#122 교훈).
Shader "AstralKin/Vfx/FxGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _GlowScale ("발광 배수 (전역 세기에 곱한다)", Float) = 1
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

            CBUFFER_START(UnityPerMaterial)
                float _GlowScale;
            CBUFFER_END

            float _AKFxGlow; // 전역 값 (재질 값 아님)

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

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                float3 srgb = pow(max(c.rgb, 0.0001), 1.0 / 2.2); // 프로젝트는 Linear: sRGB 밝기로 판단
                float v = max(srgb.r, max(srgb.g, srgb.b));
                float sat = (v - min(srgb.r, min(srgb.g, srgb.b))) / max(v, 0.0001);
                // 흰색에 가까운 픽셀(채도 낮음)은 밝히지 않는다: 별의아이 공격 이펙트는 흰 심이 많아서 그게 번지면 눈이 아프다 (SH 12/9).
                // 하늘색·금색처럼 색이 있는 밝은 픽셀만 빛난다.
                c.rgb *= 1.0 + max(_AKFxGlow, 0.0) * _GlowScale * smoothstep(0.7, 0.95, v) * smoothstep(0.18, 0.4, sat);
                return c;
            }
            ENDHLSL
        }
    }
}
