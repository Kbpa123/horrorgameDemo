Shader "Horror/VillageFigure"
{
    Properties
    {
        [NoScaleOffset] _Grain("Surface grain", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Figure"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                half3 dye : COLOR;
            };

            Varyings Vert(float3 p : POSITION, float3 n : NORMAL, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(p);
                o.normal = TransformObjectToWorldNormal(n);
                o.world = TransformObjectToWorld(p);
                o.local = p;
                o.dye = color.rgb;
                // 保留老式几何抖动，近景黑眼珠不随屏幕像素错开。
                float2 grid = float2(240 * _ScreenParams.x / _ScreenParams.y, 240);
                float w = max(o.position.w, .01);
                float2 ndc = o.position.xy / w;
                o.position.xy += (round(ndc * grid) / grid - ndc) * w * .55;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 黑瞳孔不参与高光、表面杂色与远景提亮。
                if (dot(i.dye, half3(1,1,1)) < .0001) return half4(0,0,0,1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadow = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadow = TransformWorldToShadowCoord(i.world);
                #endif
                Light sun = GetMainLight(shadow);
                float facing = dot(normalize(i.normal), sun.direction);
                float direct = (.37*step(.02,facing) + .34*step(.33,facing) + .29*step(.68,facing))
                               * step(.53, sun.shadowAttenuation);

                // 在部件本地空间采样。头动时颗粒留在皮肤上，不随屏幕或时间漂动。
                float2 uv = (i.local.xy + i.local.z * float2(.53,-.81)) * 1.39;
                float grain = SAMPLE_TEXTURE2D(_Grain, sampler_Grain, uv).r - .5;
                half3 light = half3(.23,.215,.34) + sun.color * direct * half3(.63,.75,1.08);
                half3 paint = i.dye * light * half3(1,1.15,2.78) * (1.0 + grain * .36);
                if (i.dye.b > .91 && i.dye.r > .91)
                    paint = max(paint, half3(.69,.95,2.05)) + half3(.06,.14,.75)*direct;
                if (i.dye.r > .63 && i.dye.g < .023)
                    paint = max(paint, half3(.6,.002,.014));
                float haze = smoothstep(6,40,distance(i.world,_WorldSpaceCameraPos))*.35;
                return half4(lerp(paint,half3(1,.73,.43),haze),1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 ShadowVert(float3 p : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                float3 world = TransformObjectToWorld(p);
                float3 normal = TransformObjectToWorldNormal(n);
                float3 biased = ApplyShadowBias(world, normal, _LightDirection);
                return ApplyShadowClamping(TransformWorldToHClip(biased));
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
