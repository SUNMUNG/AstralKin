// 플레이어 시인성 셰이더가 같이 쓰는 부분이다.
// URP 2D 기본 스프라이트 셰이더처럼 좌우 뒤집기(flipX)와 SpriteRenderer.color를 받는다.
#ifndef PV_COMMON_INCLUDED
#define PV_COMMON_INCLUDED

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

Varyings PVVertex(Attributes v)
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

half PVAlpha(float2 uv)
{
    return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
}

#endif
