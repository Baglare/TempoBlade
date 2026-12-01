// TempoBlade/AstralLightShadow: T4'te kahramanin isiktan golgesi (SliceState.lightShadow, varsayilan acik).
// Kahramanin gercek aglari isik yonunde zemin duzlemine yatirilir. Yalniz AstralScreenFeature cizer: tutulma derecesinden
// SONRA, saldiri uyarilarindan ONCE. BlendOp Max: ust uste binen parcalar parlamayi artirmaz, siluet duz kalir.
// _AstralLightShadow.w = 0 iken (gecisin disinda) hicbir piksel parlamaz.
Shader "TempoBlade/AstralLightShadow"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+440" }
        Pass
        {
            Name "AstralLightShadow"
            Tags { "LightMode" = "UniversalForward" }
            BlendOp Max
            Blend One One
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

            float4 _AstralLightShadow;     // xyz zeminde metre basina kayma, w siddet (T4 gecisi)
            float4 _AstralLightShadowFoot; // xyz kahramanin ayagi (dunya)

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height      : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 p = TransformObjectToWorld(IN.positionOS.xyz);
                float3 up = AstralUp();
                float h = dot(p - _AstralLightShadowFoot.xyz, up);
                float above = max(0.0, h);
                // Zemine yatir, 15 mm yukarida tut (kakma ve derzlerle titremesin).
                p += up * (0.015 - h) + _AstralLightShadow.xyz * above;
                OUT.positionCS = TransformWorldToHClip(p);
                OUT.height = above;
                OUT.positionWS = p;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Soluk, az doygun altin; bas tarafina dogru yumusakca soner. Saldiri uyarisinin altinda neredeyse kaybolur.
                half fade = lerp(1.0, 0.12, smoothstep(0.15, 1.9, IN.height));
                half calm = lerp(0.2, 1.0, AstralWarningShade(IN.positionWS));
                return half4(half3(0.150, 0.128, 0.088) * (fade * calm * saturate(_AstralLightShadow.w)), 0.0);
            }
            ENDHLSL
        }
    }
}
