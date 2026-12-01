// TempoBlade/AstralSealBreak: dilimde olum ("muhur kirilmasi"). DeathSlice MPB sozlesmesi BodyFX ile birebir aynidir:
// _Color, _EdgeColor, _Flat, _Slice, _Side, _PlanePoint, _PlaneNormal, _Offset, _Dissolve. Sure ve hareket DeathSlice icindedir.
// Govde buyuk, duzensiz cam kabuklara ayrilir (dunya uzayinda Voronoi), kesik ince kemik-altin cizgiyle acilir, ic yuzde
// kisa bir mor oz gorunur. _EdgeColor bilerek kullanilmaz: fraksiyon rengi savas alaninda parlak kirmizi ya da camgobegi verirdi.
Shader "TempoBlade/AstralSealBreak"
{
    Properties
    {
        _Color ("Color (DeathSlice)", Color) = (1, 1, 1, 1)
        _EdgeColor ("Edge Color (kullanilmaz)", Color) = (1, 1, 1, 1)
        _Flat ("Flat", Range(0, 1)) = 1
        _Slice ("Slice", Range(0, 1)) = 0
        _Side ("Side", Float) = 1
        _PlanePoint ("Plane Point (WS)", Vector) = (0, 0, 0, 0)
        _PlaneNormal ("Plane Normal (WS)", Vector) = (0, 1, 0, 0)
        _Offset ("Offset (WS)", Vector) = (0, 0, 0, 0)
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _Cells ("Kabuk Sikligi (1/m)", Float) = 1.9
        [HDR] _CutColor ("Kesik Cizgisi", Color) = (1.25, 1.02, 0.66, 1)
        [HDR] _CoreColor ("Bosluk Ozu", Color) = (0.34, 0.12, 0.80, 1)
        _Shell ("Kabuk", Color) = (0.22, 0.20, 0.27, 1)
        _Bone ("Donma Silueti", Color) = (0.40, 0.37, 0.43, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" "RenderType" = "Opaque" }

        Pass
        {
            Name "AstralSealBreak"
            Tags { "LightMode" = "UniversalForward" }
            Blend Off
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _EdgeColor;
                float4 _PlanePoint;
                float4 _PlaneNormal;
                float4 _Offset;
                float4 _CutColor;
                float4 _CoreColor;
                float4 _Shell;
                float4 _Bone;
                float _Flat;
                float _Slice;
                float _Side;
                float _Dissolve;
                float _Cells;
            CBUFFER_END
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 restWS     : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.restWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(OUT.restWS + _Offset.xyz);
                return OUT;
            }

            float3 ShellHash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // x: en yakin hucrenin rastgele degeri, y: hucre sinirina uzaklik (F2 - F1).
            float2 Shells(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;
                float id = 0.0;
                for (int z = -1; z <= 1; z++)
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z);
                    float3 h = ShellHash(cell + g);
                    float d = length(g + h - f);
                    if (d < f1) { f2 = f1; f1 = d; id = frac(h.x * 7.13 + h.y * 3.71); }
                    else if (d < f2) { f2 = d; }
                }
                return float2(id, f2 - f1);
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half cut = 0.0;
                if (_Slice > 0.5)
                {
                    float3 n = _PlaneNormal.xyz * rsqrt(max(dot(_PlaneNormal.xyz, _PlaneNormal.xyz), 1e-6));
                    float d = dot(IN.restWS - _PlanePoint.xyz, n) * _Side;
                    clip(d);
                    cut = (1.0 - smoothstep(0.008, 0.022, d)) + exp(-d * 24.0) * 0.22;
                }

                // Her kabuk kendi aninda kuculur; kalan parcalar buyuk ve duzensizdir.
                float2 shell = Shells(IN.restWS * _Cells);
                float k = saturate((_Dissolve - shell.x * 0.55) / 0.45);
                k *= k; // kabuk once oldugu gibi kalir, sonra hizla kuculur: govde ilk yarida okunur
                float limit = k * 1.05;
                clip(shell.y - limit + 1e-4);
                half seam = (1.0 - smoothstep(0.0, 0.05, shell.y)) * smoothstep(0.0, 0.06, _Dissolve);
                half chip = (1.0 - smoothstep(0.0, 0.045, shell.y - limit)) * step(0.001, k);

                float3 N = normalize(IN.normalWS);
                float3 V = -GetViewForwardDir();
                half facing = saturate(abs(dot(N, V)));
                half3 col = _Shell.rgb * ((0.55 + 0.45 * facing) * (0.75 + 0.5 * shell.x));
                col += half3(0.20, 0.15, 0.34) * pow(1.0 - facing, 2.5);
                col *= 1.0 - 0.8 * seam;

                half fade = saturate(1.0 - _Dissolve);
                half3 core = _CoreColor.rgb * ((0.12 + 0.88 * fade * fade) * (0.6 + 0.4 * facing));
                col = lerp(col, core, IS_FRONT_VFACE(face, 0.0, 1.0));
                col = lerp(col, half3(0.46, 0.42, 0.39), chip * 0.65);
                col = lerp(col, _Bone.rgb * (0.7 + 0.3 * facing), saturate(_Flat) * 0.70);
                col += _CutColor.rgb * (saturate(cut) * fade * (1.0 - saturate(_Flat) * 0.4));
                col = lerp(col, AstralLuma(col).xxx, saturate(_AstralState.x) * 0.8);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
