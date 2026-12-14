
Shader "AeroTrain/Open Region Water"
{
    Properties
    {
        _Wet("Rain", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Wet;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world = TransformObjectToWorld(input.position);
                output.clip = TransformWorldToHClip(output.world);
                output.fog = ComputeFogFactor(output.clip.z);
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.11369,.13787));
                q += dot(q, q.yzx + 19.19);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell),Hash(cell + float2(1,0)),f.x),
                    lerp(Hash(cell + float2(0,1)),Hash(cell + 1),f.x),f.y);
            }

            float Waves(float2 p, float t)
            {
                float u = Noise(p * .51 + float2(-.04,-.18) * t);
                float s = Noise(float2(p.x*.9+p.y*.4,p.y*1.98-p.x*.75) + float2(.14,-.27) * t + u);
                float n = Noise(float2(p.x*3.84+p.y*1.39,p.y*5.31-p.x*2.08) - float2(.29,.62) * t);
                return u * .37 + s * .42 + n * .075;
            }

            float Rain(float2 p, float time)
            {
                float2 cell = floor(p * 2.4);
                float age = frac(time * 1.33 + Hash(cell));
                float2 center = .25 + .5 * float2(Hash(cell + 19),Hash(cell + 73));
                float d = length(frac(p * 2.4) - center);
                return smoothstep(.065,.004,abs(d - age*.32)) * (1-age) * smoothstep(0,.14,age);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.world.xz;
                float time = _Time.y;
                float wave = Waves(p,time);
                float rain = _Wet * Rain(p,time);
                float gx = Waves(p + float2(.13,0),time) - wave;
                float gz = Waves(p + float2(0,.13),time) - wave;
                half3 normal = normalize(half3(-gx*1.3+rain*.08,1,-gz*1.3-rain*.08));
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float2 screen = GetNormalizedScreenSpaceUV(input.clip);
                float waterDepth = -TransformWorldToView(input.world).z;
                float opaqueDepth = LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
                half depth = saturate((opaqueDepth-waterDepth) / max(.8,2.1 / max(.13,view.y)));
                half fresnel = .035 + .965 * pow(1-saturate(dot(view,normal)),5);
                half3 shade = lerp(half3(.085,.295,.25),half3(.009,.101,.123),depth);
                half3 reflected = GlossyEnvironmentReflection(reflect(-view,normal),input.world,.16+saturate(rain)*.27,1,screen);
                Light sun = GetMainLight();
                half glare = pow(saturate(dot(normal,SafeNormalize(view+sun.direction))),88);
                half foam = (1-smoothstep(.03,.20,depth)) * smoothstep(.48,.73,wave) * .19;
                half3 color = lerp(shade,reflected,fresnel*.87+.10) + sun.color * glare * .37 + foam;
                return half4(MixFog(color,input.fog), saturate(.24+depth*.62+fresnel*.29));
            }
            ENDHLSL
        }
    }
}
