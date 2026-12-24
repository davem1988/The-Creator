using GodGame.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GodGame.View
{
    // Celestial Throne overlay: midnight sapphire panels, gilt frames, ivory type, ability slots.
    [DisallowMultipleComponent]
    public sealed class GodHud : MonoBehaviour
    {
        static readonly Color Midnight = Hex(0x0B1033, 0.92f);
        static readonly Color Sapphire = Hex(0x16255E, 0.94f);
        static readonly Color Muted = Hex(0x1A2150, 0.94f);
        static readonly Color Royal = Hex(0x4B2E8F, 0.96f);
        static readonly Color Ivory = Hex(0xF7F1E1);
        static readonly Color Pearl = Hex(0xECE9F4);
        static readonly Color MuteText = Hex(0xB9B7D6);
        static readonly Color Gold = Hex(0xE3B54A);
        static readonly Color Gilt = Hex(0xB8893A);
        static readonly Color Faith = Hex(0xF6D98A);
        static readonly Color Blessing = Hex(0x5FC48E);
        static readonly Color Mana = Hex(0x5AA9FF);
        static readonly Color PrimaryInk = Hex(0x1A1240);

        GodTools tools;
        PlanetView planet;
        Font display;
        Font sans;
        Sprite round;
        Sprite arch;
        Sprite circle;
        Sprite ring;
        readonly System.Collections.Generic.List<RectTransform> blockers = new System.Collections.Generic.List<RectTransform>();
        readonly Image[] slotFill = new Image[6];
        readonly Image[] slotRim = new Image[6];
        readonly Text[] slotLabel = new Text[6];

        Text seedValue, landValue, lifeValue, dayValue, pauseLabel;
        Text questTitle, questBody, hoverText, toastText, dialTitle, dialBody;
        Image pauseFill, toastPanel;
        float landTimer, toastUntil;
        int landPercent;
        string lastStatus;

        public void Bind(GodTools owner, PlanetView world)
        {
            tools = owner;
            planet = world;
        }

        void Awake()
        {
            if (!tools) tools = GetComponent<GodTools>();
            if (!planet) planet = FindFirstObjectByType<PlanetView>();
            display = Font.CreateDynamicFontFromOSFont(new[] { "Cinzel", "Cormorant Garamond", "Palatino Linotype", "Georgia" }, 20);
            sans = Font.CreateDynamicFontFromOSFont(new[] { "Source Sans 3", "Segoe UI", "Arial" }, 16);
            round = MakeRounded(64, 12);
            arch = MakeArch(64, 80);
            circle = MakeDisc(64, Color.white, Color.clear, 0f);
            ring = MakeDisc(64, new Color(1, 1, 1, 0.06f), Color.white, 0.10f);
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
            if (seedValue) seedValue.text = planet ? planet.Seed.ToString() : "—";
            if (landValue) landValue.text = landPercent + "%";
            if (lifeValue) lifeValue.text = planet ? Mathf.RoundToInt(planet.WorldHealth * 100f) + "%" : "—";
            if (dayValue) dayValue.text = planet && planet.Paused ? "Paused" : "Turning";
            if (pauseLabel) pauseLabel.text = planet && planet.Paused ? "RESUME" : "PAUSE";
            if (pauseFill) pauseFill.color = planet && planet.Paused ? Royal : Muted;
            if (questTitle) questTitle.text = tools.Tool.ToString().ToUpperInvariant();
            if (questBody)
            {
                var orbit = FindFirstObjectByType<OrbitCamera>();
                if (orbit && orbit.SurfaceMode)
                    questBody.text = orbit.TopDown
                        ? "Top-down over the land. WASD pans the region. T returns to the walking view. Scroll out to leave the surface."
                        : "Walking the land. WASD moves, right hand looks, T takes the top-down view. Scroll changes height.";
                else questBody.text = tools.Tool == GodTool.Orbit
                    ? "Orbit the living world. Drag to turn the heavens. Scroll in until you stand on the land."
                    : "Nudge, do not puppet. Left hand applies " + tools.Tool.ToString().ToLowerInvariant()
                      + ". Right hand orbits. [ and ] widen or narrow the brush.";
            }
            if (hoverText)
            {
                hoverText.text = tools.HasHover
                    ? Climate.Name(tools.HoverBiome) + "   ·   height " + tools.HoverHeight.ToString("0.00")
                      + "   ·   moisture " + tools.HoverMoisture.ToString("0.00")
                      + "   ·   life " + tools.HoverLife.ToString("0.00")
                    : "Point toward the world to read its climate.";
            }
            if (dialTitle) dialTitle.text = tools.Tool == GodTool.Orbit ? "ORBIT" : "WORLD";
            if (dialBody) dialBody.text = planet ? "Seed " + planet.Seed : "";

            if (tools.Status != lastStatus)
            {
                lastStatus = tools.Status;
                toastUntil = Time.unscaledTime + 3.2f;
                if (toastText) toastText.text = lastStatus;
            }
            bool showToast = Time.unscaledTime < toastUntil;
            if (toastPanel) toastPanel.gameObject.SetActive(showToast);

            GodTool[] order = { GodTool.Raise, GodTool.Lower, GodTool.Smooth, GodTool.Wet, GodTool.Dry, GodTool.Orbit };
            for (int i = 0; i < order.Length; i++)
            {
                bool on = tools.Tool == order[i];
                if (slotFill[i]) slotFill[i].color = on ? Royal : Midnight;
                if (slotRim[i]) slotRim[i].color = on ? Faith : Gilt;
                if (slotLabel[i]) slotLabel[i].color = on ? Faith : Ivory;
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

            BuildResources(root);
            BuildObjectives(root);
            BuildAbilityBar(root);
            BuildMinimap(root);
            BuildToast(root);
        }

        void BuildResources(RectTransform root)
        {
            var row = new GameObject("Resource Row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(root, false);
            Stretch(row, 0, 1, 1, 1, 24, -78, -24, -16);
            blockers.Add(row);

            ResourceCounter(row, "Seed Counter", 0, "✦", "SEED", Gold, out seedValue);
            ResourceCounter(row, "Land Counter", 168, "☀", "LAND", Mana, out landValue);
            ResourceCounter(row, "Life Counter", 336, "❧", "LIFE", Blessing, out lifeValue);
            ResourceCounter(row, "Day Counter", 504, "✦", "DAY", Faith, out dayValue);

            var title = Display(root, "Title", "THE CREATOR", 28, Gold, TextAnchor.MiddleCenter);
            Pin(title.rectTransform, 0.5f, 1, 0, -18, 420, 36);
            var subtitle = Body(root, "Subtitle", "A world that lives without you", 14, MuteText, TextAnchor.MiddleCenter);
            Pin(subtitle.rectTransform, 0.5f, 1, 0, -50, 420, 20);

            pauseFill = ActionButton(root, "Pause", false, -280, -20, 108, 40, () => { if (planet) planet.TogglePause(); }, out pauseLabel);
            ActionButton(root, "LOAD", false, -160, -20, 100, 40, () => tools.LoadWorld(), out _);
            ActionButton(root, "SAVE WORLD", true, -24, -20, 148, 40, () => tools.SaveWorld(), out _);
        }

        void BuildObjectives(RectTransform root)
        {
            var panel = Frame(root, "Divine Objectives", Sapphire);
            Pin(panel, 0, 1, 24, -100, 340, 268);
            blockers.Add(panel);
            CornerStars(panel);

            var kicker = Display(panel, "Kicker", "DIVINE OBJECTIVES", 16, Gold, TextAnchor.UpperCenter);
            Pin(kicker.rectTransform, 0.5f, 1, 0, -16, 300, 24);

            questTitle = Display(panel, "Tool Title", "RAISE", 28, Ivory, TextAnchor.UpperLeft);
            Pin(questTitle.rectTransform, 0, 1, 20, -52, 300, 34);

            questBody = Body(panel, "Body", "", 15, Pearl, TextAnchor.UpperLeft);
            questBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            questBody.verticalOverflow = VerticalWrapMode.Overflow;
            Pin(questBody.rectTransform, 0, 1, 20, -92, 300, 78);

            var rule = ImageGo(panel, "Rule", null, Gilt);
            Pin(rule.rectTransform, 0, 1, 20, -176, 300, 1);

            hoverText = Body(panel, "Hover", "", 14, Faith, TextAnchor.UpperLeft);
            hoverText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Pin(hoverText.rectTransform, 0, 1, 20, -188, 300, 56);
        }

        void BuildAbilityBar(RectTransform root)
        {
            GodTool[] order = { GodTool.Raise, GodTool.Lower, GodTool.Smooth, GodTool.Wet, GodTool.Dry, GodTool.Orbit };
            string[] names = { "RAISE", "LOWER", "SMOOTH", "WET", "DRY", "ORBIT" };
            string[] glyphs = { "▲", "▼", "◌", "◆", "◇", "☀" };
            float start = -((order.Length * 76) - 12) * 0.5f;
            for (int i = 0; i < order.Length; i++)
            {
                int index = i;
                var slot = AbilitySlot(root, names[i], glyphs[i], start + i * 76, () => tools.SetTool(order[index]));
                slotFill[i] = slot.fill;
                slotRim[i] = slot.rim;
                slotLabel[i] = slot.label;
                blockers.Add(slot.root);
            }
        }

        void BuildMinimap(RectTransform root)
        {
            var dial = Frame(root, "Minimap", Midnight);
            dial.GetComponent<Image>().sprite = circle;
            dial.GetComponent<Image>().type = Image.Type.Simple;
            dial.GetComponent<Image>().color = Hex(0x2A1860, 0.92f);
            Pin(dial, 1, 0, -28, 28, 168, 168);
            blockers.Add(dial);

            var rim = ImageGo(dial, "Rim", ring, Gold);
            Stretch(rim.rectTransform, 0, 0, 1, 1, 4, 4, -4, -4);

            dialTitle = Display(dial, "Dial Title", "WORLD", 16, Gold, TextAnchor.MiddleCenter);
            Stretch(dialTitle.rectTransform, 0, 0.5f, 1, 0.5f, 16, 10, -16, 38);

            dialBody = Body(dial, "Dial Body", "", 14, Ivory, TextAnchor.MiddleCenter);
            Stretch(dialBody.rectTransform, 0, 0.5f, 1, 0.5f, 16, -22, -16, 6);

            var hint = Body(dial, "Dial Hint", "1–6 tools", 12, MuteText, TextAnchor.MiddleCenter);
            Stretch(hint.rectTransform, 0, 0, 1, 0, 16, 28, -16, 50);
        }

        void BuildToast(RectTransform root)
        {
            toastPanel = Frame(root, "Toast", Sapphire).GetComponent<Image>();
            var rt = toastPanel.rectTransform;
            Pin(rt, 1, 1, -24, -100, 340, 72);
            blockers.Add(rt);
            var mark = Display(rt, "Mark", "✦", 16, Faith, TextAnchor.MiddleLeft);
            Pin(mark.rectTransform, 0, 0.5f, 16, 0, 24, 24);
            toastText = Body(rt, "Toast Text", "", 14, Ivory, TextAnchor.MiddleLeft);
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Pin(toastText.rectTransform, 0, 0.5f, 44, 0, 280, 52);
            toastPanel.gameObject.SetActive(false);
        }

        void ResourceCounter(RectTransform parent, string name, float x, string glyph, string caption, Color accent, out Text value)
        {
            var panel = Frame(parent, name, Muted);
            Pin(panel, 0, 0.5f, x, 0, 156, 48);
            var icon = ImageGo(panel, "Icon", circle, Sapphire);
            Pin(icon.rectTransform, 0, 0.5f, 8, 0, 32, 32);
            var rim = ImageGo(icon.rectTransform, "Rim", ring, Gilt);
            Stretch(rim.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var mark = Display(icon.rectTransform, "Glyph", glyph, 14, accent, TextAnchor.MiddleCenter);
            Stretch(mark.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0);
            var cap = Body(panel, "Caption", caption, 11, MuteText, TextAnchor.UpperLeft);
            Pin(cap.rectTransform, 0, 1, 48, -6, 100, 16);
            value = Body(panel, "Value", "—", 16, Ivory, TextAnchor.LowerLeft);
            Pin(value.rectTransform, 0, 0, 48, 6, 100, 20);
        }

        (RectTransform root, Image fill, Image rim, Text label) AbilitySlot(RectTransform parent, string name, string glyph, float x, UnityEngine.Events.UnityAction click)
        {
            var go = new GameObject(name + " Slot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(64, 80);
            rt.anchoredPosition = new Vector2(x + 32, 24);
            var fill = go.GetComponent<Image>();
            fill.sprite = arch;
            fill.type = Image.Type.Simple;
            fill.color = Midnight;
            var rim = ImageGo(rt, "Rim", arch, Gilt);
            Stretch(rim.rectTransform, 0, 0, 1, 1, -2, -2, 2, 2);
            rim.transform.SetAsFirstSibling();
            var mark = Display(rt, "Glyph", glyph, 18, Faith, TextAnchor.MiddleCenter);
            Stretch(mark.rectTransform, 0, 0.35f, 1, 1, 4, 0, -4, -8);
            var label = Display(rt, "Label", name, 11, Ivory, TextAnchor.LowerCenter);
            Stretch(label.rectTransform, 0, 0, 1, 0.38f, 2, 6, -2, 0);
            var button = go.GetComponent<Button>();
            button.targetGraphic = fill;
            button.onClick.AddListener(click);
            return (rt, fill, rim, label);
        }

        Image ActionButton(RectTransform parent, string name, bool primary, float x, float y, float w, float h, UnityEngine.Events.UnityAction click, out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, y);
            var img = go.GetComponent<Image>();
            img.sprite = round;
            img.type = Image.Type.Sliced;
            img.color = primary ? Gold : Royal;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = primary ? Faith : Gilt;
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            label = Display(rt, "Label", name == "Pause" ? "PAUSE" : name, 13, primary ? PrimaryInk : Ivory, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform, 0, 0, 1, 1, 6, 2, -6, -2);
            go.GetComponent<Button>().onClick.AddListener(click);
            blockers.Add(rt);
            return img;
        }

        RectTransform Frame(RectTransform parent, string name, Color fill)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = round;
            img.type = Image.Type.Sliced;
            img.color = fill;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Gilt;
            outline.effectDistance = new Vector2(2f, -2f);
            return rt;
        }

        void CornerStars(RectTransform panel)
        {
            string[] corners = { "✦", "✦", "✦", "✦" };
            Vector2[] anchors = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) };
            Vector2[] pos = { new Vector2(10, -8), new Vector2(-10, -8), new Vector2(10, 8), new Vector2(-10, 8) };
            for (int i = 0; i < 4; i++)
            {
                var star = Display(panel, "Corner " + i, corners[i], 12, Gold, TextAnchor.MiddleCenter);
                var rt = star.rectTransform;
                rt.anchorMin = rt.anchorMax = anchors[i];
                rt.pivot = anchors[i];
                rt.anchoredPosition = pos[i];
                rt.sizeDelta = new Vector2(16, 16);
            }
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
            if (sprite == round) img.type = Image.Type.Sliced;
            return img;
        }

        Text Display(RectTransform parent, string name, string text, int size, Color color, TextAnchor align) =>
            Label(parent, name, text, size, color, align, display, FontStyle.Bold);

        Text Body(RectTransform parent, string name, string text, int size, Color color, TextAnchor align) =>
            Label(parent, name, text, size, color, align, sans, FontStyle.Normal);

        Text Label(RectTransform parent, string name, string text, int size, Color color, TextAnchor align, Font face, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            var label = go.GetComponent<Text>();
            label.font = face ? face : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

        static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Min(x, size - 1 - x);
                float dy = Mathf.Min(y, size - 1 - y);
                float a = 1f;
                if (dx < radius && dy < radius)
                {
                    float cx = radius - dx, cy = radius - dy;
                    a = Mathf.Clamp01(radius - Mathf.Sqrt(cx * cx + cy * cy) + 0.5f);
                }
                pixels[y * size + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect, border);
        }

        static Sprite MakeArch(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.ARGB32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w * h];
            float r = w * 0.5f - 1f;
            float archY = h - r - 1f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = x + 0.5f - w * 0.5f;
                float a;
                if (y >= archY)
                {
                    float dy = y + 0.5f - archY;
                    a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                }
                else
                {
                    float edge = Mathf.Min(x + 0.5f, w - 0.5f - x);
                    a = Mathf.Clamp01(edge);
                    if (y < 2) a *= Mathf.Clamp01(y + 0.5f);
                }
                pixels[y * w + x] = new Color(1, 1, 1, a);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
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
                float d = Mathf.Sqrt(dx * dx + dy * dy);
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
