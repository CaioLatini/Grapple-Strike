using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Spectator mode (ghost): HUD while flying and the pause panel (the map is chosen in Sozinho, GameUI.Menu.cs).</summary>
    public partial class GameUI
    {
        static readonly string[,] SpectatorKeys =
        {
            { "Mouse", "olhar" },
            { "W A S D", "voar para frente, trás e lados" },
            { "Espaço / Ctrl", "subir / descer" },
            { "Shift (segurar)", "acelerar: dobra a velocidade sem parar, sem limite" },
            { "Roda do mouse", "velocidade base (mais rápido / mais devagar)" },
            { "Alt (segurar)", "movimento fino" },
            { "Q / E", "girar a câmera (dá para ver o n1 de pé)" },
            { "R", "endireitar a câmera" },
            { "1 2 3 / 4", "ilha G do n1, n0, n-1 / mapa inteiro" },
            { "Backspace", "voltar ao ponto inicial" },
            { "N", "sortear outras ilhas (Lapso Temporal)" },
            { "G", "inércia de espaço (continua deslizando)" },
            { "T", "congelar o tempo" },
            { "Z (segurar)", "zoom" },
            { "F", "esconder o painel" },
            { "Esc", "pausa / sair" },
        };

        static string Speed(float ms)
        {
            if (ms < 100f) return ms.ToString("0.0") + " m/s";
            if (ms < 1e6f) return ms.ToString("N0") + " m/s";
            return (ms / 1e6f).ToString("N1") + Loc.P(" mil km/s", " thousand km/s");
        }

        void SpectatorScreen()
        {
            var s = Spectator.Instance;
            if (s == null)
            {
                Dim(1f);
                Shadow(new Rect(0, H / 2 - 30, W, 60), Loc.T("Carregando ") + Loc.T(Spectator.MapName) + "...", bigLbl);
                return;
            }

            if (Spectator.Paused) { SpectatorPause(s); return; }
            if (!s.HudVisible) return;

            Fill(W / 2 - 2, H / 2 - 2, 4, 4, new Color(0f, 0f, 0f, 0.6f));
            Fill(W / 2 - 1, H / 2 - 1, 2, 2, Color.white);

            Fill(30, 30, 520, s.TimeFrozen || s.Inertia ? 186 : 160, new Color(0.03f, 0.04f, 0.06f, 0.6f));
            Shadow(new Rect(48, 40, 500, 34), Loc.T("ESPECTADOR  •  ") + Loc.T(Spectator.MapName), h2);
            string level = s.NearestLevel();
            Shadow(new Rect(48, 80, 500, 30), Loc.P("Velocidade: ", "Speed: ") + Speed(s.CurrentSpeed) + (s.BoostSeconds > 0f ? "   (Shift: x" + Mathf.Pow(2f, s.BoostSeconds / Spectator.BoostDoubling).ToString("N0") + ")" : ""), label);
            Vector3 p = s.transform.position;
            Shadow(new Rect(48, 110, 500, 26), (level.Length > 0 ? Loc.P("Nível mais perto: ", "Nearest level: ") + level + "   •   " : "") + "x " + p.x.ToString("0") + "  y " + p.y.ToString("0") + "  z " + p.z.ToString("0"), small);
            Shadow(new Rect(48, 134, 500, 26), Loc.T("Velocidade base ") + Speed(s.BaseSpeed) + Loc.T(" (roda do mouse)") + (s.LastView.Length > 0 ? "   •   " + s.LastView : ""), small);
            string flags = (s.Inertia ? Loc.T("INÉRCIA LIGADA   ") : "") + (s.TimeFrozen ? Loc.T("TEMPO CONGELADO") : "");
            if (flags.Length > 0) Shadow(new Rect(48, 160, 500, 26), flags, small, Accent);

            Shadow(new Rect(0, H - 50, W, 30), Loc.T("WASD voar  •  Espaço/Ctrl subir/descer  •  Shift acelerar  •  Roda velocidade  •  Q/E girar  •  1-4 vistas  •  Esc pausa  •  F esconder"), centerLbl, new Color(1f, 1f, 1f, 0.75f));
        }

        void SpectatorPause(Spectator s)
        {
            Dim(0.6f);
            float bw = 820f, x = W / 2 - bw / 2;
            GUILayout.BeginArea(new Rect(x, 110, bw, 860), box);
            GUILayout.Label(Loc.T("ESPECTADOR"), h1);
            GUILayout.Label(Loc.T(Spectator.MapName) + Loc.T("  •  modo ghost: sem colisão, sem gravidade e sem limite de velocidade."), small);
            GUILayout.Space(12);
            if (GUILayout.Button(Loc.T("CONTINUAR"), buttonOn, GUILayout.Height(52))) Spectator.Paused = false;
            GUILayout.Space(14);
            GUILayout.Label(Loc.T("CONTROLES"), h2);
            for (int i = 0; i < SpectatorKeys.GetLength(0); i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.T(SpectatorKeys[i, 0]), label, GUILayout.Width(220));
                GUILayout.Label(Loc.T(SpectatorKeys[i, 1]), label);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(10);
            GUILayout.Label(Loc.T("Sensibilidade: ") + GameSettings.Sensitivity.ToString("0.00"), label);
            float sens = GUILayout.HorizontalSlider(GameSettings.Sensitivity, 0.2f, 6f);
            if (Mathf.Abs(sens - GameSettings.Sensitivity) > 0.004f) GameSettings.Sensitivity = Mathf.Round(sens * 100f) / 100f;
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Loc.T("SAIR PARA O MENU"), button, GUILayout.Height(48))) Spectator.Exit();
            GUILayout.EndArea();
        }
    }
}
