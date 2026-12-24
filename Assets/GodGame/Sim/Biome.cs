using System;

namespace GodGame.Sim
{
    public enum Biome : byte
    {
        Ocean,
        Coast,
        Desert,
        Grassland,
        Forest,
        Highland,
        Mountain,
        Snow,
        Ice
    }

    // Climate follows height, moisture, and latitude. Paint tools nudge moisture.
    public static class Climate
    {
        public static Biome Classify(float elevation, float moisture, float latitude, float seaLevel)
        {
            float height = elevation - seaLevel;
            float polar = Math.Abs(latitude);
            if (height < -0.04f) return Biome.Ocean;
            if (height < 0.02f) return polar > 0.82f ? Biome.Ice : Biome.Coast;
            if (polar > 0.88f || height > 0.78f) return Biome.Snow;
            if (height > 0.48f) return Biome.Mountain;
            if (height > 0.28f) return Biome.Highland;
            if (moisture < 0.34f) return Biome.Desert;
            if (moisture > 0.62f) return Biome.Forest;
            return Biome.Grassland;
        }

        public static string Name(Biome biome)
        {
            switch (biome)
            {
                case Biome.Ocean: return "Ocean";
                case Biome.Coast: return "Coast";
                case Biome.Desert: return "Desert";
                case Biome.Grassland: return "Grassland";
                case Biome.Forest: return "Forest";
                case Biome.Highland: return "Highland";
                case Biome.Mountain: return "Mountain";
                case Biome.Snow: return "Snow";
                case Biome.Ice: return "Ice";
                default: return biome.ToString();
            }
        }
    }
}
