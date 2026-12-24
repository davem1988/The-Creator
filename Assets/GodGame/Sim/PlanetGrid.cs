using System;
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

        public PlanetGrid(int resolution, int seed)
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
            var field = new TerrainField(seed);
            Parallel.For(0, count, k => field.Sample(Directions[k], out Elevation[k], out Moisture[k]));
        }

        public int At(int face, int i, int j)
        {
            Coordinates(face, i, j, out int x, out int y, out int z);
            return Index(x, y, z);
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
