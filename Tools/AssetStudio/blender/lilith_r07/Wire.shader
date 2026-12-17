Shader "Hidden/CH-R07/Wire"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 position : SV_POSITION; float3 bary : TEXCOORD0; };
            V vert(float3 p: POSITION)
            {
                V o;
                o.position=TransformObjectToHClip(p);
                o.bary=0;
                return o;
            }
            [maxvertexcount(3)]
            void geom(triangle V input[3], inout TriangleStream<V> stream)
            {
                for(int i=0;i<3;i++)
                {
                    V o=input[i];
                    o.bary=float3(i==0,i==1,i==2);
                    stream.Append(o);
                }
            }
            half4 frag(V i): SV_Target
            {
                float3 aa=smoothstep(0, .63*fwidth(i.bary), i.bary);
                return half4(lerp(float3(.31,.62,.76),float3(.014,.009,.028),min(aa.x,min(aa.y,aa.z))),1);
            }
            ENDHLSL
        }
    }
}
