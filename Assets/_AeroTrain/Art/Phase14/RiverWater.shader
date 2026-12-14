Shader "AeroTrain/River Water"
{
    Properties
    {
        _Wet("Rain", Range(0,1)) = 0
        _Detail("Detail", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Wet;
            float _Detail;
            CBUFFER_END
            struct In { float4 p:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 clip:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; float fog:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Out Vertex(In i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Out o=(Out)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(i.p.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=i.uv;
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Fragment(Out i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p=i.world.xz;
                float t=_Time.y;
                half a=sin(dot(p,float2(1.7,.65))+t*1.2);
                half b=cos(dot(p,float2(-.8,2.5))-t*.84);
                half rain=sin(p.x*13+p.y*17-t*8)*_Detail*_Wet;
                half3 n=normalize(half3(a*.065+rain*.015,1,b*.072+rain*.018));
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half fresnel=pow(1-saturate(dot(view,n)),4);
                half shore=1-smoothstep(.014,.07,min(i.uv.x,1-i.uv.x));
                half foam=shore*smoothstep(.29,.74,a*.3+b*.35+.41);
                half3 reflected=SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0,samplerunity_SpecCube0,reflect(-view,n),1).rgb;
                Light sun=GetMainLight();
                half glint=pow(saturate(dot(n,SafeNormalize(view+sun.direction))),36);
                half3 deep=lerp(half3(.018,.104,.10),half3(.12,.23,.18),shore*.75);
                half3 color=lerp(deep,reflected,fresnel*.57+.12)+sun.color*glint*.24+foam*half3(.22,.26,.22);
                return half4(MixFog(color,i.fog),.78+fresnel*.19);
            }
            ENDHLSL
        }
    }
}
