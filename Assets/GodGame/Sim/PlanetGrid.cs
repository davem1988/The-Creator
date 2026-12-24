using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace GodGame.Sim
{
    // A sample on an edge or corner belongs to every adjoining face.
    public sealed class PlanetGrid
    {
        public int Resolution { get; }
        public int Seed { get; }
        public Vector3[] Directions { get; }
        public float[] Elevation { get; }
        public float[] Moisture { get; }
        public int[][] Neighbors { get; }

        public PlanetGrid(int resolution, int seed) : this(resolution, seed, true, null, null) {}

        public static PlanetGrid FromSaved(int resolution, int seed, float[] elevation, float[] moisture)
        {
            return new PlanetGrid(resolution, seed, false, elevation, moisture);
        }

        PlanetGrid(int resolution, int seed, bool generate, float[] elevation, float[] moisture)
        {
            if (resolution < 2 || resolution > 512) throw new ArgumentOutOfRangeException(nameof(resolution));
            Resolution = resolution;
            Seed = seed;
            int count = 6 * resolution * resolution + 2;
            Directions = new Vector3[count];
            Elevation = new float[count];
            Moisture = new float[count];
            int n = resolution;
            for (int face = 0; face < 6; face++)
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                Coordinates(face, i, j, out int x, out int y, out int z);
                Directions[Index(x, y, z)] = Vector3.Normalize(new Vector3(2*x-n, 2*y-n, 2*z-n));
            }
            if (generate)
            {
                var field = new TerrainField(seed);
                Parallel.For(0, count, k => field.Sample(Directions[k], out Elevation[k], out Moisture[k]));
            }
            else
            {
                if (elevation == null || moisture == null || elevation.Length != count || moisture.Length != count)
                    throw new ArgumentException("Saved terrain does not match this resolution.");
                Array.Copy(elevation, Elevation, count);
                Array.Copy(moisture, Moisture, count);
            }
            Neighbors = BuildNeighbors();
        }

        public int At(int face, int i, int j)
        {
            Coordinates(face, i, j, out int x, out int y, out int z);
            return Index(x, y, z);
        }

        public int Nearest(Vector3 direction)
        {
            direction = Vector3.Normalize(direction);
            int best = 0;
            float bestDot = -2f;
            for (int i = 0; i < Directions.Length; i++)
            {
                float d = Vector3.Dot(Directions[i], direction);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            return best;
        }

        public Biome BiomeAt(int index, float seaLevel)
        {
            return Climate.Classify(Elevation[index], Moisture[index], Directions[index].Y, seaLevel);
        }

        // Raise, lower, or relax height along each sample's outward normal.
        public int Sculpt(Vector3 direction, float radius, float amount, SculptMode mode)
        {
            direction = Vector3.Normalize(direction);
            float radiusSq = radius * radius;
            int touched = 0;
            if (mode == SculptMode.Smooth)
            {
                var next = (float[])Elevation.Clone();
                for (int i = 0; i < Directions.Length; i++)
                {
                    float w = Weight(Directions[i], direction, radius, radiusSq);
                    if (w <= 0f) continue;
                    float avg = Elevation[i];
                    int[] near = Neighbors[i];
                    for (int n = 0; n < near.Length; n++) avg += Elevation[near[n]];
                    avg /= near.Length + 1;
                    next[i] = Elevation[i] + (avg - Elevation[i]) * Math.Min(1f, amount * w);
                    touched++;
                }
                Array.Copy(next, Elevation, Elevation.Length);
                return touched;
            }

            float sign = mode == SculptMode.Lower ? -1f : 1f;
            for (int i = 0; i < Directions.Length; i++)
            {
                float w = Weight(Directions[i], direction, radius, radiusSq);
                if (w <= 0f) continue;
                Elevation[i] = Clamp(Elevation[i] + sign * amount * w, -1.6f, 1.8f);
                touched++;
            }
            return touched;
        }

        public int PaintMoisture(Vector3 direction, float radius, float delta)
        {
            direction = Vector3.Normalize(direction);
            float radiusSq = radius * radius;
            int touched = 0;
            for (int i = 0; i < Directions.Length; i++)
            {
                float w = Weight(Directions[i], direction, radius, radiusSq);
                if (w <= 0f) continue;
                Moisture[i] = Clamp(Moisture[i] + delta * w, 0f, 1f);
                touched++;
            }
            return touched;
        }

        static float Weight(Vector3 sample, Vector3 center, float radius, float radiusSq)
        {
            float chord = (sample - center).LengthSquared();
            if (chord >= radiusSq) return 0f;
            float t = 1f - (float)Math.Sqrt(chord) / radius;
            return t * t * (3f - 2f * t);
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;

        int[][] BuildNeighbors()
        {
            int count = Directions.Length;
            var sets = new HashSet<int>[count];
            for (int i = 0; i < count; i++) sets[i] = new HashSet<int>();
            int n = Resolution;
            for (int face = 0; face < 6; face++)
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = At(face, i, j), b = At(face, i+1, j);
                int c = At(face, i, j+1), d = At(face, i+1, j+1);
                Link(sets, a, b); Link(sets, b, c); Link(sets, c, a);
                Link(sets, b, d); Link(sets, d, c); Link(sets, c, b);
            }
            var neighbors = new int[count][];
            for (int i = 0; i < count; i++)
            {
                neighbors[i] = new int[sets[i].Count];
                sets[i].CopyTo(neighbors[i]);
            }
            return neighbors;
        }

        static void Link(HashSet<int>[] sets, int a, int b)
        {
            if (a == b) return;
            sets[a].Add(b);
            sets[b].Add(a);
        }

        // Local U cross V always points outwards.
        void Coordinates(int face, int i, int j, out int x, out int y, out int z)
        {
            int n = Resolution;
            switch (face)
            {
                case 0: x = i; y = j; z = n; break;
                case 1: x = n-i; y = j; z = 0; break;
                case 2: x = n; y = j; z = n-i; break;
                case 3: x = 0; y = j; z = i; break;
                case 4: x = i; y = n; z = n-j; break;
                case 5: x = i; y = 0; z = j; break;
                default: throw new ArgumentOutOfRangeException(nameof(face));
            }
        }

        // Store both full Z faces, then the Y strips, then the remaining X interiors.
        int Index(int x, int y, int z)
        {
            int n = Resolution, full = n + 1, inner = n - 1;
            if (z == 0 || z == n)
                return (z == 0 ? 0 : full*full) + y*full + x;
            int start = 2*full*full;
            if (y == 0 || y == n)
                return start + (y == 0 ? 0 : full*inner) + (z-1)*full + x;
            return start + 2*full*inner + (x == 0 ? 0 : inner*inner) + (z-1)*inner + y-1;
        }
    }
}
