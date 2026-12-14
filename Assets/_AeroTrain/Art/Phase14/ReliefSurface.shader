Shader "AeroTrain/Relief Surface"
{
    Properties
    {
        _Grass("Grass", 2D) = "white" {}
        [Normal] _GrassNormal("Grass normals", 2D) = "bump" {}
        _Earth("Earth", 2D) = "white" {}
        [Normal] _EarthNormal("Earth normals", 2D) = "bump" {}
        _EarthMask("Metal / AO / smoothness", 2D) = "white" {}
        _Wet("Wetness", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_GrassNormal); SAMPLER(sampler_GrassNormal);
            TEXTURE2D(_Earth); SAMPLER(sampler_Earth);
            TEXTURE2D(_EarthNormal); SAMPLER(sampler_EarthNormal);
            TEXTURE2D(_EarthMask); SAMPLER(sampler_EarthMask);
            CBUFFER_START(UnityPerMaterial)
            float _Wet;
            CBUFFER_END

            struct In { float3 p: POSITION; float3 n: NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out
            {
                float4 clip: SV_POSITION;
                float3 world: TEXCOORD0;
                half3 n: TEXCOORD1;
                half fog: TEXCOORD2;
                float4 screen: TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Out Vertex(In i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Out o = (Out)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(i.p);
                o.clip = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(i.n);
                o.screen = ComputeScreenPos(o.clip);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half Noise(float2 p)
            {
                float2 a = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                float4 h = frac(sin(float4(dot(a,float2(127.1,311.7)),
                    dot(a+float2(1,0),float2(127.1,311.7)),dot(a+float2(0,1),float2(127.1,311.7)),
                    dot(a+1,float2(127.1,311.7))))*43758.5453);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            half4 Fragment(Out i): SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.world.xz;
                half3 up = normalize(i.n);
                half patch = Noise(p*.16);
                half fine = Noise(p*.75);
                half soil = saturate(smoothstep(.56,.82,patch*.7+fine*.3)+(1-up.y)*1.8);
                half3 grass = SAMPLE_TEXTURE2D(_Grass,sampler_Grass,p*.24).rgb;
                grass *= lerp(half3(.42,.91,.40),half3(.91,1.23,.54),Noise(p*.044));
                half3 earth = SAMPLE_TEXTURE2D(_Earth,sampler_Earth,p*.36).rgb;
                half micro = SAMPLE_TEXTURE2D(_Earth,sampler_Earth,float2(-p.y,p.x)*1.18).r;
                half4 orm = SAMPLE_TEXTURE2D(_EarthMask,sampler_EarthMask,p*.36);
                half3 g = UnpackNormal(SAMPLE_TEXTURE2D(_GrassNormal,sampler_GrassNormal,p*.24));
                half3 e = UnpackNormal(SAMPLE_TEXTURE2D(_EarthNormal,sampler_EarthNormal,p*.36));
                half2 bump = lerp(g.xy,e.xy,soil)*.55;
                half3 normal = normalize(up + half3(bump.x,0,bump.y));
                half wet = _Wet * smoothstep(.25,.7,Noise(p*.4));
                half3 color = lerp(grass,earth,soil) * (.80+patch*.33) * (.82+micro*.40) * (1-wet*.38);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 shadow = i.screen;
                #else
                float4 shadow = TransformWorldToShadowCoord(i.world);
                #endif
                Light light = GetMainLight(shadow);
                half diffuse = saturate(dot(normal,light.direction));
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half3 h = SafeNormalize(view+light.direction);
                half specular = pow(saturate(dot(normal,h)),lerp(22,62,wet))*lerp(.02,.12,wet);
                half3 lit = color*(max(.18,SampleSH(normal))*lerp(1,orm.g,soil*.45)+light.color*diffuse*light.shadowAttenuation);
                lit += light.color*specular*light.shadowAttenuation;
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
