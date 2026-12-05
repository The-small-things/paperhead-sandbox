using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace PaperheadSandbox
{
    /// Colours, styles and small drawing helpers for the sandbox's IMGUI interface.
    public static class Ui
    {
        public static readonly Color Panel = new Color(0.075f, 0.075f, 0.085f, 0.97f);
        public static readonly Color Header = new Color(0.11f, 0.105f, 0.115f, 1f);
        public static readonly Color Raised = new Color(0.16f, 0.155f, 0.165f, 1f);
        public static readonly Color Hover = new Color(0.23f, 0.22f, 0.23f, 1f);
        public static readonly Color Accent = new Color(0.86f, 0.16f, 0.16f, 1f);
        public static readonly Color AccentHover = new Color(0.95f, 0.26f, 0.24f, 1f);
        public static readonly Color Text = new Color(0.93f, 0.91f, 0.87f, 1f);
        public static readonly Color Muted = new Color(0.62f, 0.60f, 0.57f, 1f);
        public static readonly Color Good = new Color(0.36f, 0.82f, 0.42f, 1f);
        public static readonly Color Warn = new Color(0.98f, 0.76f, 0.25f, 1f);
        public static readonly Color Ice = new Color(0.45f, 0.80f, 1f, 1f);

        public static GUIStyle SmallMid, Bold, Title, H2, Label, Small, SmallCenter, Wrap, MutedWrap, Button, AccentButton, Selected, Tab, Field, Chip, None, BarText;
        private static readonly Dictionary<Color, Texture2D> Textures = new Dictionary<Color, Texture2D>();

        public static void Init()
        {
            // Rebuild if a texture got unloaded behind our back.
            if (Button != null && Button.normal.background != null) return;
            Textures.Clear();

            Label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false, richText = true, padding = new RectOffset(2, 2, 0, 0) };
            Label.normal.textColor = Text;
            Bold = new GUIStyle(Label) { fontStyle = FontStyle.Bold };
            Title = new GUIStyle(Label) { fontSize = 20, fontStyle = FontStyle.Bold };
            Title.normal.textColor = Text;
            H2 = new GUIStyle(Label) { fontSize = 13, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 10, 4) };
            H2.normal.textColor = Accent;
            Small = new GUIStyle(Label) { fontSize = 12 };
            Small.normal.textColor = Muted;
            SmallCenter = new GUIStyle(Small) { alignment = TextAnchor.MiddleCenter };
            SmallMid = new GUIStyle(Small) { alignment = TextAnchor.MiddleLeft };
            Wrap = new GUIStyle(Label) { wordWrap = true };
            MutedWrap = new GUIStyle(Wrap) { fontSize = 12 };
            MutedWrap.normal.textColor = Muted;
            BarText = new GUIStyle(Label) { fontSize = 11, alignment = TextAnchor.LowerCenter, fontStyle = FontStyle.Bold };

            Button = Make(GUI.skin.button, Raised, Hover, Accent, Text);
            Button.fontSize = 13;
            Button.padding = new RectOffset(10, 10, 6, 6);
            Button.margin = new RectOffset(2, 2, 2, 2);
            AccentButton = Make(Button, Accent, AccentHover, new Color(0.7f, 0.1f, 0.1f), Color.white);
            AccentButton.fontSize = 16;
            AccentButton.fontStyle = FontStyle.Bold;

            Selected = Make(Button, Accent, AccentHover, new Color(0.7f, 0.1f, 0.1f), Color.white);
            Selected.fontStyle = FontStyle.Bold;

            Tab = Make(Button, Header, Hover, Accent, Muted);
            Tab.fontStyle = FontStyle.Bold;
            Tab.onNormal.background = Tex(Accent);
            Tab.onHover.background = Tex(AccentHover);
            Tab.onActive.background = Tex(Accent);
            Tab.onNormal.textColor = Tab.onHover.textColor = Tab.onActive.textColor = Color.white;

            Field = new GUIStyle(GUI.skin.textField) { fontSize = 14, padding = new RectOffset(8, 8, 6, 6) };
            Field.normal.background = Field.focused.background = Field.hover.background = Tex(new Color(0.05f, 0.05f, 0.055f, 1f));
            Field.normal.textColor = Field.focused.textColor = Field.hover.textColor = Text;

            Chip = new GUIStyle(Label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(7, 7, 2, 2) };
            None = new GUIStyle();
        }

        private static GUIStyle Make(GUIStyle from, Color normal, Color hover, Color active, Color text)
        {
            var s = new GUIStyle(from) { alignment = TextAnchor.MiddleCenter, border = new RectOffset(0, 0, 0, 0) };
            s.normal.background = Tex(normal);
            s.hover.background = Tex(hover);
            s.active.background = Tex(active);
            s.focused.background = Tex(normal);
            s.onNormal.background = Tex(normal);
            s.onHover.background = Tex(hover);
            s.onActive.background = Tex(active);
            s.normal.textColor = s.hover.textColor = s.focused.textColor = text;
            s.active.textColor = Color.white;
            s.onNormal.textColor = s.onHover.textColor = text;
            return s;
        }

        public static Texture2D Tex(Color c)
        {
            Texture2D t;
            if (Textures.TryGetValue(c, out t) && t != null) return t;
            t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            Textures[c] = t;
            return t;
        }

        public static void Fill(Rect r, Color c, float radius = 0f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        public static void Outline(Rect r, Color c, float width = 1f, float radius = 0f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }

        /// Text with a dark drop shadow, readable over any part of the game.
        public static void Shadowed(Rect r, string text, GUIStyle style, Color? color = null)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            style.normal.textColor = color ?? old;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        /// A full-width row with a check box; returns the new value.
        public static bool Toggle(bool value, string label, string hint = null)
        {
            var rect = GUILayoutUtility.GetRect(10f, hint == null ? 28f : 42f, GUILayout.ExpandWidth(true));
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover) Fill(rect, new Color(1f, 1f, 1f, 0.05f), 3f);
            var box = new Rect(rect.x + 6, rect.y + 6, 16, 16);
            if (value) Fill(box, Accent, 3f);
            else Outline(box, Muted, 1.5f, 3f);
            if (value) Fill(new Rect(box.x + 5, box.y + 5, 6, 6), Color.white, 1.5f);
            GUI.Label(new Rect(rect.x + 30, rect.y + 4, rect.width - 30, 20), label, Label);
            if (hint != null) GUI.Label(new Rect(rect.x + 30, rect.y + 21, rect.width - 30, 19), hint, Small);
            if (GUI.Button(rect, GUIContent.none, None)) value = !value;
            return value;
        }

        public static bool Btn(string text, params GUILayoutOption[] options) => GUILayout.Button(text, Button, options);

        public static void Section(string title) => GUILayout.Label(title.ToUpperInvariant(), H2);

        /// A small coloured tag, drawn at the given position; returns its width.
        public static float DrawChip(float x, float y, string text, Color background, Color? textColor = null)
        {
            var size = Chip.CalcSize(new GUIContent(text));
            var r = new Rect(x, y, size.x, 18f);
            Fill(r, background, 4f);
            var old = Chip.normal.textColor;
            Chip.normal.textColor = textColor ?? Color.white;
            GUI.Label(r, text, Chip);
            Chip.normal.textColor = old;
            return size.x;
        }

        /// "ExplosiveBarrel" -> "Explosive Barrel", "ammo_shotgun" -> "Ammo Shotgun".
        public static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            var sb = new StringBuilder(id.Length + 8);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && (char.IsLower(id[i - 1]) || (i + 1 < id.Length && char.IsLower(id[i + 1]) && char.IsUpper(id[i - 1]))))
                    sb.Append(' ');
                else if (i > 0 && char.IsDigit(c) && char.IsLetter(id[i - 1]))
                    sb.Append(' ');
                sb.Append(i == 0 || id[i - 1] == '_' ? char.ToUpperInvariant(c) : c);
            }
            return Regex.Replace(sb.ToString(), " +", " ").Trim();
        }

        /// "ep1_lvl_3_interlude_3" -> "Interlude 3", "ep1_lvl_10" -> "Level 10".
        public static string LevelName(string scene)
        {
            var m = Regex.Match(scene, @"^ep(\d+)_lvl_(\d+)_interlude_(\d+)$");
            if (m.Success) return "Episode " + m.Groups[1].Value + "  ·  Interlude " + m.Groups[3].Value;
            m = Regex.Match(scene, @"^ep(\d+)_lvl_(\d+)$");
            if (m.Success) return "Episode " + m.Groups[1].Value + "  ·  Level " + m.Groups[2].Value;
            return Pretty(scene);
        }

        public static string Key(KeyCode key) => key.ToString().Replace("Alpha", "");
    }
}
