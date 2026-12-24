using System;
using System.IO;

namespace GodGame.Sim
{
    // Compact binary snapshot of seed, sea level, terrain, and life.
    public sealed class WorldSave
    {
        public const int Version = 2;
        const uint Magic = 0x57444F47; // GODW

        public int Seed;
        public int Resolution;
        public float SeaLevel;
        public float[] Elevation;
        public float[] Moisture;
        public float[] Life;

        public static WorldSave Capture(PlanetGrid grid, float seaLevel)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            return new WorldSave
            {
                Seed = grid.Seed,
                Resolution = grid.Resolution,
                SeaLevel = seaLevel,
                Elevation = (float[])grid.Elevation.Clone(),
                Moisture = (float[])grid.Moisture.Clone(),
                Life = (float[])grid.Life.Clone()
            };
        }

        public byte[] ToBytes()
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(Seed);
                writer.Write(Resolution);
                writer.Write(SeaLevel);
                writer.Write(Elevation.Length);
                for (int i = 0; i < Elevation.Length; i++) writer.Write(Elevation[i]);
                for (int i = 0; i < Moisture.Length; i++) writer.Write(Moisture[i]);
                for (int i = 0; i < Life.Length; i++) writer.Write(Life[i]);
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static WorldSave FromBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 24) throw new InvalidDataException("Save is empty.");
            using (var stream = new MemoryStream(bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != Magic) throw new InvalidDataException("Not a Creator world save.");
                int version = reader.ReadInt32();
                if (version != 1 && version != Version) throw new InvalidDataException("Unsupported save version.");
                var save = new WorldSave
                {
                    Seed = reader.ReadInt32(),
                    Resolution = reader.ReadInt32(),
                    SeaLevel = reader.ReadSingle()
                };
                int count = reader.ReadInt32();
                if (count < 8 || count > 6 * 512 * 512 + 2) throw new InvalidDataException("Bad sample count.");
                save.Elevation = new float[count];
                save.Moisture = new float[count];
                for (int i = 0; i < count; i++) save.Elevation[i] = reader.ReadSingle();
                for (int i = 0; i < count; i++) save.Moisture[i] = reader.ReadSingle();
                if (version >= 2)
                {
                    save.Life = new float[count];
                    for (int i = 0; i < count; i++) save.Life[i] = reader.ReadSingle();
                }
                return save;
            }
        }
    }
}
