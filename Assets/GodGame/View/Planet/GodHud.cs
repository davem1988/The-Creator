using GodGame.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GodGame.View
{
    // Overlay chrome inspired by a grand strategy table: thin gold frames, edge panels, circular tools.
    [DisallowMultipleComponent]
    public sealed class GodHud : MonoBehaviour
    {
        static readonly Color Ink = new Color(0.07f, 0.06f, 0.05f, 0.86f);
        static readonly Color InkSoft = new Color(0.10f, 0.09f, 0.07f, 0.72f);
        static readonly Color Gold = new Color(0.82f, 0.66f, 0.32f, 0.95f);
        static readonly Color GoldDim = new Color(0.55f, 0.43f, 0.22f, 0.9f);
        static readonly Color Ivory = new Color(0.95f, 0.90f, 0.78f, 1f);
        static readonly Color Mute = new Color(0.72f, 0.66f, 0.52f, 1f);
        static readonly Color Select = new Color(0.28f, 0.22f, 0.10f, 0.95f);

        GodTools tools;
        PlanetView planet;
        Font font;
        Sprite circle;
        Sprite ring;
        readonly System.Collections.Generic.List<RectTransform> blockers = new System.Collections.Generic.List<RectTransform>();
        readonly Image[] toolFill = new Image[6];
        readonly Text[] toolLabel = new Text[6];

        Text seedText, dayText, landText, pauseText;
        Text journalTitle, journalBody, hoverText, statusText, brushText, dialTitle, dialBody;
        Image pauseFill;
        float landTimer;
        int landPercent;

        public void Bind(GodTools owner, PlanetView world)
        {
            tools = owner;
            planet = world;
        }

        void Awake()
        {
            if (!tools) tools = GetComponent<GodTools>();
            if (!planet) planet = FindFirstObjectByType<PlanetView>();
            font = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Georgia", "Times New Roman", "Segoe UI" }, 16);
            circle = MakeDisc(64, Color.white, Color.clear, 0f);
            ring = MakeDisc(64, new Color(1,1,1,0.08f), Color.white, 0.11f);
            EnsureEventSystem();
            Build();
        }

        void Start()
        {
            if (tools != null) Refresh();
        }

        void Update()
        {
            if (!Application.IsPlaying(gameObject) || tools == null) return;
            landTimer -= Time.unscaledDeltaTime;
            if (landTimer <= 0f)
            {
                landTimer = 0.6f;
                landPercent = MeasureLand();
            }
            Refresh();
        }

        public bool Blocks(Vector2 screen)
        {
            for (int i = 0; i < blockers.Count; i++)
            {
                var rt = blockers[i];
                if (!rt) continue;
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                if (screen.x >= corners[0].x && screen.x <= corners[2].x
                    && screen.y >= corners[0].y && screen.y <= corners[1].y) return true;
            }
            return false;
        }

        void Refresh()
        {
            if (seedText) seedText.text = planet ? planet.Seed.ToString() : "—";
            if (dayText) dayText.text = planet && planet.Paused ? "Paused" : "Day cycle";
            if (landText) landText.text = landPercent + "%";
            if (pauseText) pauseText.text = planet && planet.Paused ? "Resume" : "Pause";
            if (pauseFill) pauseFill.color = planet && planet.Paused ? Select : InkSoft;
            if (journalTitle) journalTitle.text = tools.Tool.ToString().ToUpperInvariant();
            if (journalBody)
            {
                journalBody.text = tools.Tool == GodTool.Orbit
                    ? "Orbit the world. Drag with either mouse button. Scroll to draw closer."
                    : "Nudge the living world. Left mouse applies " + tools.Tool.ToString().ToLowerInvariant()
                      + ". Right mouse orbits. [ and ] change the brush.";
            }
            if (hoverText)
            {
                hoverText.text = tools.HasHover
                    ? Climate.Name(tools.HoverBiome) + "\nHeight  " + tools.HoverHeight.ToString("0.00")
                      + "\nMoisture  " + tools.HoverMoisture.ToString("0.00")
                    : "Point at the planet to read climate.";
            }
            if (statusText) statusText.text = tools.Status;
            if (brushText) brushText.text = "Brush  " + tools.BrushRadius.ToString("0.00");
            if (dialTitle) dialTitle.text = tools.Tool == GodTool.Orbit ? "ORBIT" : "SCULPT";
            if (dialBody) dialBody.text = planet ? "Seed " + planet.Seed : "";

            GodTool[] order = { GodTool.Raise, GodTool.Lower, GodTool.Smooth, GodTool.Wet, GodTool.Dry, GodTool.Orbit };
            for (int i = 0; i < order.Length; i++)
            {
                bool on = tools.Tool == order[i];
                if (toolFill[i]) toolFill[i].color = on ? Select : Ink;
                if (toolLabel[i]) toolLabel[i].color = on ? Gold : Ivory;
            }
        }

        int MeasureLand()
        {
            if (planet == null || planet.Grid == null) return 0;
            var grid = planet.Grid;
            int land = 0;
            for (int i = 0; i < grid.Elevation.Length; i += 17)
                if (grid.Elevation[i] >= planet.SeaLevel) land++;
            int samples = (grid.Elevation.Length + 16) / 17;
            return samples == 0 ? 0 : Mathf.RoundToInt(100f * land / samples);
        }

        void Build()
        {
            var canvasGo = new GameObject("Creator HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.GetComponent<RectTransform>();

            BuildTopBar(root);
            BuildJournal(root);
            BuildTools(root);
            BuildDial(root);
            BuildBrushChip(root);
        }

        void BuildTopBar(RectTransform root)
        {
            var bar = Panel(root, "Top Bar", Ink, GoldDim);
            Stretch(bar, 0, 1, 1, 1, 0, -78, 0, 0);
            blockers.Add(bar);

            Crest(bar, "Seed Crest", 28, -10, "SEED", out seedText);
            Crest(bar, "Land Crest", 148, -10, "LAND", out landText);
            Crest(bar, "Day Crest", 268, -10, "TIME", out dayText);

            var title = Label(bar, "Title", "THE CREATOR", 34, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(title.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, -220, -58, 220, -10);

            var subtitle = Label(bar, "Subtitle", "A world that lives without you", 14, Mute, TextAnchor.MiddleCenter, FontStyle.Italic);
            Stretch(subtitle.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, -220, -74, 220, -50);

            pauseFill = Pill(bar, "Pause", -248, -16, 100, 36, () => { if (planet) planet.TogglePause(); }, out pauseText);
            Pill(bar, "Save", -136, -16, 88, 36, () => tools.SaveWorld(), out _);
            Pill(bar, "Load", -40, -16, 88, 36, () => tools.LoadWorld(), out _);
        }

        void BuildJournal(RectTransform root)
        {
            var panel = Panel(root, "Journal", Ink, Gold);
            Pin(panel, 0, 1, 18, -96, 312, 292);
            blockers.Add(panel);

            var kicker = Label(panel, "Kicker", "JOURNAL", 13, Gold, TextAnchor.UpperLeft, FontStyle.Bold);
            Pin(kicker.rectTransform, 0, 1, 18, -16, 200, 22);

            journalTitle = Label(panel, "Tool Title", "RAISE", 26, Ivory, TextAnchor.UpperLeft, FontStyle.Bold);
            Pin(journalTitle.rectTransform, 0, 1, 18, -40, 270, 34);

            var path = Label(panel, "Path", "Divine work  ·  Slice of creation", 13, Mute, TextAnchor.UpperLeft, FontStyle.Italic);
            Pin(path.rectTransform, 0, 1, 18, -76, 276, 20);

            journalBody = Label(panel, "Body", "", 15, Ivory, TextAnchor.UpperLeft, FontStyle.Normal);
            journalBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            journalBody.verticalOverflow = VerticalWrapMode.Overflow;
            Pin(journalBody.rectTransform, 0, 1, 18, -104, 276, 78);

            hoverText = Label(panel, "Hover", "", 15, Gold, TextAnchor.UpperLeft, FontStyle.Normal);
            hoverText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Pin(hoverText.rectTransform, 0, 1, 18, -186, 276, 62);

            statusText = Label(panel, "Status", "", 13, Mute, TextAnchor.UpperLeft, FontStyle.Italic);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Pin(statusText.rectTransform, 0, 1, 18, -250, 276, 32);
        }

        void BuildTools(RectTransform root)
        {
            GodTool[] order = { GodTool.Raise, GodTool.Lower, GodTool.Smooth, GodTool.Wet, GodTool.Dry, GodTool.Orbit };
            string[] names = { "Raise", "Lower", "Smooth", "Wet", "Dry", "Orbit" };
            for (int i = 0; i < order.Length; i++)
            {
                int index = i;
                var button = ToolMedallion(root, names[i], i, () => tools.SetTool(order[index]));
                toolFill[i] = button.fill;
                toolLabel[i] = button.label;
                blockers.Add(button.root);
            }
        }

        void BuildDial(RectTransform root)
        {
            var dial = Panel(root, "World Dial", Ink, Gold);
            dial.GetComponent<Image>().sprite = circle;
            dial.GetComponent<Image>().type = Image.Type.Simple;
            Pin(dial, 1, 0, -28, 28, 168, 168);
            blockers.Add(dial);

            var rim = ImageGo(dial, "Rim", ring, Gold);
            Stretch(rim.rectTransform, 0, 0, 1, 1, 8, 8, -8, -8);

            dialTitle = Label(dial, "Dial Title", "SCULPT", 16, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(dialTitle.rectTransform, 0, 0.5f, 1, 0.5f, 16, 8, -16, 36);

            dialBody = Label(dial, "Dial Body", "", 13, Ivory, TextAnchor.MiddleCenter, FontStyle.Normal);
            Stretch(dialBody.rectTransform, 0, 0.5f, 1, 0.5f, 16, -28, -16, 4);

            var hint = Label(dial, "Dial Hint", "1-6 tools", 12, Mute, TextAnchor.MiddleCenter, FontStyle.Italic);
            Stretch(hint.rectTransform, 0, 0, 1, 0, 16, 28, -16, 50);
        }

        void BuildBrushChip(RectTransform root)
        {
            var chip = Panel(root, "Brush Chip", InkSoft, GoldDim);
            Pin(chip, 0.5f, 0, -110, 22, 220, 40);
            blockers.Add(chip);
            brushText = Label(chip, "Brush", "Brush  0.11", 15, Ivory, TextAnchor.MiddleCenter, FontStyle.Normal);
            Stretch(brushText.rectTransform, 0, 0, 1, 1, 8, 4, -8, -4);
        }

        (RectTransform root, Image fill, Text label) ToolMedallion(RectTransform parent, string name, int index, UnityEngine.Events.UnityAction click)
        {
            var go = new GameObject(name + " Tool", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(86, 86);
            rt.anchoredPosition = new Vector2(-28, -100 - index * 96);
            var fill = go.GetComponent<Image>();
            fill.sprite = circle;
            fill.color = Ink;
            var rim = ImageGo(rt, "Rim", ring, Gold);
            Stretch(rim.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var label = Label(rt, "Label", name, 13, Ivory, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform, 0, 0, 1, 1, 8, 8, -8, -8);
            var button = go.GetComponent<Button>();
            button.targetGraphic = fill;
            button.onClick.AddListener(click);
            return (rt, fill, label);
        }

        void Crest(RectTransform parent, string name, float x, float y, string caption, out Text value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(64, 64);
            rt.anchoredPosition = new Vector2(x, y);
            var img = go.GetComponent<Image>();
            img.sprite = circle;
            img.color = InkSoft;
            var rim = ImageGo(rt, "Rim", ring, Gold);
            Stretch(rim.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var cap = Label(rt, "Caption", caption, 10, Mute, TextAnchor.UpperCenter, FontStyle.Bold);
            Stretch(cap.rectTransform, 0, 1, 1, 1, 4, -22, -4, -6);
            value = Label(rt, "Value", "—", 14, Ivory, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(value.rectTransform, 0, 0, 1, 1, 4, 8, -4, -10);
        }

        Image Pill(RectTransform parent, string name, float x, float y, float w, float h, UnityEngine.Events.UnityAction click, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
            var img = go.GetComponent<Image>();
            img.color = InkSoft;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = GoldDim;
            outline.effectDistance = new Vector2(1.2f, -1.2f);
            label = Label(rt, "Label", name, 14, Ivory, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform, 0, 0, 1, 1, 4, 2, -4, -2);
            go.GetComponent<Button>().onClick.AddListener(click);
            return img;
        }

        RectTransform Panel(RectTransform parent, string name, Color fill, Color border)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = fill;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(1.6f, -1.6f);
            return rt;
        }

        Image ImageGo(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        Text Label(RectTransform parent, string name, string text, int size, Color color, TextAnchor align, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.fontStyle = style;
            label.text = text;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        static void Pin(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(ax, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void Pin(Component c, float ax, float ay, float x, float y, float w, float h) =>
            Pin(c.GetComponent<RectTransform>(), ax, ay, x, y, w, h);

        static void Stretch(RectTransform rt, float minX, float minY, float maxX, float maxY, float left, float bottom, float right, float top)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        static Sprite MakeDisc(int size, Color fill, Color rim, float rimWidth)
        {
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f - 1f;
            float inner = r * (1f - rimWidth);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - size * 0.5f;
                float dy = y + 0.5f - size * 0.5f;
                float d = Mathf.Sqrt(dx*dx + dy*dy);
                Color c = Color.clear;
                if (d <= r)
                {
                    float edge = Mathf.Clamp01(r - d);
                    c = d >= inner && rimWidth > 0f ? rim : fill;
                    c.a *= edge;
                }
                pixels[y * size + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>()) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }
    }
}
