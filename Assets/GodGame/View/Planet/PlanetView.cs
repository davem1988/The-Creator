using GodGame.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;

namespace GodGame.View
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PlanetView : MonoBehaviour
    {
        [SerializeField] int seed = 2094;
        [SerializeField, Range(32, 512)] int resolution = 384;
        [SerializeField, Range(-0.6f, 0.6f)] float seaLevel;
        [SerializeField, Range(0.005f, 0.09f)] float relief = 0.040f;
        [SerializeField, Min(5)] float secondsPerDay = 150;

        public PlanetGrid Grid { get; private set; }
        public bool Paused { get; private set; }
        public float Radius => transform.lossyScale.x;
        public int Seed => seed;
        public float SeaLevel => seaLevel;
        public float WorldHealth => Grid != null ? Grid.WorldHealth(seaLevel) : 0f;

        public float SurfaceRadius(Vector3 localDirection)
        {
            if (Grid == null) Rebuild();
            if (Grid == null) return Radius;
            var d = localDirection.sqrMagnitude > 0.01f ? localDirection.normalized : Vector3.up;
            int i = Grid.Nearest(new System.Numerics.Vector3(d.x, d.y, d.z));
            float h = Grid.Elevation[i] - seaLevel;
            return Radius * (1f + Mathf.Max(0f, h) * relief);
        }
        Mesh surface;
        bool dirty;
        float lastLevel, lastRelief;
        float lifeClock;

        void OnEnable() => Rebuild();
        void OnValidate() => dirty = true;

        void Update()
        {
            bool playing = Application.IsPlaying(gameObject);
            var keys = Keyboard.current;
            if (playing && keys != null)
            {
                if (keys.spaceKey.wasPressedThisFrame) Paused = !Paused;
                if (keys.nKey.wasPressedThisFrame) SetSeed(unchecked(seed+1));
                if (keys.pKey.wasPressedThisFrame) SetSeed(unchecked(seed-1));
            }
            if (dirty) Rebuild();
            if (playing && !Paused)
            {
                transform.Rotate(Vector3.up, 360f * Time.deltaTime / secondsPerDay, Space.Self);
                if (Grid != null)
                {
                    Grid.TickLife(Time.deltaTime, seaLevel);
                    lifeClock += Time.deltaTime;
                    if (lifeClock >= 0.4f)
                    {
                        lifeClock = 0f;
                        RefreshLife();
                    }
                }
            }
        }

        public void SetSeed(int value)
        {
            seed = value;
            Rebuild();
        }

        public void TogglePause() => Paused = !Paused;

        public void Rebuild()
        {
            dirty = false;
            bool newGrid = Grid == null || Grid.Seed != seed || Grid.Resolution != resolution;
            if (!newGrid && surface && seaLevel == lastLevel && relief == lastRelief) return;
            if (newGrid)
            {
                Grid = new PlanetGrid(resolution, seed);
                Grid.SeedLife(seaLevel);
            }
            RefreshMesh();
        }

        public void RefreshMesh()
        {
            if (Grid == null) return;
            lastLevel = seaLevel;
            lastRelief = relief;
            if (!surface)
            {
                surface = new Mesh { name = "Planet surface", hideFlags = HideFlags.DontSave,
                                     indexFormat = IndexFormat.UInt32 };
                GetComponent<MeshFilter>().sharedMesh = surface;
            }

            int count = Grid.Directions.Length;
            bool topologyChanged = surface.vertexCount != count;
            if (topologyChanged) surface.Clear();
            var vertices = new Vector3[count];
            var data = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var d = Grid.Directions[i];
                float h = Grid.Elevation[i] - seaLevel;
                // Keep bathymetry for the water shader, flatten only the rendered ocean.
                vertices[i] = new Vector3(d.X, d.Y, d.Z) * (1f + Mathf.Max(0, h)*relief);
                data[i] = new Vector2(h, Grid.Moisture[i]);
            }
            surface.vertices = vertices;
            surface.uv = data;
            if (topologyChanged) surface.triangles = MakeTriangles(Grid);
            surface.RecalculateNormals();
            surface.RecalculateBounds();
            RefreshLife();
        }

        public void RefreshLife()
        {
            if (Grid == null || !surface) return;
            int count = Grid.Directions.Length;
            var life = new Vector2[count];
            for (int i = 0; i < count; i++)
                life[i] = new Vector2(Grid.Life[i], 0f);
            surface.uv2 = life;
        }

        public int Sculpt(Vector3 localDirection, float radius, float amount, SculptMode mode)
        {
            if (Grid == null) Rebuild();
            int touched = Grid.Sculpt(ToNumerics(localDirection), radius, amount, mode);
            if (touched > 0) RefreshMesh();
            return touched;
        }

        public int PaintMoisture(Vector3 localDirection, float radius, float delta)
        {
            if (Grid == null) Rebuild();
            int touched = Grid.PaintMoisture(ToNumerics(localDirection), radius, delta);
            if (touched > 0) RefreshMesh();
            return touched;
        }

        public byte[] CaptureSave()
        {
            if (Grid == null) Rebuild();
            return WorldSave.Capture(Grid, seaLevel).ToBytes();
        }

        public void ApplySave(byte[] bytes)
        {
            var save = WorldSave.FromBytes(bytes);
            seed = save.Seed;
            resolution = save.Resolution;
            seaLevel = save.SeaLevel;
            Grid = PlanetGrid.FromSaved(save.Resolution, save.Seed, save.Elevation, save.Moisture, save.Life);
            if (save.Life == null) Grid.SeedLife(seaLevel);
            RefreshMesh();
        }

        static System.Numerics.Vector3 ToNumerics(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        static int[] MakeTriangles(PlanetGrid grid)
        {
            int n = grid.Resolution;
            var indices = new int[36*n*n];
            int k = 0;
            for (int face = 0; face < 6; face++)
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = grid.At(face,i,j), b = grid.At(face,i+1,j);
                int c = grid.At(face,i,j+1), d = grid.At(face,i+1,j+1);
                indices[k++] = a; indices[k++] = b; indices[k++] = c;
                indices[k++] = b; indices[k++] = d; indices[k++] = c;
            }
            return indices;
        }

        void OnDisable()
        {
            if (!surface) return;
            var filter = GetComponent<MeshFilter>();
            if (filter && filter.sharedMesh == surface) filter.sharedMesh = null;
            if (Application.IsPlaying(gameObject)) Destroy(surface);
            else DestroyImmediate(surface);
            surface = null;
            Grid = null;
        }
    }
}
