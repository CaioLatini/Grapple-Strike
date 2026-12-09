using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Main menu ARSENAL: every weapon in a list, a live 3D view to turn with the mouse (ArsenalViewer), the skins
    /// of each weapon to pick from (free, saved on this computer, seen by everyone in the match) and the
    /// weapon's description and numbers.
    /// </summary>
    public partial class GameUI
    {
        bool arsenalMenu;
        int arsenalId = WeaponDB.AR7;

        static readonly int[] ArsenalOrder = { WeaponDB.Katana, WeaponDB.P9, WeaponDB.Magnum, WeaponDB.P67, WeaponDB.Shotgun, WeaponDB.AR7, WeaponDB.M60, WeaponDB.Sniper };

        static string KindName(WeaponProfile d)
        {
            switch (d.kind)
            {
                case WeaponKind.Knife: return Loc.T("Corpo a corpo");
                case WeaponKind.Pistol: return Loc.T("Pistola");
                case WeaponKind.Rifle: return Loc.T("Rifle");
                case WeaponKind.LMG: return Loc.T("Metralhadora");
                case WeaponKind.Shotgun: return Loc.T("Escopeta");
                case WeaponKind.Sniper: return Loc.T("Rifle de precisão");
                default: return Loc.T("Submetralhadora");
            }
        }

        void ArsenalPage()
        {
            float x = 60f, y = 50f, w = W - 120f, h = H - 100f;
            Fill(x, y, w, h, new Color(0.04f, 0.05f, 0.07f, 0.95f));
            Fill(x, y, w, 6, Accent);
            GUI.Label(new Rect(x + 30, y + 18, 600, 50), Loc.T("ARSENAL"), h1);
            GUI.Label(new Rect(x + 30, y + 66, w - 340, 30), Loc.T("Arraste para girar a arma; a roda do mouse aproxima."), small);
            if (GUI.Button(new Rect(x + w - 250, y + 22, 220, 48), Loc.T("VOLTAR  [Esc]"), button)) arsenalMenu = false;

            // ---------- weapon list
            float lx = x + 30f, ly = y + 112f, lw = 300f;
            for (int i = 0; i < ArsenalOrder.Length; i++)
            {
                if (i == 0 || i == 1 || i == 3)
                {
                    GUI.Label(new Rect(lx, ly, lw, 28), i == 0 ? Loc.T("CORPO A CORPO") : i == 1 ? Loc.T("SECUNDÁRIAS") : Loc.T("PRIMÁRIAS"), small);
                    ly += 28f;
                }
                int id = ArsenalOrder[i];
                var d = WeaponDB.Get(id);
                var r = new Rect(lx, ly, lw, 62);
                bool sel = id == arsenalId, over = r.Contains(Event.current.mousePosition);
                Fill(r.x, r.y, r.width, r.height, sel ? new Color(Accent.r, Accent.g, Accent.b, 0.28f) : new Color(1f, 1f, 1f, over ? 0.09f : 0.045f));
                if (sel) Fill(r.x, r.y, 5, r.height, Accent);
                var pic = WeaponThumbs.Get(id);
                if (pic != null) GUI.DrawTexture(new Rect(r.x + 10, r.y + 4, 108, 54), pic, ScaleMode.ScaleToFit, true);
                GUI.Label(new Rect(r.x + 128, r.y + 6, lw - 132, 28), WeaponDB.Name(d), label);
                GUI.Label(new Rect(r.x + 128, r.y + 32, lw - 132, 26), WeaponSkins.Name(id, WeaponSkins.Selected(id)), small);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) arsenalId = id;
                ly += 68f;
            }

            // ---------- 3D view
            float vx = lx + lw + 24f, vy = y + 112f, vw = w - (vx - x) - 474f, vh = h - 112f - 170f;
            Fill(vx, vy, vw, vh, new Color(1f, 1f, 1f, 0.03f));
            Fill(vx, vy + vh * 0.72f, vw, vh * 0.28f, new Color(0f, 0f, 0f, 0.18f)); // a floor line under the weapon
            int skin = WeaponSkins.Selected(arsenalId);
            ArsenalViewer.Want(arsenalId, skin);
            var view = ArsenalViewer.Texture;
            var vr = new Rect(vx, vy, vw, vh);
            if (view != null)
            {
                float aspect = view.width / (float)view.height, dw = vw, dh = vw / aspect;
                if (dh > vh) { dh = vh; dw = vh * aspect; }
                GUI.DrawTexture(new Rect(vx + (vw - dw) * 0.5f, vy + (vh - dh) * 0.5f, dw, dh), view, ScaleMode.StretchToFill, true);
            }
            else Shadow(new Rect(vx, vy + vh * 0.5f - 20, vw, 40), Loc.T("Carregando..."), centerLbl);
            var e = Event.current;
            if (vr.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDrag) { ArsenalViewer.Drag(e.delta); e.Use(); }
                else if (e.type == EventType.ScrollWheel) { ArsenalViewer.Zoom(e.delta.y); e.Use(); }
            }
            GUI.Label(new Rect(vx + 14, vy + vh - 34, vw - 28, 28), Loc.T("No jogo: tecla F inspeciona a arma na mão."), small);

            // ---------- skins: a row of cards that scrolls sideways (wheel or bar) when they do not all fit
            float sy = vy + vh + 14f, gap = 12f, sw = 236f;
            GUI.Label(new Rect(vx, sy, 300, 34), Loc.T("SKINS"), h2);
            int skinCount = WeaponSkins.CountFor(arsenalId);
            float contentW = skinCount * (sw + gap) - gap;
            var skinView = new Rect(vx, sy + 40, vw, 116);
            if (contentW > vw && skinView.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
            {
                skinScroll.x = Mathf.Clamp(skinScroll.x + e.delta.y * 40f, 0f, contentW - vw);
                e.Use();
            }
            skinScroll = GUI.BeginScrollView(skinView, skinScroll, new Rect(0, 0, Mathf.Max(contentW, vw), 100), contentW > vw, false, GUI.skin.horizontalScrollbar, GUIStyle.none);
            var me2 = Event.current.mousePosition;
            for (int s = 0; s < skinCount; s++)
            {
                var cr = new Rect(s * (sw + gap), 0, sw, 96);
                bool on = s == skin, over = cr.Contains(me2);
                Fill(cr.x, cr.y, cr.width, cr.height, new Color(1f, 1f, 1f, on ? 0.12f : over ? 0.08f : 0.045f));
                Color sc = WeaponSkins.Swatch(arsenalId, s);
                Fill(cr.x + 14, cr.y + 16, 64, 64, new Color(0f, 0f, 0f, 0.6f));
                Fill(cr.x + 17, cr.y + 19, 58, 58, sc);
                var pic = WeaponSkins.Preview(arsenalId, s);
                if (pic != null) GUI.DrawTexture(new Rect(cr.x + 17, cr.y + 19, 58, 58), pic, ScaleMode.ScaleAndCrop, false); // lines and artistic skins: their picture
                else if (s > 0) Fill(cr.x + 17, cr.y + 19 + 38, 58, 20, Color.Lerp(sc, Color.black, 0.35f)); // two-tone chip
                GUI.Label(new Rect(cr.x + 92, cr.y + 18, cr.width - 98, 32), WeaponSkins.Name(arsenalId, s), label);
                GUI.Label(new Rect(cr.x + 92, cr.y + 50, cr.width - 98, 30), on ? Loc.T("EQUIPADA") : s == 0 ? Loc.T("original") : Loc.T(WeaponSkins.FamilyName(arsenalId, s)), small);
                if (on)
                {
                    Fill(cr.x, cr.y, cr.width, 3, Accent);
                    Fill(cr.x, cr.yMax - 3, cr.width, 3, Accent);
                    Fill(cr.x, cr.y, 3, cr.height, Accent);
                    Fill(cr.xMax - 3, cr.y, 3, cr.height, Accent);
                }
                if (GUI.Button(cr, GUIContent.none, GUIStyle.none) && !on) WeaponSkins.Select(arsenalId, s);
            }
            GUI.EndScrollView();

            // ---------- details
            var wd = WeaponDB.Get(arsenalId);
            float ix = x + w - 450f, iy = y + 112f, iw = 420f;
            Fill(ix, iy, iw, h - 112f - 30f, new Color(1f, 1f, 1f, 0.04f));
            GUI.Label(new Rect(ix + 20, iy + 14, iw - 40, 40), WeaponDB.Name(wd), h2);
            GUI.Label(new Rect(ix + 20, iy + 54, iw - 40, 28), KindName(wd), small);
            GUI.Label(new Rect(ix + 20, iy + 90, iw - 40, 150), WeaponDB.Desc(wd), small);
            float dmg, rof, acc, mob = wd.maxSpeedU / 250f, by = iy + 250f;
            bool melee = wd.kind == WeaponKind.Knife;
            if (melee) { dmg = wd.knifeLight / 100f; rof = 0.5f / wd.knifeLightRate; acc = 1f; }
            else { dmg = wd.damage * wd.pellets / 140f; rof = wd.rpm / 900f; acc = wd.AccuracyBar; }
            MiniBar(ix + 20, by, iw - 40, Loc.T("Dano"), dmg);
            MiniBar(ix + 20, by + 50, iw - 40, Loc.T("Cadência"), rof);
            MiniBar(ix + 20, by + 100, iw - 40, Loc.T("Precisão"), acc);
            MiniBar(ix + 20, by + 150, iw - 40, Loc.T("Mobilidade"), mob);
            float ty = by + 210f;
            string ps = PerSecond(melee ? 1f / wd.knifeLightRate : wd.rpm / 60f);
            if (!melee)
            {
                string dpt = wd.damage + (wd.pellets > 1 ? " × " + wd.pellets : "");
                DetailLine(ix + 20, ty, iw - 40, Loc.P("Dano por tiro:", "Damage per shot:"), dpt);
                DetailLine(ix + 20, ty + 30, iw - 40, Loc.P("Cadência:", "Fire rate:"), Loc.P(ps + " tiros/s", ps + " shots/s") + (wd.burst > 0 ? Loc.P("  (rajada de " + wd.burst + ")", "  (burst of " + wd.burst + ")") : ""));
                DetailLine(ix + 20, ty + 60, iw - 40, Loc.P("Pente:", "Magazine:"), wd.mag.ToString());
                DetailLine(ix + 20, ty + 90, iw - 40, Loc.P("Mira:", "Sight:"), Loc.T(wd.SightLabel) + (wd.silenced ? Loc.P("  •  silenciada", "  •  suppressed") : ""));
            }
            else
            {
                DetailLine(ix + 20, ty, iw - 40, Loc.P("Dano por golpe:", "Damage per hit:"), wd.knifeLight.ToString());
                DetailLine(ix + 20, ty + 30, iw - 40, Loc.P("Cadência:", "Fire rate:"), Loc.P(ps + " golpes/s", ps + " swings/s"));
                DetailLine(ix + 20, ty + 60, iw - 40, Loc.P("Alcance:", "Reach:"), Mathf.RoundToInt(wd.knifeRange) + " m");
            }
        }

        /// <summary>Tests: opens (or closes) the main menu Arsenal on a weapon.</summary>
        public void TestArsenal(bool open, int id)
        {
            arsenalMenu = open;
            arsenalId = id;
        }

        Vector2 skinScroll;

        static readonly System.Globalization.CultureInfo PtBr = new System.Globalization.CultureInfo("pt-BR");
        static string PerSecond(float v) => v.ToString(v >= 10f ? "0" : "0.0", Loc.En ? System.Globalization.CultureInfo.InvariantCulture : PtBr);

        void DetailLine(float x, float y, float w, string name, string value)
        {
            GUI.Label(new Rect(x, y, 150, 28), name, small);
            GUI.Label(new Rect(x + 150, y, w - 150, 28), value, label);
        }

        void MiniBar(float x, float y, float w, string name, float v)
        {
            GUI.Label(new Rect(x, y - 2, w - 60, 26), name, small);
            GUI.Label(new Rect(x + w - 60, y - 2, 60, 26), Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%", small);
            Fill(x, y + 26, w, 10, new Color(1f, 1f, 1f, 0.1f));
            Fill(x, y + 26, w * Mathf.Clamp01(v), 10, Accent);
        }
    }
}
