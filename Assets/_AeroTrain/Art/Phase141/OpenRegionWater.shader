
Shader "AeroTrain/Open Region Water"
{
    Properties
    {
        _ScreenReflection("Opaque reflections", Range(0,1)) = 0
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Wet;
            float _ScreenReflection;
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

            // Trace only the visible part of the opposite bank. Fade edges and misses
            // into the sky probe instead of stretching the last available texel.
            half3 BankReflection(float3 origin, float3 ray, half3 sky, float2 pixel)
            {
                if (_ScreenReflection < .5 || ray.y < .01 || ray.y > .84) return sky;
                float3 start = TransformWorldToView(origin);
                if (start.z < -120) return sky;
                float3 direction = mul((float3x3)UNITY_MATRIX_V,ray);
                float t = .18 + Hash(floor(pixel))*.035;
                float previous = t;
                [loop] for (int marchStep = 0; marchStep < 19; marchStep++)
                {
                    float3 sampleVS = start + direction*t;
                    if (sampleVS.z > -.2) break;
                    float4 projected = ComputeScreenPos(mul(UNITY_MATRIX_P, float4(sampleVS,1)));
                    float2 uv = projected.xy / projected.w;
                    if (any(uv < .001) || any(uv > .999)) break;
                    float dz = -sampleVS.z - LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                    if (dz >= 0)
                    {
                        if (dz > 1.5 + t*.29) break;
                        float lo = previous, hi = t;
                        [unroll] for (int j = 0; j < 3; j++)
                        {
                            float m = (lo+hi)*.5;
                            sampleVS = start + direction*m;
                            projected = ComputeScreenPos(mul(UNITY_MATRIX_P,float4(sampleVS,1)));
                            uv = projected.xy / projected.w;
                            if (-sampleVS.z > LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams)) hi = m;
                            else lo = m;
                        }
                        float2 d = min(uv, 1-uv);
                        half fade = saturate(min(d.x,d.y)*13) * saturate((120+start.z)*.025);
                        return lerp(sky, SampleSceneColor(uv),fade);
                    }
                    previous = t;
                    t = t*1.25 + .23;
                }
                return sky;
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
                half3 normal = normalize(half3(-gx*.62+rain*.08,1,-gz*.68-rain*.08));
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                float2 screen = GetNormalizedScreenSpaceUV(input.clip);
                float waterDepth = -TransformWorldToView(input.world).z;
                float opaqueDepth = LinearEyeDepth(SampleSceneDepth(screen),_ZBufferParams);
                half depth = saturate((opaqueDepth-waterDepth) / max(.8,2.1 / max(.13,view.y)));
                half fresnel = .035 + .965 * pow(1-saturate(dot(view,normal)),5);
                half3 shade = lerp(half3(.063,.19,.152),half3(.014,.10,.117),depth);
                half3 reflected = GlossyEnvironmentReflection(reflect(-view,normal),input.world,.16+saturate(rain)*.27,1,screen);
                reflected = BankReflection(input.world,reflect(-view,normal),reflected,input.clip.xy);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                half glare = pow(saturate(dot(normal,SafeNormalize(view+sun.direction))),88);
                half foam = (1-smoothstep(.03,.20,depth)) * smoothstep(.48,.73,wave) * .19;
                half glint = pow(saturate(dot(normal,SafeNormalize(view+sun.direction))),452);
                shade *= lerp(.54,1,sun.shadowAttenuation)*(.87+.26*wave);
                half3 color = lerp(shade,reflected,saturate(fresnel*.78+.155))
                    + sun.color * (glare*.26+glint*.64)*sun.shadowAttenuation + foam;
                return half4(MixFog(color,input.fog), saturate(.34+depth*.51+fresnel*.45));
            }
            ENDHLSL
        }
    }
}
