Shader "Horror/SunCourt"
{
    Properties { _BaseColor("Paint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            float4 _VillageFire;
            struct Varyings { float4 positionCS : SV_POSITION; float3 light : TEXCOORD0; float depth : TEXCOORD1; float3 world : TEXCOORD2; };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                float beam = saturate(dot(TransformObjectToWorldNormal(normalOS), normalize(float3(-0.45,0.8,-0.6))));
                o.light = float3(.38,.38,.43) + beam * float3(1.1,.92,.65);
                o.world = TransformObjectToWorld(positionOS);
                o.depth = o.positionCS.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float haze = smoothstep(5,40,i.depth)*.43;
                float fire = _VillageFire.w * saturate(1-distance(i.world,_VillageFire.xyz)/6);
                return half4(float3(1,.22,.015)*fire+lerp(_BaseColor.rgb*i.light,float3(1,.73,.43),haze),1);
            }
            ENDHLSL
        }
    }
}
