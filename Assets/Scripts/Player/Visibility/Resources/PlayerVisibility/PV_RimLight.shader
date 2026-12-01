// 플레이어 시인성 6번(림라이트): 스프라이트에서 바로 위 픽셀이 비어 있는 픽셀(= 윗가장자리)만 1px 밝은 선으로 칠한다.
// 그림을 다시 그리지 않고 캐릭터 그림 위에 한 번 더 얹는다. 색은 SpriteRenderer.color로 받는다.
Shader "AstralKin/PlayerVisibility/RimLight"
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
                clip(PVAlpha(i.uv) - 0.5);
                clip(0.5 - PVAlpha(i.uv + float2(0, _MainTex_TexelSize.y)));
                return i.color;
            }
            ENDHLSL
        }
    }
}
