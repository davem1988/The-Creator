Shader "The Creator/Planet Surface"
{
    Properties
    {
        _Ocean ("Deep water", Color) = (0.025,0.14,0.30,1)
        _Shelf ("Shallow water", Color) = (0.07,0.67,0.70,1)
        _Dry ("Dry rock", Color) = (0.77,0.52,0.31,1)
        _Wet ("Damp rock", Color) = (0.26,0.39,0.32,1)
        _Ice ("Polar ice", Color) = (0.83,0.92,0.99,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Ocean, _Shelf, _Dry, _Wet, _Ice;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 terrain : TEXCOORD2;
                float life : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 terrain : TEXCOORD0, float2 life : TEXCOORD1)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.positionOS = position;
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.terrain = terrain;
                o.life = life.x;
                return o;
            }

            // Fine mineral variation in planet space, continuous across all six faces.
            float4 Hash4(float4 v)
            {
                v = frac(v*0.1031);
                v *= v+33.33;
                return frac(v*(v+v));
            }

            float Noise(float3 p)
            {
                float3 f = frac(p);
                f = f*f*(3-2*f);
                float4 v = dot(floor(p),float3(1,157,113)) + float4(0,1,157,158);
                float4 h = lerp(Hash4(v), Hash4(v+113), f.z);
                float2 a = lerp(h.xz,h.yw,f.x);
                return lerp(a.x,a.y,f.y)-0.5;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.positionOS);
                float3 up = TransformObjectToWorldDir(d);
                float3 view = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(i.positionOS));
                Light sun = GetMainLight();
                float3 L = sun.direction;
                float mu = dot(up,L);
                float angle = saturate(dot(up,view));
                float latitude = abs(d.y);
                float3 p = d*43;
                float coarse = Noise(p*0.33);
                float grain = Noise(p) + 0.62*Noise(p.yzx*2.2) + 0.36*Noise(p.zxy*5.7);
                float fine = Noise(p*13.4);
                float h = i.terrain.x + 0.046*grain + 0.014*fine;
                float aa = max(0.002,0.5*fwidth(h));
                float land = smoothstep(-aa,aa,h);
                float ice = smoothstep(0.91,0.975,latitude + 0.075*coarse + 0.055*grain + 0.015*fine);

                float humidity = saturate(i.terrain.y + 0.35*grain + 0.35*coarse);
                float3 soil = lerp(_Dry.rgb,_Wet.rgb,smoothstep(0.18,0.75,humidity));
                float3 stone = lerp(float3(0.09,0.067,0.058),float3(0.32,0.27,0.2),0.55+grain);
                soil = lerp(soil,stone,smoothstep(0.21,0.59,h+grain*0.19));
                soil = lerp(float3(0.46,0.35,0.21),soil,smoothstep(0,0.022,h));
                float snow = smoothstep(0.68,0.8,h+latitude*latitude*0.43+grain*0.24);
                soil = lerp(soil,_Ice.rgb,snow);
                soil *= 1 + 0.56*grain + 0.19*fine;
                float canopy = saturate(i.life);
                float3 leaf = lerp(float3(0.18,0.32,0.12), float3(0.10,0.42,0.16), humidity);
                soil = lerp(soil, leaf * (0.82 + 0.28*grain), canopy * land * (1-snow) * 0.85);

                float shelf = exp2(16*min(h,0));
                float3 water = _Ocean.rgb * (0.65 + 0.85*exp2(4*min(0,h)) + 0.22*coarse);
                water += _Shelf.rgb * shelf * (0.58 + 0.17*grain);
                float3 baseColor = lerp(lerp(water,soil,land), _Ice.rgb*(0.94+0.22*grain),ice);

                float3 N = normalize(lerp(up,i.normalWS,land));
                float light = saturate(dot(N,L)) * smoothstep(-0.065,0.06,mu);
                float daylight = smoothstep(-0.16,0.45,mu);
                float3 diffuse = sun.color * light + float3(0.085,0.12,0.18)*daylight;
                float3 color = baseColor*(diffuse + float3(0.0007,0.001,0.002));
                float spec = saturate(dot(reflect(-L,up),view));
                float glint = pow(spec,135)*0.38 + pow(spec,19)*0.034;
                color += sun.color * glint * (1-land)*(1-ice)*smoothstep(0,0.22,mu);

                // Blue aerial perspective at grazing angles and warm, low sunlight at dusk.
                float rim = 1-angle;
                float3 air = float3(0.095,0.39,0.9);
                color += air*(0.018+0.46*pow(rim,4))*smoothstep(-0.19,0.37,mu);
                color += float3(0.11,0.033,0.009)*exp2(-410*mu*mu)*(0.14+rim*rim);
                return float4(color,1);
            }
            ENDHLSL
        }
    }
}
