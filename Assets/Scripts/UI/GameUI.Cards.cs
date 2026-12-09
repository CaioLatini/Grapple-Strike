using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Picture cards (thumbnail + name below) used by the map grids (lobby, Sozinho) and the arsenal.</summary>
    public partial class GameUI
    {
        static readonly Dictionary<string, Texture2D> mapThumbs = new Dictionary<string, Texture2D>();
        GUIStyle cardName;

        /// <summary>Map picture rendered in the editor by the scene builder (Resources/MapThumbs/&lt;scene&gt;.png); null if missing.</summary>
        public static Texture2D MapThumb(string scene)
        {
            if (!mapThumbs.TryGetValue(scene, out var t))
            {
                t = Resources.Load<Texture2D>("MapThumbs/" + scene);
                mapThumbs[scene] = t;
            }
            return t;
        }

        GUIStyle cardCorner;

        GUIStyle CardName()
        {
            if (cardName == null)
            {
                cardName = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 19, clipping = TextClipping.Clip };
            }
            return cardName;
        }

        /// <summary>
        /// One card: the picture on top, the name on a strip below. Returns true when clicked (only if interactive).
        /// Selected cards get an accent frame and an accent name; disabled cards are dimmed.
        /// </summary>
        bool Card(Rect r, Texture pic, string name, bool selected, bool interactive, string fallback = null, string corner = null, ScaleMode mode = ScaleMode.ScaleAndCrop)
        {
            bool hover = interactive && r.Contains(Event.current.mousePosition);
            float nameH = 38f;
            var picR = new Rect(r.x, r.y, r.width, r.height - nameH);
            Fill(r.x, r.y, r.width, r.height, new Color(0.05f, 0.06f, 0.08f, 0.92f));
            if (mode == ScaleMode.ScaleToFit) Fill(picR.x, picR.y, picR.width, picR.height, hover || selected ? new Color(0.16f, 0.18f, 0.23f) : new Color(0.11f, 0.12f, 0.16f));
            if (pic != null) GUI.DrawTexture(mode == ScaleMode.ScaleToFit ? new Rect(picR.x + 8, picR.y + 6, picR.width - 16, picR.height - 12) : picR, pic, mode);
            else
            {
                Fill(picR.x, picR.y, picR.width, picR.height, new Color(0.12f, 0.14f, 0.18f));
                if (!string.IsNullOrEmpty(fallback)) Shadow(picR, fallback, bigLbl, new Color(1f, 1f, 1f, 0.25f));
            }
            if (!string.IsNullOrEmpty(corner))
            {
                if (cardCorner == null) cardCorner = new GUIStyle(small) { alignment = TextAnchor.UpperRight, wordWrap = false, fontStyle = FontStyle.Bold };
                var cs = cardCorner;
                Shadow(new Rect(picR.x, picR.y + 6, picR.width - 10, 24), corner, cs, Color.white);
            }
            Fill(r.x, r.yMax - nameH, r.width, nameH, selected ? new Color(Accent.r * 0.35f, Accent.g * 0.35f, Accent.b * 0.35f, 0.95f) : new Color(0.08f, 0.09f, 0.12f, 0.95f));
            Shadow(new Rect(r.x + 6, r.yMax - nameH, r.width - 12, nameH), name, CardName(), selected ? Accent : Color.white);
            Color frame = selected ? Accent : hover ? new Color(1f, 1f, 1f, 0.55f) : new Color(1f, 1f, 1f, 0.12f);
            float b = selected ? 4f : 2f;
            Fill(r.x, r.y, r.width, b, frame);
            Fill(r.x, r.yMax - b, r.width, b, frame);
            Fill(r.x, r.y, b, r.height, frame);
            Fill(r.xMax - b, r.y, b, r.height, frame);
            if (!interactive) return false;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { AudioPool.Play2D("ui", 0.5f, 0f); return true; }
            return false;
        }

        /// <summary>
        /// Grid of map cards inside <paramref name="area"/>. Only maps listed in <paramref name="show"/> appear.
        /// Card size adapts to the area (16:9 picture) with up to <paramref name="cols"/> columns. Returns the clicked map or -1.
        /// </summary>
        int MapGrid(Rect area, MapInfo.Map[] maps, List<int> show, int selected, bool interactive, int cols = 3)
        {
            int n = show.Count;
            if (n == 0) return -1;
            cols = Mathf.Clamp(cols, 1, n);
            float gap = 16f;
            int rows = Mathf.CeilToInt(n / (float)cols);
            float cw = (area.width - gap * (cols - 1)) / cols;
            float ch = cw * 9f / 16f + 38f;
            float maxCh = (area.height - gap * (rows - 1)) / rows;
            if (ch > maxCh) { ch = maxCh; cw = Mathf.Min(cw, (ch - 38f) * 16f / 9f); }
            int clicked = -1;
            float x0 = area.x + Mathf.Max(0f, (area.width - (cols * cw + gap * (cols - 1))) * 0.5f);
            for (int k = 0; k < n; k++)
            {
                int i = show[k];
                int row = k / cols, col = k % cols;
                var r = new Rect(x0 + col * (cw + gap), area.y + row * (ch + gap), cw, ch);
                if (Card(r, MapThumb(maps[i].scene), Loc.T(maps[i].name), i == selected, interactive, maps[i].name.Substring(0, 1))) clicked = i;
            }
            return clicked;
        }

        static List<int> MapsFor(GameMode mode, int count)
        {
            var list = new List<int>();
            for (int i = 0; i < count; i++) if (GameState.MapAllowed(mode, i)) list.Add(i);
            return list;
        }
    }
}
