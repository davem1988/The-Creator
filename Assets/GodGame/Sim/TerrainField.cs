using System;
using System.Numerics;

namespace GodGame.Sim
{
    // Sample in 3D to avoid a map seam or special cases at the poles.
    internal sealed class TerrainField
    {
        readonly float[] lattice = new float[64*64*64];

        public TerrainField(int seed)
        {
            uint s = unchecked((uint)seed);
            for (int i = 0; i < lattice.Length; i++)
            {
                s = unchecked(s*1664525u + 1013904223u);
                lattice[i] = (s >> 8) / 8388608f - 1f;
            }
        }

        static float Smooth(float t) => t*t*(3 - 2*t);
        static float Mix(float a, float b, float t) => a + (b-a)*t;
        float Sample(int x, int y, int z) => lattice[(x&63) + ((y&63)<<6) + ((z&63)<<12)];

        float Noise(float x, float y, float z)
        {
            int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y), k = (int)MathF.Floor(z);
            float u = Smooth(x-i), v = Smooth(y-j), w = Smooth(z-k);
            float a = Mix(Sample(i,j,k), Sample(i+1,j,k), u);
            float b = Mix(Sample(i,j+1,k), Sample(i+1,j+1,k), u);
            float c = Mix(Sample(i,j,k+1), Sample(i+1,j,k+1), u);
            float d = Mix(Sample(i,j+1,k+1), Sample(i+1,j+1,k+1), u);
            return Mix(Mix(a,b,v), Mix(c,d,v), w);
        }

        public void Sample(Vector3 direction, out float height, out float moisture)
        {
            float x = direction.X*2.35f, y = direction.Y*2.35f, z = direction.Z*2.35f;
            float u = x + 0.42f*Noise(x+9,y,z);
            float v = y + 0.42f*Noise(x,y+9,z);
            float w = z + 0.42f*Noise(x,y,z+9);
            float continents = Noise(u,v,w) + 0.50f*Noise(v*2.1f,w*2.1f,u*2.1f);
            float foothills = Noise(4*u,4*v,4*w);
            float detail = Noise(9*u,9*v,9*w) + 0.55f*Noise(19*u,19*v,19*w)
                         + 0.28f*Noise(36*u,36*v,36*w);
            float ridge = 1 - MathF.Abs(Noise(3*u-7,3*v,3*w) + detail*0.26f);
            float belt = MathF.Max(0, Noise(u+21,v,w)*0.75f + 0.32f);
            float relief = belt * ridge*ridge*ridge * (0.80f + 0.36f*detail);
            height = 0.55f*continents + 0.17f*foothills + 0.10f*detail + relief - 0.15f;
            // Climate belts and large wet/dry provinces, not per-sample speckles.
            float lat = MathF.Abs(direction.Y);
            float equator = 1f - lat;
            float desertBelt = MathF.Exp(-MathF.Pow((lat - 0.38f) * 5.2f, 2f));
            float province = Noise(0.62f*u, 0.62f*v + 17f, 0.62f*w);
            moisture = 0.50f + 0.22f*equator - 0.28f*desertBelt + 0.20f*province;
        }
    }
}
