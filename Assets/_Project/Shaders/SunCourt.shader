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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            float4 _VillageFire;
            float _VillageHome;
            float _VillageSun;
            struct Varyings { float4 positionCS : SV_POSITION; float3 light : TEXCOORD0; float depth : TEXCOORD1; float3 world : TEXCOORD2; };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                float3 lightDir = lerp(normalize(float3(-.45,.8,-.6)), GetMainLight().direction, _VillageSun);
                float beam = saturate(dot(TransformObjectToWorldNormal(normalOS), lightDir));
                o.light = float3(.38,.38,.43) + beam * float3(1.1,.92,.65);
                o.world = TransformObjectToWorld(positionOS);
                o.depth = o.positionCS.w;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float haze = smoothstep(5,40,i.depth)*.43;
                float fire = _VillageFire.w * saturate(1-distance(i.world,_VillageFire.xyz)/6);
                // 追逐时在窗边和门口留冷光，便于从矮篱另一侧认出家。
                float glow = saturate(1-distance(i.world,float3(-3.64,1.7,-7.55))/2.45)
                           + saturate(1-distance(i.world,float3(0,1.38,-5.9))/2.15);
                float3 home = float3(.68,1.45,2.35)*glow*_VillageHome*(.09+.91*step(.83,_BaseColor.r));
                // 只增强贴近地面的红色导线，保持路边景物的原有明暗。
                float thread = (1-step(.1,i.world.y))*step(.29,_BaseColor.r)*step(_BaseColor.g,.12);
                home += float3(1.55,.055,.014)*thread*_VillageHome;
                // 只在风车镇接收村民的硬阴影。门光、火光和红线不跟着地面一起变暗。
                float3 shade = i.light;
                if (_VillageSun > .5)
                {
                    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                        float4 coord = ComputeScreenPos(TransformWorldToHClip(i.world));
                    #else
                        float4 coord = TransformWorldToShadowCoord(i.world);
                    #endif
                    float direct = MainLightRealtimeShadow(coord);
                    shade = lerp(float3(.22,.22,.32), shade - float3(.08,.08,.03), step(.5,direct));
                }
                return half4(home+float3(1,.22,.015)*fire+lerp(_BaseColor.rgb*shade,float3(1,.73,.43),haze),1);
            }
            ENDHLSL
        }
    }
}
