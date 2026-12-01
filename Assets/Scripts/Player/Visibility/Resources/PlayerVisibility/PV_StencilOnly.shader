// 플레이어 시인성(실루엣)용: 색은 그리지 않고 스프라이트 모양대로 스텐실 값만 남긴다.
// 플레이어 표시(자리 비트)와 가리는 물체 표시(가려짐 비트)에 같이 쓰고, 값은 코드(PlayerVisibility)가 재질마다 정한다.
Shader "AstralKin/PlayerVisibility/StencilOnly"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _StencilRef ("Stencil Ref", Float) = 0
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil Pass", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Cull Off
        ZWrite Off
        ColorMask 0

        Stencil
        {
            Ref [_StencilRef]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
            Comp [_StencilComp]
            Pass [_StencilPass]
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
                return 0;
            }
            ENDHLSL
        }
    }
}
