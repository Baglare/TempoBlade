// TempoBlade/UI/Hikaye: UI-05 P40-P46. Illustrasyonu ayri maskenin A kanaliyla canlandirir: yerel ruzgar (sac ve kumas),
// maskeyle kirpma (ani siniri, yansimanin yarisi) ve maske alaninda renk carpimi (Ebe'nin saci). Yuz ve metin sabit kalir.
// Zaman: _TempoUITime (UITween yazar; duraklatmada da akar).
Shader "TempoBlade/UI/Hikaye"
{
    Properties
    {
        [PerRendererData] _MainTex ("Art", 2D) = "white" {}
        _MaskTex ("Mask (A)", 2D) = "white" {}
        _MaskRect ("Art UV -> mask UV (offset, scale)", Vector) = (0,0,1,1)
        _Wind ("Wind (UV)", Float) = 0
        _Clip ("Clip to mask", Range(0,1)) = 0
        _Invert ("Invert mask", Range(0,1)) = 0
        _SideFade ("Right edge fade (UV)", Range(0,0.5)) = 0
        _MaskTint ("Tint in mask", Color) = (1,1,1,1)
        _Color ("Tint", Color) = (1,1,1,1)

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex, _MaskTex;
            float4 _MaskRect, _ClipRect;
            fixed4 _Color, _MaskTint;
            float _Wind, _Clip, _Invert, _SideFade, _TempoUITime;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float mask = tex2D(_MaskTex, IN.uv * _MaskRect.zw + _MaskRect.xy).a;
                mask = lerp(mask, 1 - mask, _Invert);
                float t = _TempoUITime;
                float2 sway = float2(sin(t * 1.15 + IN.uv.y * 11 + IN.uv.x * 5), 0.45 * sin(t * 0.83 + IN.uv.x * 13));
                fixed4 col = tex2D(_MainTex, IN.uv + sway * _Wind * mask) * IN.color;
                col.rgb *= lerp(fixed3(1, 1, 1), _MaskTint.rgb, mask * _MaskTint.a);
                col.a *= lerp(1, mask, _Clip);
                // Edge levhalari ekranin sag kenarina dayali cizildi; sahne ortasinda kullanilinca kesik gorunmesin.
                col.a *= _SideFade > 0 ? smoothstep(0, _SideFade, 1 - IN.uv.x) : 1;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
