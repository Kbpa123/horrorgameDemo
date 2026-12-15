Shader "Horror/Carved"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 paint : COLOR;
                float depth : TEXCOORD0;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float4 tint : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(positionOS);
                // 近景保留眼珠的形状，远景轮廓按低分辨率网格轻微跳动。
                float2 grid = float2(240 * _ScreenParams.x / _ScreenParams.y, 240);
                float w = max(o.position.w, .01);
                float2 ndc = o.position.xy / w;
                o.position.xy += (round(ndc * grid) / grid - ndc) * w * .66;
                float3 n = TransformObjectToWorldNormal(normalOS);
                float sun = floor(saturate(dot(n, normalize(float3(-.64,.76,-.53)))) * 5 + .5) * .2;
                float rim = saturate(dot(n, normalize(float3(.7,.5,.45))));
                o.paint = tint.rgb * (half3(.47,.39,.42) + half3(.85,.78,.59)*sun + half3(.52,.31,.16)*rim);
                // 在夕照滤镜前给亮色漆留出冷色反光，眼白和面粉帽不与皮肤混色。
                o.paint *= half3(1,1.14,2.45);
                o.paint += half3(.035,.32,1.65)*smoothstep(.58,.84,tint.b);
                o.depth = w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float haze = smoothstep(5,40,i.depth)*.43;
                return half4(lerp(i.paint,half3(1,.73,.43),haze),1);
            }
            ENDHLSL
        }
    }
}
