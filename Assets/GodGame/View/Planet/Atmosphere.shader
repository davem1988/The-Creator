Shader "The Creator/Atmospheric Limb"
{
    Properties
    {
        _Intensity ("Intensity", Range(0,2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Front ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // Back faces are occluded by terrain. Measure the remaining rays' tangent altitude.
                float3 ray = normalize(i.positionWS-_WorldSpaceCameraPos);
                float3 toCenter = TransformObjectToWorld(float3(0,0,0))-_WorldSpaceCameraPos;
                float3 closest = ray*dot(ray,toCenter)-toCenter;
                // The shell uses Unity's half-unit sphere at 1.12 planet radii.
                float radius = length(TransformObjectToWorldDir(float3(1,0,0),false)) / 2.24;
                float height = max(0,length(closest)/radius-1);
                float mu = dot(normalize(closest),GetMainLight().direction);
                float3 air = float3(0.10,0.42,1)*smoothstep(-0.21,0.38,mu);
                air += float3(0.26,0.063,0.013)*exp2(-170*mu*mu);
                float density = 0.62*exp2(-145*height) + 0.044*exp2(-54*height);
                return float4(air*density*_Intensity*(1-smoothstep(0.07,0.1,height)),0);
            }
            ENDHLSL
        }
    }
}
