using UnityEngine;

namespace ThereIsNoGhostHere.Networking
{
    // Fixed logical coordinates keep all menu pages aligned when the window changes size.
    internal sealed class MenuStyle
    {
        internal static readonly Color Paper = new(.92f, .90f, .85f);
        internal static readonly Color Muted = new(.67f, .68f, .65f);
        internal static readonly Color Accent = new(.76f, .33f, .29f);
        private readonly GUIStyle text = new(GUI.skin.label) { padding = new RectOffset(), clipping = TextClipping.Clip };
        private readonly GUIStyle field = new(GUI.skin.textField) { fontSize = 20, padding = new RectOffset(12, 8, 10, 6) };
        private int selected;
        private int count;
        private int previousCount;
        private bool submit;
        private string page;
        private float opened;
        private Matrix4x4 matrix;

        internal void Begin(string screen, Texture backdrop, bool overlay)
        {
            if (page != screen)
            {
                page = screen;
                selected = 0;
                opened = Time.unscaledTime;
                GUI.FocusControl(null);
            }
            matrix = GUI.matrix;
            var bounds = new Rect(0, 0, Screen.width, Screen.height);
            if (!overlay)
            {
                Fill(bounds, new Color(.045f, .05f, .055f));
                if (backdrop != null) GUI.DrawTexture(bounds, backdrop, ScaleMode.ScaleAndCrop);
            }
            Fill(bounds, new Color(.02f, .023f, .03f, overlay ? .87f : .18f));
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            float slide = 8f * (1f - Mathf.Clamp01((Time.unscaledTime - opened) * 6f));
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) * .5f,
                (Screen.height - 720 * scale) * .5f + slide), Quaternion.identity, Vector3.one * scale);
            count = 0;
            submit = false;
            var e = Event.current;
            if (e.type != EventType.KeyDown || previousCount == 0) return;
            if (e.keyCode == KeyCode.Tab || e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow)
            {
                int step = e.shift || e.keyCode == KeyCode.UpArrow ? -1 : 1;
                selected = (selected + previousCount + step) % previousCount;
                GUI.FocusControl("menu" + selected);
                e.Use();
            }
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                submit = true;
                e.Use();
            }
        }

        internal void End()
        {
            previousCount = count;
            if (selected >= count) selected = 0;
            GUI.matrix = matrix;
        }

        internal static void Fill(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        internal void Label(float x, float y, string value, int size, Color color, bool bold = false, float width = 1060)
        {
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.normal.textColor = color;
            text.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(x, y, width, size * 1.5f), value, text);
        }

        internal void Heading(string title, string subtitle)
        {
            Fill(new Rect(104, 100, 48, 3), Accent);
            Label(104, 118, title, 48, Paper, true);
            Label(106, 193, subtitle, 19, Muted);
        }

        private bool Focus(Rect rect, bool editable)
        {
            int index = count++;
            var e = Event.current;
            if (rect.Contains(e.mousePosition) && (e.type == EventType.MouseDown ||
                (!editable && e.type == EventType.MouseMove && GUIUtility.keyboardControl == 0)))
                selected = index;
            GUI.SetNextControlName("menu" + index);
            return selected == index;
        }

        internal string Field(float x, float y, float width, string value, int limit)
        {
            var rect = new Rect(x, y, width, 46);
            bool active = Focus(rect, true);
            value = GUI.TextField(rect, value, limit, field);
            Fill(new Rect(x, y + 46, width, 2), active ? Accent : Muted);
            return value;
        }

        internal bool Button(float y, string caption, float x = 104, float width = 310)
        {
            var rect = new Rect(x, y, width, 48);
            bool active = Focus(rect, false);
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            bool highlight = active || rect.Contains(Event.current.mousePosition);
            if (highlight)
            {
                Fill(rect, new Color(.66f, .46f, .42f, .14f));
                Fill(new Rect(x, y + 5, 3, 38), Accent);
            }
            Label(x + 20, y + 6, caption, 23, highlight ? Paper : Muted, false, width - 22);
            return clicked || (active && submit);
        }
    }
}
