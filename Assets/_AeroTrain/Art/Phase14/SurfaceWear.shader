Shader "AeroTrain/Surface Wear"
{
    Properties { _Tone("Wear color", Color)=(.19,.145,.09,.55) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tone;
            CBUFFER_END
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A a){ UNITY_SETUP_INSTANCE_ID(a); V o=(V)0; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(a.p.xyz); o.uv=a.uv; o.fog=ComputeFogFactor(o.p.z);return o; }
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.uv;
                half grain=frac(sin(dot(floor(uv*76),float2(13.41,71.3)))*12345.67);
                half edge=1-smoothstep(.21,.5,length((uv-.5)*float2(1,.95)));
                half twins=saturate(1-abs(abs(uv.x-.5)-.19)*12);
                half stripe=twins*(.5+.5*sin(uv.y*155+uv.x*2.6));
                half opacity=(grain*.45+stripe*.55)*edge*_Tone.a;
                return half4(MixFog(_Tone.rgb*(.64+grain*.36),i.fog),opacity);
            }
            ENDHLSL
        }
    }
}
