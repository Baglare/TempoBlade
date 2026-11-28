Shader "TempoBlade/BodyFX"
{
    // Govde efektleri icin tek shader (isiksiz, opak):
    //  - vurus parlamasi: duz renk siluet (_Flat = 1)
    //  - kesik olumu: dunya uzayinda bir duzlemin tek yanini cizer (_Slice = 1, _Side = +1 / -1),
    //    yarilar _Offset ile ayrilir, _Dissolve ile veri kiymiklarina cozulur.
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _EdgeColor ("Edge Color", Color) = (0.133, 0.827, 0.933, 1)
        _Flat ("Flat (1 = duz siluet)", Range(0, 1)) = 1
        _Slice ("Slice (1 = duzlemle kes)", Range(0, 1)) = 0
        _Side ("Side (+1 / -1)", Float) = 1
        _PlanePoint ("Plane Point (WS)", Vector) = (0, 0, 0, 0)
        _PlaneNormal ("Plane Normal (WS)", Vector) = (0, 1, 0, 0)
        _Offset ("Offset (WS)", Vector) = (0, 0, 0, 0)
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _EdgeWidth ("Edge Width", Float) = 0.05
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+5"
            "RenderType" = "Opaque"
        }

        Pass
        {
            Name "TempoBodyFXForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend Off
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _EdgeColor;
                float _Flat;
                float _Slice;
                float _Side;
                float4 _PlanePoint;
                float4 _PlaneNormal;
                float4 _Offset;
                float _Dissolve;
                float _EdgeWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 restWS     : TEXCOORD0; // kaydirilmamis dunya konumu (kesme ve cozulme buna gore)
                float3 normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 restWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.restWS = restWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(restWS + _Offset.xyz);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float edge = 0.0;
                float width = max(_EdgeWidth, 0.001);

                // 1) Duzlem kesimi: secilen yanin disi atilir.
                if (_Slice > 0.5)
                {
                    float3 n = _PlaneNormal.xyz * rsqrt(max(dot(_PlaneNormal.xyz, _PlaneNormal.xyz), 1e-6));
                    float d = dot(IN.restWS - _PlanePoint.xyz, n) * _Side;
                    clip(d);
                    edge = max(edge, 1.0 - saturate(d / width));
                }

                // 2) Cozulme: dunya uzayinda kucuk kupler halinde (veri kiymigi) kaybolur.
                if (_Dissolve > 0.001)
                {
                    float noise = Hash31(floor(IN.restWS * 14.0));
                    float left = noise - _Dissolve;
                    clip(left);
                    edge = max(edge, 1.0 - saturate(left / 0.12));
                }

                // Govdenin hacmi okunsun diye basit bakis golgelendirmesi (duz silueti _Flat = 1 kapatir).
                float3 N = IN.normalWS * rsqrt(max(dot(IN.normalWS, IN.normalWS), 1e-6));
                float3 V = -GetViewForwardDir();
                float facing = saturate(abs(dot(N, V)));
                float shade = lerp(0.45 + 0.55 * facing, 1.0, saturate(_Flat));

                float3 col = _Color.rgb * shade;
                // Ic yuz (kesik agzi) kenar renginde parlar.
                col = lerp(col, _EdgeColor.rgb, IS_FRONT_VFACE(face, 0.0, 0.85));
                col = lerp(col, _EdgeColor.rgb * 1.6, saturate(edge));
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
