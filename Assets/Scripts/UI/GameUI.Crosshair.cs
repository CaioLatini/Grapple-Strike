using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Crosshair: HUD drawing and the configurator (main menu and pause).</summary>
    public partial class GameUI
    {
        bool crosshairOpen, crosshairSim;
        /// <summary>Opens or closes the configurator (also used by AutoTest).</summary>
        public bool CrosshairEditorOpen { get => crosshairOpen; set => crosshairOpen = value; }
        public bool PauseOpen { get => pauseOpen; set => pauseOpen = value; }

        static readonly Color[] Swatches =
        {
            Color.white, new Color(0f, 0.9f, 1f), new Color(0.2f, 1f, 0.3f), new Color(1f, 0.95f, 0.1f),
            new Color(1f, 0.55f, 0.1f), new Color(1f, 0.15f, 0.15f), new Color(1f, 0.2f, 0.9f), Color.black,
        };

        static readonly Color[] PreviewBacks = { new Color(0.74f, 0.82f, 0.88f), new Color(0.43f, 0.37f, 0.33f), new Color(0.07f, 0.05f, 0.13f) };
        static readonly string[] PreviewNames = { "Claro", "Médio", "Escuro" };

        // ======================= HUD =======================

        void Crosshair(float inaccDeg, WeaponProfile d, Vector2 offset)
        {
            float spread = 0f;
            if (d.kind != WeaponKind.Knife)
            {
                float k = Screen.height * 0.5f / Mathf.Tan(GameSettings.VerticalFov() * 0.5f * Mathf.Deg2Rad);
                spread = Mathf.Tan(Mathf.Max(0f, inaccDeg - CrosshairSettings.RestSpread) * Mathf.Deg2Rad) * k;
                spread = Mathf.Min(spread, 220f * sc);
            }
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) + offset * sc;
            CrosshairRenderer.Draw(center, CrosshairSettings.Current, sc, spread);
        }

        // ======================= configurator =======================

        /// <summary>Which page of the configurator is open: the screen crosshair or the red dot reticle.</summary>
        bool redDotPage;
        public bool RedDotPageOpen { get => redDotPage; set => redDotPage = value; }

        void CrosshairButton()
        {
            // one button: the configurator has the RETÍCULA and RED DOT tabs inside
            GUILayout.Space(10);
            if (GUILayout.Button(Loc.T("RETÍCULA"), button, GUILayout.Height(44))) { crosshairOpen = true; redDotPage = false; }
        }

        void CrosshairEditor()
        {
            Dim(0.55f);
            const float bw = 1300f, bh = 800f;
            float x = W / 2 - bw / 2, y = H / 2 - bh / 2;
            Fill(x, y, bw, bh, new Color(0.04f, 0.05f, 0.07f, 0.96f));
            Fill(x, y, bw, 6, Accent);
            if (GUI.Button(new Rect(x + 30, y + 22, 230, 48), Loc.T("RETÍCULA"), redDotPage ? button : buttonOn)) redDotPage = false;
            if (GUI.Button(new Rect(x + 270, y + 22, 230, 48), Loc.T("RED DOT"), redDotPage ? buttonOn : button)) redDotPage = true;
            if (GUI.Button(new Rect(x + bw - 250, y + 26, 220, 48), Loc.T("VOLTAR  [Esc]"), button)) crosshairOpen = false;
            if (redDotPage) { RedDotEditor(x, y); return; }
            GUI.Label(new Rect(x + 30, y + 76, 800, 28), Loc.T("Escolha um modelo e ajuste. Cada modelo guarda os próprios ajustes, salvos na hora."), small);

            ModelCards(x + 30, y + 115);
            // the model may have just changed: read it only now
            var c = CrosshairSettings.Current;
            Preview(x + 30, y + 345, c);
            Options(x + 680, y + 115, 590f, c);
        }

        void ModelCards(float x, float y)
        {
            GUI.Label(new Rect(x, y, 500, 30), Loc.T("MODELO"), h2);
            for (int i = 0; i < CrosshairSettings.Names.Length; i++)
            {
                var style = (CrosshairStyle)i;
                var r = new Rect(x + i * 205f, y + 38, 190, 160);
                bool on = CrosshairSettings.Current.style == style;
                if (GUI.Button(r, GUIContent.none, on ? buttonOn : button) && !on)
                {
                    CrosshairSettings.Select(style);
                    AudioPool.Play2D("ui", 0.5f, 0f);
                }
                var inner = new Rect(r.x + 6, r.y + 6, r.width - 12, 114);
                Fill(inner.x, inner.y, inner.width, inner.height, new Color(0.16f, 0.13f, 0.27f));
                CrosshairRenderer.Draw(inner.center * sc, CrosshairSettings.Default(style), sc, 0f, style == CrosshairStyle.Circulo ? 2 : 4);
                GUI.Label(new Rect(r.x, r.y + 122, r.width, 34), Loc.T(CrosshairSettings.Names[i]), centerLbl);
            }
        }

        void Preview(float x, float y, CrosshairConfig c)
        {
            GUI.Label(new Rect(x, y, 300, 30), Loc.T("PRÉVIA"), h2);
            var big = new Rect(x, y + 38, 600, 210);
            Fill(big.x, big.y, big.width, big.height, new Color(0.22f, 0.17f, 0.36f));

            float spread = 0f;
            if (crosshairSim && c.dynamic && c.CanOpen) spread = (0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 3f)) * 18f * sc;
            float room = big.height * 0.5f * sc, need = CrosshairRenderer.Extent(c, sc) + (crosshairSim && c.dynamic && c.CanOpen ? 18f * sc : 0f);
            int zoom = Mathf.Clamp(Mathf.FloorToInt(room / Mathf.Max(1f, need)), 1, 5);
            CrosshairRenderer.Draw(big.center * sc, c, sc, spread, zoom);
            GUI.Label(new Rect(big.x + 10, big.y + 6, 300, 24), zoom > 1 ? Loc.T("Ampliada ") + zoom + "x" : Loc.T("Tamanho real"), small);

            for (int i = 0; i < PreviewBacks.Length; i++)
            {
                var r = new Rect(x + i * 205f, big.yMax + 12, 190, 120);
                Fill(r.x, r.y, r.width, r.height, PreviewBacks[i]);
                CrosshairRenderer.Draw(r.center * sc, c, sc);
                GUI.Label(new Rect(r.x, r.yMax + 2, r.width, 24), Loc.T(PreviewNames[i]) + Loc.T(" (tamanho real)"), small);
            }
        }

        void Options(float x, float y, float w, CrosshairConfig c)
        {
            var before = c.Clone();
            var lim = CrosshairLimits.For(c.style);

            GUI.Label(new Rect(x, y, w, 30), Loc.T("COR"), h2);
            y += 38;
            float sw = (w - 7 * 8f) / 8f;
            for (int i = 0; i < Swatches.Length; i++)
            {
                var r = new Rect(x + i * (sw + 8f), y, sw, 38);
                var s = Swatches[i];
                bool on = Mathf.Abs(c.r - s.r) + Mathf.Abs(c.g - s.g) + Mathf.Abs(c.b - s.b) < 0.02f;
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) c.SetRgb(s);
                Fill(r.x, r.y, r.width, r.height, on ? Accent : new Color(1f, 1f, 1f, 0.25f));
                Fill(r.x + 3, r.y + 3, r.width - 6, r.height - 6, s);
            }
            y += 50;
            c.r = Row(x, ref y, w, Loc.T("Vermelho"), c.r * 255f, 0f, 255f, 1f, "0") / 255f;
            c.g = Row(x, ref y, w, Loc.T("Verde"), c.g * 255f, 0f, 255f, 1f, "0") / 255f;
            c.b = Row(x, ref y, w, Loc.T("Azul"), c.b * 255f, 0f, 255f, 1f, "0") / 255f;
            c.opacity = Row(x, ref y, w, Loc.T("Opacidade"), c.opacity * 100f, CrosshairLimits.MinOpacity * 100f, 100f, 5f, "0'%'") / 100f;

            y += 10;
            GUI.Label(new Rect(x, y, w, 30), Loc.T("FORMA"), h2);
            y += 38;
            switch (c.style)
            {
                case CrosshairStyle.Circulo:
                    c.size = Row(x, ref y, w, Loc.T("Raio"), c.size, lim.size.x, lim.size.y, 0.5f, "0.0");
                    c.thickness = Row(x, ref y, w, Loc.T("Espessura"), c.thickness, lim.thickness.x, lim.thickness.y, 0.5f, "0.0");
                    c.gap = Row(x, ref y, w, Loc.T("Abertura"), c.gap, lim.gap.x, lim.gap.y, 1f, "0°");
                    break;
                case CrosshairStyle.Ponto:
                    c.size = Row(x, ref y, w, Loc.T("Tamanho"), c.size, lim.size.x, lim.size.y, 1f, "0");
                    break;
                default:
                    c.size = Row(x, ref y, w, Loc.T("Comprimento"), c.size, lim.size.x, lim.size.y, 1f, "0");
                    c.thickness = Row(x, ref y, w, Loc.T("Espessura"), c.thickness, lim.thickness.x, lim.thickness.y, 1f, "0");
                    c.gap = Row(x, ref y, w, Loc.T("Espaço central"), c.gap, lim.gap.x, lim.gap.y, 1f, "0");
                    break;
            }
            c.outline = Row(x, ref y, w, Loc.T("Contorno preto"), c.outline, 0f, CrosshairLimits.MaxOutline, 1f, Loc.T("0;;'sem'"));

            if (c.CanOpen)
            {
                y += 4;
                c.centerDot = Check(new Rect(x, y, w, 30), c.centerDot, Loc.T("Ponto no centro"));
                y += 34;
                c.dynamic = Check(new Rect(x, y, w, 30), c.dynamic, Loc.T("Dinâmica: abre ao andar, pular e atirar"));
                y += 34;
                if (c.dynamic) crosshairSim = Check(new Rect(x, y, w, 30), crosshairSim, Loc.T("Simular a abertura na prévia ampliada"));
                y += 34;
            }

            bool changed = JsonUtility.ToJson(before) != JsonUtility.ToJson(c);
            if (GUI.Button(new Rect(x, y + 10, w, 46), Loc.T("RESTAURAR ESTE MODELO"), button))
            {
                CrosshairSettings.ResetCurrent();
                AudioPool.Play2D("ui", 0.5f, 0f);
            }
            else if (changed) CrosshairSettings.Save();
        }

        // ======================= red dot page =======================

        static readonly Color[] DotSwatches =
        {
            new Color(1f, 0.1f, 0.06f), new Color(1f, 0.15f, 0.55f), new Color(1f, 0.5f, 0.05f), new Color(1f, 0.95f, 0.15f),
            new Color(0.25f, 1f, 0.2f), new Color(0.1f, 0.9f, 1f), new Color(0.3f, 0.45f, 1f), Color.white,
        };

        void RedDotEditor(float x, float y)
        {
            var c = RedDotSettings.Current;
            var before = c.Clone();
            GUI.Label(new Rect(x + 30, y + 76, 1000, 28), Loc.T("A mira das armas com red dot (P67, M60 e Magnum). Separada da retícula da tela e salva na hora."), small);

            // shape cards
            float lx = x + 30, ly = y + 115;
            GUI.Label(new Rect(lx, ly, 500, 30), Loc.T("FORMATO"), h2);
            var tmp = c.Clone();
            for (int i = 0; i < RedDotSettings.Names.Length; i++)
            {
                var r = new Rect(lx + i * 152f, ly + 38, 140, 150);
                bool on = c.shape == (RedDotShape)i;
                if (GUI.Button(r, GUIContent.none, on ? buttonOn : button) && !on) { c.shape = (RedDotShape)i; AudioPool.Play2D("ui", 0.5f, 0f); }
                var inner = new Rect(r.x + 6, r.y + 6, r.width - 12, 104);
                Fill(inner.x, inner.y, inner.width, inner.height, new Color(0.06f, 0.1f, 0.14f));
                GUI.Label(new Rect(r.x, r.y + 112, r.width, 34), Loc.T(RedDotSettings.Names[i]), centerLbl);
            }
            // the card icons use the player's color and size with each shape (drawn after the buttons)
            for (int i = 0; i < RedDotSettings.Names.Length; i++)
            {
                var r = new Rect(lx + i * 152f, ly + 38, 140, 150);
                tmp.shape = (RedDotShape)i;
                DrawDot(new Rect(r.center.x - 48, r.y + 10, 96, 96), tmp);
            }

            // preview: the glass of the sight, big, over three backgrounds
            float py = ly + 230;
            GUI.Label(new Rect(lx, py, 300, 30), Loc.T("PRÉVIA"), h2);
            for (int i = 0; i < PreviewBacks.Length; i++)
            {
                var r = new Rect(lx + i * 205f, py + 38, 190, 150);
                Fill(r.x, r.y, r.width, r.height, PreviewBacks[i]);
                Fill(r.x + 30, r.y + 10, 130, 130, new Color(0.03f, 0.03f, 0.04f));
                Fill(r.x + 38, r.y + 18, 114, 114, Color.Lerp(PreviewBacks[i], new Color(0.25f, 0.5f, 0.7f), 0.06f));
                DrawDot(new Rect(r.x + 38, r.y + 18, 114, 114), c);
                GUI.Label(new Rect(r.x, r.yMax + 2, r.width, 24), Loc.T(PreviewNames[i]) + Loc.T(" (ampliada)"), small);
            }

            // enemy outline: the red dot's real advantage (only while aiming, only enemies you can actually see)
            float cy = py + 230, cw = 610f;
            GUI.Label(new Rect(lx, cy, cw, 30), Loc.T("CONTORNO DOS INIMIGOS"), h2);
            cy += 36;
            c.outline = Check(new Rect(lx, cy, cw, 30), c.outline, Loc.T("Pintar o inimigo ao mirar com red dot (some 1 s após ele se esconder)"));
            cy += 38;
            float osw = (cw - 7 * 8f) / 8f;
            for (int i = 0; i < DotSwatches.Length; i++)
            {
                var r = new Rect(lx + i * (osw + 8f), cy, osw, 32);
                var s = DotSwatches[i];
                bool on = Mathf.Abs(c.outR - s.r) + Mathf.Abs(c.outG - s.g) + Mathf.Abs(c.outB - s.b) < 0.02f;
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { c.outR = s.r; c.outG = s.g; c.outB = s.b; }
                Fill(r.x, r.y, r.width, r.height, on ? Accent : new Color(1f, 1f, 1f, 0.25f));
                Fill(r.x + 3, r.y + 3, r.width - 6, r.height - 6, s);
            }
            cy += 44;
            c.outlineWidth = Row(lx, ref cy, cw, Loc.T("Espessura"), c.outlineWidth, RedDotSettings.MinOutline, RedDotSettings.MaxOutline, 0.5f, "0.0");
            c.outlineGlow = Row(lx, ref cy, cw, Loc.T("Brilho"), c.outlineGlow * 100f, 0f, 100f, 5f, "0'%'") / 100f;

            // options
            float ox = x + 680, oy = y + 115, w = 590f;
            GUI.Label(new Rect(ox, oy, w, 30), Loc.T("COR"), h2);
            oy += 38;
            float sw = (w - 7 * 8f) / 8f;
            for (int i = 0; i < DotSwatches.Length; i++)
            {
                var r = new Rect(ox + i * (sw + 8f), oy, sw, 38);
                var s = DotSwatches[i];
                bool on = Mathf.Abs(c.r - s.r) + Mathf.Abs(c.g - s.g) + Mathf.Abs(c.b - s.b) < 0.02f;
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) c.SetRgb(s);
                Fill(r.x, r.y, r.width, r.height, on ? Accent : new Color(1f, 1f, 1f, 0.25f));
                Fill(r.x + 3, r.y + 3, r.width - 6, r.height - 6, s);
            }
            oy += 50;
            c.r = Row(ox, ref oy, w, Loc.T("Vermelho"), c.r * 255f, 0f, 255f, 1f, "0") / 255f;
            c.g = Row(ox, ref oy, w, Loc.T("Verde"), c.g * 255f, 0f, 255f, 1f, "0") / 255f;
            c.b = Row(ox, ref oy, w, Loc.T("Azul"), c.b * 255f, 0f, 255f, 1f, "0") / 255f;
            oy += 10;
            GUI.Label(new Rect(ox, oy, w, 30), Loc.T("PONTO"), h2);
            oy += 38;
            c.size = Row(ox, ref oy, w, Loc.T("Tamanho"), c.size, RedDotSettings.MinSize, RedDotSettings.MaxSize, 0.5f, "0.0");
            c.brightness = Row(ox, ref oy, w, Loc.T("Intensidade"), c.brightness * 100f, RedDotSettings.MinBrightness * 100f, 100f, 5f, "0'%'") / 100f;
            oy += 4;
            c.glow = Check(new Rect(ox, oy, w, 30), c.glow, Loc.T("Brilho suave em volta"));
            oy += 44;
            GUI.Label(new Rect(ox, oy, w, 60), Loc.T("Vale para todas as armas com red dot, também na partida (abra pelo Esc)."), small);
            oy += 50;

            bool changed = JsonUtility.ToJson(before) != JsonUtility.ToJson(c);
            if (GUI.Button(new Rect(ox, oy + 10, w, 46), Loc.T("RESTAURAR PADRÃO"), button))
            {
                RedDotSettings.ResetToDefault();
                AudioPool.Play2D("ui", 0.5f, 0f);
            }
            else if (changed) RedDotSettings.Save();
        }

        /// <summary>Draws a red dot reticle (with these settings) into r.</summary>
        void DrawDot(Rect r, RedDotConfig c)
        {
            var t = RedDotSettings.TextureFor(c);
            var oc = GUI.color;
            float k = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(RedDotSettings.MinBrightness, 1f, c.brightness));
            GUI.color = new Color(c.r, c.g, c.b, k);
            GUI.DrawTexture(r, t);
            GUI.color = oc;
        }

        /// <summary>Label + slider + value. Only returns a new value when the player moves the slider.</summary>
        float Row(float x, ref float y, float w, string name, float value, float min, float max, float step, string format)
        {
            GUI.Label(new Rect(x, y, 170, 30), name, label);
            float v = GUI.HorizontalSlider(new Rect(x + 175, y + 9, w - 265, 20), value, min, max);
            if (Mathf.Abs(v - value) > 0.0001f) value = Mathf.Clamp(Mathf.Round(v / step) * step, min, max);
            GUI.Label(new Rect(x + w - 75, y, 75, 30), value.ToString(format), label);
            y += 34;
            return value;
        }
    }
}
