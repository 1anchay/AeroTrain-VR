Shader "AeroTrain/Open Region Ground"
{
    Properties
    {
        _Grass("Grass", 2D) = "white" {}
        [Normal] _GrassNormal("Grass normals", 2D) = "bump" {}
        _Earth("Earth", 2D) = "white" {}
        [Normal] _EarthNormal("Earth normals", 2D) = "bump" {}
        _EarthMask("Metal / AO / smoothness", 2D) = "white" {}
        _Bank("River gravel", 2D) = "white" {}
        [Normal] _BankNormal("River gravel normals", 2D) = "bump" {}
        _RegionIrradiance("Baked regional diffuse radiance", 2D) = "white" {}
        _RegionProbeWeight("Baked light weight", Range(0,1)) = 0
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
            TEXTURE2D(_Bank); SAMPLER(sampler_Bank);
            TEXTURE2D(_BankNormal); SAMPLER(sampler_BankNormal);
            TEXTURE2D(_RegionIrradiance); SAMPLER(sampler_RegionIrradiance);
            CBUFFER_START(UnityPerMaterial)
            float _Wet;
            float _RegionProbeWeight;
            CBUFFER_END

            struct In { float3 p: POSITION; float3 n: NORMAL; half4 color: COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out
            {
                float4 clip: SV_POSITION;
                float3 world: TEXCOORD0;
                half3 n: TEXCOORD1;
                half fog: TEXCOORD2;
                half2 habitat: TEXCOORD4;
                float4 screen: TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Out Vertex(In i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Out o = (Out)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.habitat = i.color.rg;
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
                half patch = Noise(p*.093);
                half fine = Noise(p*.75);
                half soil = saturate(smoothstep(.61,.90,patch*.61+fine*.23+Noise(p*.043)*.16)+(1-up.y)*1.17);
                half macro = Noise(p*.017);
                float2 drift = float2(Noise(p*.061), Noise(p*.067+31))*1.6;
                float furrow = (p.x+p.y*.145)*4.7;
                half rows = lerp(smoothstep(.40,.81,sin(furrow)*.5+.5),.5,saturate(fwidth(furrow)*.45));
                half crop = smoothstep(.42,.81,i.habitat.y);
                half bank = smoothstep(.2,.86,i.habitat.x);
                half3 grass = lerp(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,p*.23+drift).rgb,
                    SAMPLE_TEXTURE2D(_Grass,sampler_Grass,float2(-p.y,p.x)*.136+1.23).rgb, macro*.48);
                half3 earth = SAMPLE_TEXTURE2D(_Earth,sampler_Earth,p*.36).rgb;
                half micro = SAMPLE_TEXTURE2D(_Earth,sampler_Earth,float2(-p.y,p.x)*1.18).r;
                half4 orm = SAMPLE_TEXTURE2D(_EarthMask,sampler_EarthMask,p*.36);
                half3 g = UnpackNormal(SAMPLE_TEXTURE2D(_GrassNormal,sampler_GrassNormal,p*.24));
                half3 e = UnpackNormal(SAMPLE_TEXTURE2D(_EarthNormal,sampler_EarthNormal,p*.36));
                half3 gravel = SAMPLE_TEXTURE2D(_Bank,sampler_Bank,p*.61).rgb;
                half2 gravelNormal = UnpackNormal(SAMPLE_TEXTURE2D(_BankNormal,sampler_BankNormal,p*.61)).xy;
                half2 bump = lerp(lerp(g.xy,e.xy,soil),gravelNormal,bank)*.63;
                half3 normal = normalize(up + half3(bump.x,0,bump.y));
                half wet = _Wet * smoothstep(.25,.7,Noise(p*.4));
                half puddle = smoothstep(.68,.81,Noise(p*.29)) * saturate((up.y-.98)*50) * _Wet;
                half meadow = smoothstep(.18,.85,Noise(p*.038)*.63+macro*.37);
                half3 foliage = grass * lerp(half3(.48,1.03,.65), half3(.88,1.18,.71), meadow);
                half3 cover = lerp(lerp(foliage,earth*half3(.82,.88,.81),soil),gravel,bank);
                cover = lerp(cover, lerp(earth*.82,grass*half3(.87,.86,.54),rows),crop);
                half3 color = cover * (.76+patch*.2+macro*.29) * (.85+micro*.32) * (1-wet*.34-puddle*.15);
                wet = saturate(wet+puddle*.69+bank*.09);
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
                float2 grid = ((p + 450) / 25 + .5) / 41;
                half3 baked = SAMPLE_TEXTURE2D(_RegionIrradiance,sampler_RegionIrradiance,grid).rgb;
                half3 diffuseGI = lerp(max(.07,SampleSH(normal)), max(.014,baked), _RegionProbeWeight);
                diffuseGI *= lerp(.72,1,bank);
                half3 lit = color*(diffuseGI*lerp(1,orm.g,soil*.45)+light.color*diffuse*light.shadowAttenuation);
                half fresnel = pow(1-saturate(dot(view,normal)),4);
                lit += GlossyEnvironmentReflection(reflect(-view,normal),i.world,.24,1,GetNormalizedScreenSpaceUV(i.clip)) * puddle * fresnel * .26;
                lit += light.color*specular*light.shadowAttenuation;
                return half4(MixFog(lit,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
