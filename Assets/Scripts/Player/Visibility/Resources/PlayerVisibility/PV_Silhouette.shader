// 플레이어 시인성 5번(가려질 때 실루엣): 스텐실 값이 맞는 픽셀(= 이 플레이어가 가려진 곳)에만 단색을 칠한다.
// 색은 SpriteRenderer.color(플레이어 색)로 받는다.
Shader "AstralKin/PlayerVisibility/Silhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _StencilRef ("Stencil Ref", Float) = 0
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 3
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Stencil
        {
            Ref [_StencilRef]
            ReadMask [_StencilReadMask]
            WriteMask 0
            Comp [_StencilComp]
            Pass Keep
        }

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
                return i.color;
            }
            ENDHLSL
        }
    }
}
