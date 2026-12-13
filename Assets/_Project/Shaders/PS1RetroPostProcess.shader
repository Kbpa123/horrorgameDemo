Shader "HorrorGame/PostProcess/PS1RetroPostProcess"
{
    Properties
    {
        [Range(0, 1)] _RetroIntensity ("Retro Intensity", Float) = 1.0
        [Range(120, 720)] _TargetVerticalResolution ("Target Vertical Resolution", Float) = 240.0
        [Range(4, 64)] _ColorSteps ("Color Quantization Steps", Float) = 12.0
        [Range(0, 1)] _DitherStrength ("Bayer Dither Strength", Float) = 0.45
        [Range(0, 0.6)] _ScanlineIntensity ("Scanline Intensity", Float) = 0.12
        [Range(0, 0.2)] _NoiseIntensity ("Film Noise Intensity", Float) = 0.04
        [Range(0, 60)] _NoiseSpeed ("Noise Flicker Speed", Float) = 16.0
        [Range(0, 0.005)] _ChromaticShift ("Chromatic Shift", Float) = 0.0006
        [Range(0, 1)] _VignetteIntensity ("Retro Vignette Intensity", Float) = 0.38
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "PS1RetroPostProcessPass"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RetroIntensity;
                float _TargetVerticalResolution;
                float _ColorSteps;
                float _DitherStrength;
                float _ScanlineIntensity;
                float _NoiseIntensity;
                float _NoiseSpeed;
                float _ChromaticShift;
                float _VignetteIntensity;
            CBUFFER_END

            // 4x4 Bayer 有序抖动矩阵（输出范围 [-0.5, 0.5]），增强 PS1 色带过渡质感
            float SampleBayer4x4(int2 pixelCoord)
            {
                static const float bayerMatrix[16] =
                {
                     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
                    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
                     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
                    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0
                };

                int x = pixelCoord.x & 3;
                int y = pixelCoord.y & 3;
                return bayerMatrix[y * 4 + x] - 0.5;
            }

            // 无斜纹伪随机哈希（返回 [0, 1]）
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;
                half4 nativeColor = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float intensity = saturate(_RetroIntensity);
                if (intensity <= 0.0001)
                {
                    return nativeColor;
                }

                // 根据屏幕宽高比构建正方形虚拟像素网格
                float screenAspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float vertRes = max(32.0, round(_TargetVerticalResolution));
                float2 virtualRes = float2(max(32.0, round(vertRes * screenAspect)), vertRes);

                float2 pixelCoord = floor(uv * virtualRes);
                float2 snappedUv = (pixelCoord + 0.5) / virtualRes;

                // 点采样低分辨率画面并叠加轻微红蓝通道色差
                float chromaOffset = _ChromaticShift * intensity;
                half r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, saturate(snappedUv + float2(chromaOffset, 0.0))).r;
                half g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, snappedUv).g;
                half b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, saturate(snappedUv - float2(chromaOffset, 0.0))).b;

                // 转换到感知 sRGB 空间，记录原始感知亮度供极暗部噪点衰减使用
                half3 retroSrgb = LinearToSRGB(saturate(half3(r, g, b)));
                float originalLuma = dot((float3)retroSrgb, float3(0.2126, 0.7152, 0.0722));

                // 先执行 Bayer 有序抖动 + 色彩量化，完整保留手电筒与台灯光晕色带
                float dither = SampleBayer4x4(int2(pixelCoord));
                float steps = max(2.0, _ColorSteps);
                retroSrgb = saturate(retroSrgb + (dither / steps) * _DitherStrength);
                retroSrgb = floor(retroSrgb * steps + 0.5) / steps;

                // 虚拟像素行对齐扫描线
                float scanMask = (float)(int(pixelCoord.y) & 1);
                retroSrgb *= (1.0 - _ScanlineIntensity * scanMask);

                // 屏幕边缘径向暗角（Vignette）
                float2 centeredUv = (uv - 0.5) * 2.0;
                float edgeDarkening = saturate(1.0 - dot(centeredUv, centeredUv) * _VignetteIntensity * 0.65);
                retroSrgb *= edgeDarkening;

                // 在量化之后叠加单色灰度颗粒噪点，并随原始像素亮度衰减（消除黑墙彩砂感）
                float lumaAtten = smoothstep(0.02, 0.28, originalLuma);
                float noiseFrame = floor(_Time.y * max(0.0, _NoiseSpeed));
                float monoGrain = (Hash12(pixelCoord + float2(noiseFrame * 17.0, noiseFrame * 31.0)) * 2.0 - 1.0)
                    * _NoiseIntensity * lumaAtten * edgeDarkening;
                retroSrgb = saturate(retroSrgb + half3(monoGrain, monoGrain, monoGrain));

                half3 retroLinear = SRGBToLinear(retroSrgb);
                half3 finalRgb = lerp(nativeColor.rgb, retroLinear, (half)intensity);
                return half4(finalRgb, nativeColor.a);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
