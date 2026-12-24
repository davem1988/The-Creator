using System.IO;
using GodGame.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GodGame.View
{
    public enum GodTool : byte
    {
        Orbit,
        Raise,
        Lower,
        Smooth,
        Wet,
        Dry
    }

    [DisallowMultipleComponent]
    public sealed class GodTools : MonoBehaviour
    {
        [SerializeField] PlanetView planet;
        [SerializeField] OrbitCamera orbit;
        [SerializeField] Camera view;
        [SerializeField] GodHud hud;
        [SerializeField, Range(0.03f, 0.35f)] float brushRadius = 0.11f;
        [SerializeField, Range(0.05f, 1.5f)] float brushStrength = 0.55f;

        public GodTool Tool { get; private set; } = GodTool.Raise;
        public float BrushRadius => brushRadius;
        public string Status { get; private set; } = "Bestow the raise. Shape the living world.";
        public bool HasHover { get; private set; }
        public Biome HoverBiome { get; private set; }
        public float HoverHeight { get; private set; }
        public float HoverMoisture { get; private set; }
        public float HoverLife { get; private set; }

        string SavePath => Path.Combine(Application.persistentDataPath, "creator-world.sav");

        void Awake()
        {
            if (!planet) planet = FindFirstObjectByType<PlanetView>();
            if (!orbit) orbit = FindFirstObjectByType<OrbitCamera>();
            if (!view) view = Camera.main;
            if (!hud) hud = GetComponent<GodHud>();
            if (!hud) hud = gameObject.AddComponent<GodHud>();
            hud.Bind(this, planet);
            ApplyOrbitMode();
        }

        void Update()
        {
            if (!Application.IsPlaying(gameObject) || planet == null || planet.Grid == null) return;
            ReadHotkeys();
            UpdateHover();
            ApplyOrbitMode();
            if (Tool == GodTool.Orbit) return;
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) return;
            if (PointerOverHud(mouse.position.ReadValue())) return;
            if (!TryHit(mouse.position.ReadValue(), out var direction)) return;
            float step = brushStrength * Time.unscaledDeltaTime;
            if (Tool == GodTool.Wet) planet.PaintMoisture(direction, brushRadius, step);
            else if (Tool == GodTool.Dry) planet.PaintMoisture(direction, brushRadius, -step);
            else planet.Sculpt(direction, brushRadius, step, ModeOf(Tool));
        }

        public void SetTool(GodTool tool)
        {
            Tool = tool;
            ApplyOrbitMode();
            Status = tool == GodTool.Orbit
                ? "Orbit the heavens. Drag with either hand."
                : tool + " ready. Left hand shapes, right hand orbits.";
        }

        public bool SaveWorld()
        {
            try
            {
                File.WriteAllBytes(SavePath, planet.CaptureSave());
                Status = "Saved world to " + SavePath;
                return true;
            }
            catch (System.Exception ex)
            {
                Status = "Save failed: " + ex.Message;
                return false;
            }
        }

        public bool LoadWorld()
        {
            try
            {
                if (!File.Exists(SavePath))
                {
                    Status = "No save found yet. Press F5 to write one.";
                    return false;
                }
                planet.ApplySave(File.ReadAllBytes(SavePath));
                Status = "Loaded seed " + planet.Seed + " from disk.";
                return true;
            }
            catch (System.Exception ex)
            {
                Status = "Load failed: " + ex.Message;
                return false;
            }
        }

        void ReadHotkeys()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) SetTool(GodTool.Raise);
            if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) SetTool(GodTool.Lower);
            if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) SetTool(GodTool.Smooth);
            if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) SetTool(GodTool.Wet);
            if (keys.digit5Key.wasPressedThisFrame || keys.numpad5Key.wasPressedThisFrame) SetTool(GodTool.Dry);
            if (keys.digit6Key.wasPressedThisFrame || keys.numpad6Key.wasPressedThisFrame) SetTool(GodTool.Orbit);
            if (keys.leftBracketKey.wasPressedThisFrame) brushRadius = Mathf.Max(0.03f, brushRadius - 0.015f);
            if (keys.rightBracketKey.wasPressedThisFrame) brushRadius = Mathf.Min(0.35f, brushRadius + 0.015f);
            if (keys.f5Key.wasPressedThisFrame) SaveWorld();
            if (keys.f9Key.wasPressedThisFrame) LoadWorld();
        }

        void UpdateHover()
        {
            HasHover = false;
            var mouse = Mouse.current;
            if (mouse == null || view == null) return;
            if (!TryHit(mouse.position.ReadValue(), out var direction)) return;
            var grid = planet.Grid;
            int i = grid.Nearest(new System.Numerics.Vector3(direction.x, direction.y, direction.z));
            HasHover = true;
            HoverHeight = grid.Elevation[i] - planet.SeaLevel;
            HoverMoisture = grid.Moisture[i];
            HoverLife = grid.Life[i];
            HoverBiome = grid.BiomeAt(i, planet.SeaLevel);
        }

        bool TryHit(Vector2 screen, out Vector3 localDirection)
        {
            localDirection = Vector3.up;
            if (view == null || planet == null) return false;
            var ray = view.ScreenPointToRay(screen);
            var origin = planet.transform.position;
            float radius = planet.Radius * 1.045f;
            Vector3 oc = ray.origin - origin;
            float b = Vector3.Dot(oc, ray.direction);
            float c = Vector3.Dot(oc, oc) - radius * radius;
            float disc = b * b - c;
            if (disc < 0f) return false;
            float t = -b - Mathf.Sqrt(disc);
            if (t < 0f) t = -b + Mathf.Sqrt(disc);
            if (t < 0f) return false;
            var world = ray.origin + ray.direction * t;
            localDirection = planet.transform.InverseTransformDirection(world - origin).normalized;
            float ground = planet.SurfaceRadius(localDirection);
            c = Vector3.Dot(oc, oc) - ground * ground;
            disc = b * b - c;
            if (disc >= 0f)
            {
                t = -b - Mathf.Sqrt(disc);
                if (t < 0f) t = -b + Mathf.Sqrt(disc);
                if (t >= 0f)
                {
                    world = ray.origin + ray.direction * t;
                    localDirection = planet.transform.InverseTransformDirection(world - origin).normalized;
                }
            }
            return true;
        }

        void ApplyOrbitMode()
        {
            if (orbit) orbit.LeftDragOrbits = Tool == GodTool.Orbit;
        }

        static SculptMode ModeOf(GodTool tool)
        {
            if (tool == GodTool.Lower) return SculptMode.Lower;
            if (tool == GodTool.Smooth) return SculptMode.Smooth;
            return SculptMode.Raise;
        }

        bool PointerOverHud(Vector2 screen) => hud && hud.Blocks(screen);
    }
}
