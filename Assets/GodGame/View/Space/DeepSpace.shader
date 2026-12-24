Shader "The Creator/Deep Space"
{
    Properties
    {
        _Exposure ("Sky brightness", Range(0, 3)) = 1
        _Galaxies ("Distant galaxies", Range(0, 2)) = 1
        _Stars ("Starlight", Range(0, 2)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Exposure, _Galaxies, _Stars, _Rotation;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                float s,c;
                sincos(radians(_Rotation),s,c);
                o.ray = position;
                o.ray.xz = mul(float2x2(c,-s,s,c),position.xz);
                return o;
            }

            // Use a 3D lattice so neither cubemap seams nor latitude poles affect the stars.
            float3 RandomCell(int3 cell)
            {
                uint3 h = asuint(cell) * 1664525u + 1013904223u;
                h.x += h.y*h.z; h.y += h.z*h.x; h.z += h.x*h.y;
                h ^= h >> 16u;
                h.x += h.y*h.z; h.y += h.z*h.x; h.z += h.x*h.y;
                return float3(h) * (1.0/4294967296.0);
            }

            float3 Stars(float3 d, float pixel, float scale, float size, float power, float seed)
            {
                float3 p = d * scale + seed;
                float3 r = RandomCell(int3(floor(p)));
                float3 offset = (frac(p) - (0.18 + 0.64*r))/scale;
                float radial = dot(d,offset);
                float tangent2 = max(0,dot(offset,offset) - radial*radial);
                float magnitude = frac(dot(r,float3(17.7,12.5,21.2)));
                float radius = size * (0.55 + 0.55*magnitude);
                // Filter each point in the image plane without changing its intrinsic brightness.
                float width2 = radius*radius + 0.17*pixel*pixel;
                float depth = exp2(-radial*radial/(size*size));
                float core = exp2(-tangent2/width2) * radius*radius/width2;
                float glow = 0.009 * exp2(-tangent2/(8*width2));
                float fade = 1 - smoothstep(0.11,0.18,length(offset)*scale);
                float temp = frac(dot(r,float3(8.9,4.3,13.2)));
                float3 tint = lerp(float3(0.68,0.82,1),float3(1,0.78,0.55),smoothstep(0.47,1,temp));
                return tint * power * (0.08 + magnitude*magnitude) * depth * fade * (core + glow);
            }

            float3 Galaxies(float3 d, float pixel)
            {
                // Only cells intersecting a thin spherical shell contain visible galaxies.
                const float scale = 5;
                float3 p = d*scale - 2.89;
                float3 r = RandomCell(int3(floor(p)));
                float3 delta = frac(p) - (0.22 + 0.56*r);
                if (dot(delta,delta) > 0.04) return 0;

                float3 center = d*scale - delta;
                float depth = (length(center)-scale)/0.025;
                float visibility = exp2(-depth*depth);
                if (visibility < 0.003) return 0;

                float3 n = normalize(center);
                float3 up = abs(n.y) < 0.99 ? float3(0,1,0) : float3(1,0,0);
                float3 axis = normalize(cross(n,up));
                float2 q = float2(dot(d,axis),dot(d,cross(n,axis)));
                float s,c;
                sincos(PI * frac(dot(r,float3(17,21,13))),s,c);
                float size = lerp(0.004,0.009,frac(r.x*13+r.y+0.8));
                q = mul(float2x2(c,-s,s,c),q)/size;
                float inclination = lerp(0.16,0.88,frac(6*r.y+12*r.z));
                float2 disc = float2(q.x,q.y/inclination);
                float radius = length(disc);
                float theta = atan2(disc.y,disc.x + 1e-7);
                float arms = cos(2*theta - 5*log(0.16 + radius));
                float contrast = saturate(size*inclination/(6*pixel)) * smoothstep(0.12,0.6,radius);
                float diskLight = exp2(-3.5*radius) * (1 + contrast*arms*0.85);
                float bulge = exp2(-10*length(float2(q.x,q.y*1.35)));
                float3 light = float3(0.075,0.096,0.13)*diskLight + float3(0.56,0.44,0.32)*bulge;
                return visibility * light * (1 - smoothstep(1.6,2.2,radius));
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float pixel = max(length(ddx(d)),length(ddy(d)));
                float3 stars = Stars(d,pixel,106,0.00033,0.34,11.38);
                stars += Stars(d,pixel,53,0.00046,0.89,11.38);
                stars += Stars(d,pixel,24,0.00062,1.83,11.38);
                stars += Stars(d,pixel,11,0.00085,2.35,0.77);
                float3 sky = float3(0.00030,0.00030,0.00060);
                sky += _Stars * stars + _Galaxies * Galaxies(d,pixel);
                return float4(_Exposure * sky,1);
            }
            ENDHLSL
        }
    }
}
