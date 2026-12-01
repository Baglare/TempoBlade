#ifndef TEMPOBLADE_ASTRAL_PASSES_INCLUDED
#define TEMPOBLADE_ASTRAL_PASSES_INCLUDED
// Ortak ShadowCaster / DepthOnly / DepthNormals. Dahil eden shader once CBUFFER'i ve su iki islevi tanimlar:
//   float3 AstralVertexOffset(float3 positionOS, float4 color, float2 uv)  yeni nesne uzayi konumu
//   void AstralClip(float2 uv)                                             alfa kesme (yoksa bos)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct AstralPassAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float4 color      : COLOR;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct AstralPassVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 normalWS   : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

AstralPassVaryings AstralShadowVert(AstralPassAttributes IN)
{
    AstralPassVaryings OUT = (AstralPassVaryings)0;
    UNITY_SETUP_INSTANCE_ID(IN);
    UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
    float3 positionWS = TransformObjectToWorld(AstralVertexOffset(IN.positionOS.xyz, IN.color, IN.uv));
    float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 dir = normalize(_LightPosition - positionWS);
#else
    float3 dir = _LightDirection;
#endif
    OUT.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, dir)));
    OUT.uv = IN.uv;
    OUT.normalWS = normalWS;
    return OUT;
}

half4 AstralShadowFrag(AstralPassVaryings IN) : SV_Target
{
    AstralClip(IN.uv);
    return 0;
}

AstralPassVaryings AstralDepthVert(AstralPassAttributes IN)
{
    AstralPassVaryings OUT = (AstralPassVaryings)0;
    UNITY_SETUP_INSTANCE_ID(IN);
    UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
    OUT.positionCS = TransformObjectToHClip(AstralVertexOffset(IN.positionOS.xyz, IN.color, IN.uv));
    OUT.uv = IN.uv;
    OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
    return OUT;
}

half AstralDepthFrag(AstralPassVaryings IN) : SV_Target
{
    AstralClip(IN.uv);
    return IN.positionCS.z;
}

half4 AstralDepthNormalsFrag(AstralPassVaryings IN, bool front : SV_IsFrontFace) : SV_Target
{
    AstralClip(IN.uv);
    return half4(NormalizeNormalPerPixel(IN.normalWS) * (front ? 1.0 : -1.0), 0.0);
}
#endif
