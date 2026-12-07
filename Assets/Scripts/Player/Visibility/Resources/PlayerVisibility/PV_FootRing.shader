// 플레이어 시인성 발밑 고리: 코드로 만든 고리 그림의 색을 그대로 그린다 (빛 영향 없음).
// 진하기는 SpriteRenderer.color의 알파로 받는다 (피격 점멸을 따라간다).
Shader "AstralKin/PlayerVisibility/FootRing"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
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
            #pragma vertex PVVertex
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "PV_Common.hlsl"

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(c.a - 0.5);
                return half4(c.rgb * i.color.rgb, i.color.a);
            }
            ENDHLSL
        }
    }
}
