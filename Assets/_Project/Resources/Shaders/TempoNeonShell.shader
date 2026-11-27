Shader "TempoBlade/NeonShell"
{
    Properties
    {
        _ShellColor ("Shell Color", Color) = (0.133, 0.827, 0.933, 1.0)
        _ShellColor2 ("Shell Color 2", Color) = (0.545, 0.361, 0.965, 1.0)
        _Extrude ("Extrude", Float) = 0.02
        _RimPower ("Rim Power", Float) = 2.5
        _Strength ("Strength", Range(0.0, 1.0)) = 0.0
        _Corrupt ("Corrupt", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+10"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "TempoNeonShellForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One One, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Global tempo neon parameters updated every frame by TempoNeonDirector
            float4 _TempoNeonParams;
            float4 _TempoNeonColor;
            float4 _TempoNeonColor2;
            float _TempoNeonTime;

            CBUFFER_START(UnityPerMaterial)
                float4 _ShellColor;
                float4 _ShellColor2;
                float _Extrude;
                float _RimPower;
                float _Strength;
                float _Corrupt;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS     : SV_POSITION;
                float3 positionWS     : TEXCOORD0;
                float3 normalWS       : TEXCOORD1;
                float3 objectOriginWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Precision-safe procedural hash for vertex slices, flicker, and dropouts
            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float B = saturate(_TempoNeonParams.z);
                float G = saturate(_TempoNeonParams.w);
                float corrupt = saturate(_Corrupt);

                // Skinning is already applied before vertex stage; transform directly to world space
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 objOriginWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                normalWS *= rsqrt(max(dot(normalWS, normalWS), 1e-6));

                // 1) Extrude shell outward along world normal
                float extrudeAmt = _Extrude * (1.0 + 2.0 * corrupt + B);
                posWS += normalWS * extrudeAmt;

                // 2) Horizontal world-space glitch slices along camera right (stable when _Corrupt and G are 0)
                float glitchMag = 0.12 * corrupt * (0.15 + G);
                if (glitchMag > 0.0001)
                {
                    float gStep = floor(_TempoNeonTime * 18.0);
                    float sliceId = floor(posWS.y * 7.0);
                    float objSeed = floor(objOriginWS.x * 2.0) * 3.1 + floor(objOriginWS.z * 2.0) * 5.7;

                    float sliceRand = Hash21(float2(sliceId, gStep + objSeed));
                    float sliceActive = step(lerp(0.84, 0.42, saturate(corrupt * 0.7 + G * 0.5)), sliceRand);
                    float sliceDir = Hash21(float2(sliceId + 37.1, gStep + objSeed)) * 2.0 - 1.0;

                    float3 camRightWS = UNITY_MATRIX_V[0].xyz;
                    camRightWS *= rsqrt(max(dot(camRightWS, camRightWS), 1e-6));
                    posWS += camRightWS * (sliceActive * sliceDir * glitchMag);
                }

                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.positionWS = posWS;
                OUT.normalWS = normalWS;
                OUT.objectOriginWS = objOriginWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float I = saturate(_TempoNeonParams.x);
                float B = saturate(_TempoNeonParams.z);
                float G = saturate(_TempoNeonParams.w);
                float t = _TempoNeonTime;
                float strength = max(_Strength, 0.0);
                float corrupt = saturate(_Corrupt);

                // Fade strictly to invisible when _TempoNeonParams is (0,0,0,0) or _Strength is 0
                float tempoGate = smoothstep(0.0, 0.05, max(I, max(B, G)));
                float master = strength * tempoGate;
                if (master <= 0.0001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                // Orthographic-accurate view vector (surface toward camera); falls back to perspective in Scene view
                float3 viewDirWS = (unity_OrthoParams.w > 0.5)
                    ? -GetViewForwardDir()
                    : (_WorldSpaceCameraPos - IN.positionWS);
                viewDirWS *= rsqrt(max(dot(viewDirWS, viewDirWS), 1e-6));

                float3 N = IN.normalWS * rsqrt(max(dot(IN.normalWS, IN.normalWS), 1e-6));

                // 1) Fresnel rim
                float ndotv = saturate(dot(N, viewDirWS));
                float rim = pow(max(1.0 - ndotv, 1e-4), max(_RimPower, 0.1));

                // 2) Moving scan band along world Y
                float scanSpeed = lerp(0.6, 1.4, saturate(I + corrupt * 0.5));
                float scanPhase = frac(IN.positionWS.y * 0.85 - t * scanSpeed);
                float sweepBand = smoothstep(0.76, 0.96, scanPhase) * (1.0 - smoothstep(0.96, 1.0, scanPhase));
                float fineScan = 0.5 + 0.5 * sin(IN.positionWS.y * 28.0 - t * 3.0);
                float band = saturate(sweepBand + fineScan * 0.18 * (0.3 + corrupt));

                // 3) Flicker and corruption noise
                float flickerTick = floor(t * 10.0);
                float objSeed = floor(IN.objectOriginWS.x * 2.0) * 13.7 + floor(IN.objectOriginWS.z * 2.0) * 29.1;
                float flickerRand = Hash21(float2(flickerTick, floor(IN.positionWS.y * 5.0) + objSeed));
                float flicker = lerp(1.0, 0.8 + 0.3 * flickerRand, saturate(corrupt * 0.6 + G * 0.25));

                float corruptNoise = Hash21(float2(floor(IN.positionWS.y * 12.0), floor(t * 16.0) + objSeed));
                float colorMix = saturate(band + corruptNoise * corrupt * 0.75);
                float3 shellColor = lerp(_ShellColor.rgb, _ShellColor2.rgb, colorMix);

                float energy = (rim + band * 0.6 + corrupt * 0.25) * flicker;
                float3 outRGB = shellColor * energy * master;

                // 4) High corruption (_Corrupt > 0.6): blocky screen-space dropouts and occasional full-body flash
                float highCorrupt = smoothstep(0.6, 0.75, corrupt);
                if (highCorrupt > 0.001)
                {
                    // Occasional brief full-body flash of _ShellColor2
                    float flashTick = floor(t * 10.0);
                    float flashRand = Hash21(float2(flashTick, objSeed + 91.3));
                    float bodyFlash = step(lerp(0.995, 0.97, highCorrupt), flashRand) * highCorrupt;
                    float3 flashCol = _ShellColor2.rgb * (0.75 + 0.5 * rim) * master;
                    outRGB = lerp(outRGB, flashCol, bodyFlash * 0.5);

                    // Blocky missing-data dropouts in screen space
                    float2 dropCell = floor(IN.positionCS.xy / 14.0);
                    float dropRand = Hash21(dropCell + floor(t * 15.0) * 19.37);
                    float dropoutMask = step(lerp(0.0, 0.14, highCorrupt), dropRand);
                    outRGB *= dropoutMask;
                }

                // Output alpha proportional to luminance so outer halo survives in premultiplied transparent RT
                float luminance = dot(outRGB, float3(0.2126, 0.7152, 0.0722));
                float outAlpha = saturate(luminance * 0.6);

                return half4(outRGB, outAlpha);
            }
            ENDHLSL
        }
    }
}
