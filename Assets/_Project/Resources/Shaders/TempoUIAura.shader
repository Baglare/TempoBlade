// TempoBlade/UI/Aura: UI-03C-R2 silah/kahraman sunumu. Onizleme dokusunun alfasindan yumusak hale ve ince kenar isigi uretir;
// modelin arkasinda ayni boyutta ikinci bir gorsel olarak durur. Ince bicaklari koyu zeminde ayirir, modele dokunmaz.
Shader "TempoBlade/UI/Aura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Silhouette", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Aura ("Hale yaricapi (x), kenar (y) [yukseklik orani], hale gucu (z), kenar gucu (w)", Vector) = (0.06, 0.005, 2.2, 0.9)

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
        Blend SrcAlpha One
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
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float4 _ClipRect, _Aura;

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

            float A(float2 uv) { return tex2Dlod(_MainTex, float4(uv, 0, 0)).a; }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 aspect = float2(_MainTex_TexelSize.w / max(_MainTex_TexelSize.z, 1.0), 1.0);
                // altin aci sarmali: 40 ornek, bantlasma yerine ince gren (piksel basina donme)
                float spin = frac(sin(dot(IN.vertex.xy, float2(12.9898, 78.233))) * 43758.5453) * 0.7;
                float sum = 0.0, w = 0.0;
                for (int i = 0; i < 40; i++)
                {
                    float r = sqrt((i + 0.5) / 40.0);
                    float a = i * 2.39996 + spin;
                    float k = (1.0 - r) * (1.0 - r) + 0.04;
                    sum += A(IN.uv + float2(cos(a), sin(a)) * r * _Aura.x * aspect) * k;
                    w += k;
                }
                float soft = saturate(sum / w * _Aura.z);
                float rim = 0.0;
                for (int j = 0; j < 12; j++)
                {
                    float a = j * 0.5235988;
                    rim = max(rim, A(IN.uv + float2(cos(a), sin(a)) * _Aura.y * aspect));
                }
                float self = A(IN.uv);
                float edge = saturate(rim - self) * _Aura.w;
                // doku sinirinda hale kesik gorunmesin
                float2 border = saturate(min(IN.uv, 1.0 - IN.uv) / (0.05 * aspect));
                float alpha = saturate(soft * soft * (3.0 - 2.0 * soft) * 0.75 + edge) * (1.0 - self * 0.9) * border.x * border.y;

                fixed4 col = IN.color;
                col.rgb = lerp(col.rgb, 1.0, edge * 0.45);
                col.a *= alpha;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
