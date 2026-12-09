using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Main menu: name and four buttons. HOSPEDAR asks which room: online (Unity Relay, browser and PC together) or
    /// Steam (PC only); ENTRAR asks the same and opens the code field (it joins by itself once the code is in). In the
    /// browser there is no Steam, so both go straight to the online room. CONTRA MÁQUINA (the same lobby as hosting,
    /// local only, with bots per team and EXPLORAR) and ARSENAL. On the right, the controls and the settings.
    /// </summary>
    public partial class GameUI
    {
        string steamError = "";
        string onlineCode = ""; // code of an online room (Unity Relay) being typed
        enum PlayStep { None, HostChoice, JoinChoice, JoinOnline, JoinSteam }
        PlayStep playStep;
        const string OnlineControl = "gs_onlinecode";
        Vector2 homeScroll, menuScroll;
        static readonly Loc.List AimModes = new Loc.List("Alternar", "Segurar");
        static readonly Loc.List OnOff = new Loc.List("Ligado", "Desligado");
        GUIStyle keyLbl, codeStyle, codeHint;

        static readonly string[,] ControlKeys =
        {
            { "W A S D", "mover" },
            { "Espaço (segurar)", "pular / bunny hop" },
            { NetBootstrap.IsBrowser ? "C" : "Ctrl ou C", "agachar" }, // in the browser Ctrl+W would close the tab
            { "Shift", "andar em silêncio" },
            { "Q / E", "inclinar; no ar, girar o corpo" },
            { "X (segurar)", "arpão: prende e puxa (3 cargas)" },
            { "Mouse 1", "atirar" },
            { "Mouse 2", "mirar / luneta" },
            { "R", "recarregar" },
            { "V", "modo de tiro (M60, P9)" },
            { "1 2 3 / roda", "trocar arma (3 = katana)" },
            { "B", "arsenal" },
            { "Tab", "placar" },
            { "F", "inspecionar a arma" },
            { "F / E (morto)", "ver como morreu / assumir o bot" },
            { "Esc", "pausa" },
        };

        const float MenuTop = 190f, MenuLeftW = 580f, MenuRightW = 500f;
        const string CodeControl = "gs_joincode";

        /// <summary>Tests: types a room code in ENTRAR (no join) and picks the language (never saved).</summary>
        public void TestMenu(string code, int language)
        {
            joinCode = code ?? "";
            playStep = joinCode.Length > 0 ? PlayStep.JoinSteam : PlayStep.None;
            GameSettings.LanguageOverride = language;
        }

        /// <summary>Tests: opens a step of the JOGAR panel (1 = room choice of HOSPEDAR, 2 = of ENTRAR).</summary>
        public void TestPlayStep(int step) => playStep = (PlayStep)step;

        /// <summary>Esc in the menu: clears the code being typed.</summary>
        void MenuBack()
        {
            steamError = "";
            joinCode = "";
            onlineCode = "";
            playStep = PlayStep.None;
            arsenalMenu = false;
            GUIUtility.keyboardControl = 0;
        }

        void MainMenu()
        {
            Dim(0.35f);
            if (arsenalMenu && !IntroSequence.Playing) { ArsenalPage(); return; }
            if (!IntroSequence.Playing) MenuLogo();
            if (keyLbl == null) keyLbl = Lbl(17, FontStyle.Bold, Color.white);
            var nb = NetBootstrap.I;
            // coming back from EXPLORAR (offline lobby): reopen the offline lobby with its settings. Done on Repaint, the
            // last event of the frame, so Layout and Repaint of this frame both draw the menu (IMGUI needs them to match)
            if (nb != null && nb.ReopenOffline && !Spectator.Active && nb.Net != null && !nb.Net.IsListening && !nb.Busy
                && SceneManager.GetActiveScene().name == MapInfo.MenuScene && Event.current.type == EventType.Repaint)
            {
                nb.ReopenOffline = false;
                nb.HostOffline();
            }
            HomePage();
            ControlsPanel();
        }

        bool SteamReady()
        {
            if (!SteamLobby.Initialized) SteamLobby.TryInit();
            steamError = SteamLobby.Initialized ? "" : SteamLobby.InitError;
            return SteamLobby.Initialized;
        }

        void StatusLines(NetBootstrap nb)
        {
            if (!string.IsNullOrEmpty(steamError)) { GUILayout.Space(10); GUILayout.Label(steamError, warn); }
            if (nb != null && !string.IsNullOrEmpty(nb.Status)) { GUILayout.Space(10); GUILayout.Label(nb.Status, warn); }
        }

        void HomePage()
        {
            var nb = NetBootstrap.I;
            GUILayout.BeginArea(new Rect(80, MenuTop, MenuLeftW, H - MenuTop - 60), box);
            homeScroll = GUILayout.BeginScrollView(homeScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.Label(Loc.T("Seu nome"), label);
            string n = GUILayout.TextField(nameField, 20, field);
            if (n != nameField) { nameField = n; GameSettings.PlayerName = n; }
            GUILayout.Space(26);
            GUILayout.Label(Loc.T("JOGAR"), h2);
            GUILayout.Space(6);
            GUI.enabled = nb != null && !nb.Busy;
            PlayButtons(nb);
            GUILayout.Space(10);
            if (GUILayout.Button(Loc.T("CONTRA MÁQUINA"), button, GUILayout.Height(66))) { steamError = ""; GUIUtility.keyboardControl = 0; nb.HostOffline(); }
            GUI.enabled = true;
            GUILayout.Space(10);
            if (GUILayout.Button(Loc.T("ARSENAL"), button, GUILayout.Height(56))) { GUIUtility.keyboardControl = 0; arsenalMenu = true; }
            StatusLines(nb);
            GUILayout.FlexibleSpace();
            LanguageRow();
            GUILayout.Space(14);
            if (!NetBootstrap.IsBrowser && GUILayout.Button(Loc.T("SAIR DO JOGO"), button, GUILayout.Height(46))) Application.Quit();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>
        /// HOSPEDAR and ENTRAR. On the PC each one first asks the kind of room: online (Unity Relay: browser and PC play
        /// together, the code has letters) or Steam (PC only, friends list, 6 digits). The browser has no Steam: HOSPEDAR
        /// creates the online room at once and ENTRAR is the code field.
        /// </summary>
        void PlayButtons(NetBootstrap nb)
        {
            bool browser = NetBootstrap.IsBrowser;
            if (GUILayout.Button(Loc.T("HOSPEDAR"), buttonOn, GUILayout.Height(66)))
            {
                steamError = "";
                GUIUtility.keyboardControl = 0;
                if (browser) nb.HostRelay();
                else playStep = playStep == PlayStep.HostChoice ? PlayStep.None : PlayStep.HostChoice;
            }
            if (playStep == PlayStep.HostChoice && !browser)
            {
                if (ChoiceButtons(out bool online))
                {
                    playStep = PlayStep.None;
                    if (online) nb.HostRelay();
                    else if (SteamReady()) nb.HostSteam();
                }
            }
            GUILayout.Space(10);
            if (browser) { OnlineCodeField(nb, 66f); return; }
            if (playStep == PlayStep.JoinOnline) { OnlineCodeField(nb, 66f); return; }
            if (playStep == PlayStep.JoinSteam) { JoinCodeField(nb); return; }
            if (GUILayout.Button(Loc.T("ENTRAR"), button, GUILayout.Height(66)))
            {
                steamError = "";
                GUIUtility.keyboardControl = 0;
                playStep = playStep == PlayStep.JoinChoice ? PlayStep.None : PlayStep.JoinChoice;
            }
            if (playStep == PlayStep.JoinChoice && ChoiceButtons(out bool joinOnline))
            {
                playStep = joinOnline ? PlayStep.JoinOnline : PlayStep.JoinSteam;
                GUI.FocusControl(joinOnline ? OnlineControl : CodeControl);
            }
        }

        /// <summary>The two kinds of room, side by side under the button that asked. True once one is clicked.</summary>
        GUIStyle choiceBtn;
        bool ChoiceButtons(out bool online)
        {
            // two-line labels: little padding so the second line is not clipped
            if (choiceBtn == null) choiceBtn = new GUIStyle(button) { padding = new RectOffset(6, 6, 2, 2), wordWrap = false };
            online = false;
            bool picked = false;
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Space(24);
            if (GUILayout.Button(Loc.T("SALA ONLINE\n(navegador)"), choiceBtn, GUILayout.Height(64))) { online = true; picked = true; }
            GUILayout.Space(10);
            if (GUILayout.Button(Loc.T("SALA STEAM\n(somente PC)"), choiceBtn, GUILayout.Height(64))) { online = false; picked = true; }
            GUILayout.EndHorizontal();
            return picked;
        }

        /// <summary>The code of an online room: letters and digits, joins by itself at 6 characters (or on Enter).</summary>
        void OnlineCodeField(NetBootstrap nb, float h)
        {
            EnsureCodeStyles();
            var r = GUILayoutUtility.GetRect(10f, h, GUILayout.ExpandWidth(true), GUILayout.Height(h));
            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                         && GUI.GetNameOfFocusedControl() == OnlineControl;
            string before = onlineCode;
            GUI.SetNextControlName(OnlineControl);
            string typed = GUI.TextField(r, onlineCode, 16, codeStyle);
            var sb = new System.Text.StringBuilder(8);
            foreach (char ch in typed) if (char.IsLetterOrDigit(ch) && sb.Length < 8) sb.Append(char.ToUpperInvariant(ch));
            onlineCode = sb.ToString();
            bool focused = GUI.GetNameOfFocusedControl() == OnlineControl;
            if (onlineCode.Length == 0)
            {
                var c = GUI.color;
                if (focused) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(r, focused ? Loc.T("DIGITE O CÓDIGO DA SALA") : NetBootstrap.IsBrowser ? Loc.T("ENTRAR") : Loc.T("CÓDIGO DA SALA ONLINE"), codeHint);
                GUI.color = c;
            }
            if (nb != null && !nb.Busy && ((onlineCode != before && onlineCode.Length == 6) || (enter && onlineCode.Length >= 4)))
            {
                steamError = "";
                nb.JoinRelay(onlineCode);
            }
        }

        /// <summary>ENTRAR: a field that looks like the other buttons; click it, type the 6-digit room code and it joins.</summary>
        void JoinCodeField(NetBootstrap nb)
        {
            EnsureCodeStyles();
            var r = GUILayoutUtility.GetRect(10f, 66f, GUILayout.ExpandWidth(true), GUILayout.Height(66));
            JoinCodeBody(nb, r);
        }

        void EnsureCodeStyles()
        {
            if (codeStyle == null)
            {
                codeStyle = new GUIStyle(button) { alignment = TextAnchor.MiddleCenter, fontSize = 34, fontStyle = FontStyle.Bold };
                codeStyle.focused.background = buttonOn.normal.background;
                codeStyle.focused.textColor = Color.white;
                codeStyle.onFocused = codeStyle.focused;
                codeHint = new GUIStyle(button) { alignment = TextAnchor.MiddleCenter };
                codeHint.normal.background = codeHint.hover.background = codeHint.active.background = null;
            }
        }

        void JoinCodeBody(NetBootstrap nb, Rect r)
        {
            string before = joinCode;
            GUI.SetNextControlName(CodeControl);
            string typed = GUI.TextField(r, joinCode, 16, codeStyle);
            var sb = new System.Text.StringBuilder(SteamLobby.CodeLength);
            foreach (char ch in typed) if (ch >= '0' && ch <= '9' && sb.Length < SteamLobby.CodeLength) sb.Append(ch);
            joinCode = sb.ToString();
            bool focused = GUI.GetNameOfFocusedControl() == CodeControl;
            if (joinCode.Length == 0)
            {
                var c = GUI.color;
                if (focused) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(r, focused ? Loc.T("DIGITE O CÓDIGO DA SALA") : Loc.T("CÓDIGO DA SALA STEAM"), codeHint);
                GUI.color = c;
            }
            else if (joinCode.Length < SteamLobby.CodeLength)
                GUI.Label(new Rect(r.xMax - 90, r.y, 80, r.height), joinCode.Length + "/" + SteamLobby.CodeLength, rightSmall);
            if (joinCode != before && joinCode.Length == SteamLobby.CodeLength && nb != null && !nb.Busy)
            {
                steamError = "";
                if (SteamReady()) nb.JoinSteamCode(joinCode);
            }
        }

        void ControlsPanel()
        {
            float rw = Mathf.Min(MenuRightW, W - MenuLeftW - 240f);
            if (rw < 380f) return;
            GUILayout.BeginArea(new Rect(W - rw - 80f, MenuTop, rw, H - MenuTop - 60), box);
            // controls + settings are taller than small screens: the panel scrolls (mouse wheel or the bar)
            menuScroll = GUILayout.BeginScrollView(menuScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.Label(Loc.T("CONTROLES"), h2);
            GUILayout.Space(4);
            for (int i = 0; i < ControlKeys.GetLength(0); i++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Loc.T(ControlKeys[i, 0]), keyLbl, GUILayout.Width(170));
                GUILayout.Label(Loc.T(ControlKeys[i, 1]), small);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(16);
            GUILayout.Label(Loc.T("CONFIGURAÇÕES"), h2);
            SettingsBlock();
            GUILayout.Space(8);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Language: Portuguese (Brazil) or English (US), applied at once.</summary>
        void LanguageRow()
        {
            GUILayout.Label(Loc.T("IDIOMA"), h2);
            int lang = GUILayout.Toolbar(Mathf.Clamp(GameSettings.Language, 0, 1), LanguageNames.Items, button, GUILayout.Height(44));
            if (lang != GameSettings.Language) GameSettings.Language = lang;
        }

        void SettingsBlock()
        {
            GUILayout.Label(Loc.T("Sensibilidade: ") + GameSettings.Sensitivity.ToString("0.00"), label);
            float s = GUILayout.HorizontalSlider(GameSettings.Sensitivity, 0.2f, 6f);
            if (Mathf.Abs(s - GameSettings.Sensitivity) > 0.004f) GameSettings.Sensitivity = Mathf.Round(s * 100f) / 100f;
            GUILayout.Space(8);
            GUILayout.Label(Loc.T("FOV: ") + Mathf.RoundToInt(GameSettings.FovCS), label);
            float f = GUILayout.HorizontalSlider(GameSettings.FovCS, 75f, 110f);
            if (Mathf.Abs(f - GameSettings.FovCS) > 0.4f) GameSettings.FovCS = Mathf.Round(f);
            GUILayout.Space(8);
            GUILayout.Label(Loc.T("Volume: ") + Mathf.RoundToInt(GameSettings.Volume * 100f) + "%", label);
            float v = GUILayout.HorizontalSlider(GameSettings.Volume, 0f, 1f);
            if (Mathf.Abs(v - GameSettings.Volume) > 0.005f) GameSettings.Volume = v;
            GUILayout.Space(8);
            GUILayout.Label(Loc.T("Música: ") + Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%", label);
            float mv = GUILayout.HorizontalSlider(GameSettings.MusicVolume, 0f, 1f);
            if (Mathf.Abs(mv - GameSettings.MusicVolume) > 0.005f) GameSettings.MusicVolume = mv;
            GUILayout.Space(10);
            // Mira: Alternar (click toggles) or Segurar (hold); Exibir FPS: Ligado / Desligado, same buttons as the language
            GUILayout.Label(Loc.T("Mira"), label);
            int aim = GUILayout.Toolbar(GameSettings.AdsToggle ? 0 : 1, AimModes.Items, button, GUILayout.Height(36));
            if ((aim == 0) != GameSettings.AdsToggle) GameSettings.AdsToggle = aim == 0;
            GUILayout.Space(8);
            GUILayout.Label(Loc.T("Exibir FPS"), label);
            int fps = GUILayout.Toolbar(GameSettings.ShowFps ? 0 : 1, OnOff.Items, button, GUILayout.Height(36));
            if ((fps == 0) != GameSettings.ShowFps) GameSettings.ShowFps = fps == 0;
            GUILayout.Space(8);
            GUILayout.Label(Loc.T("Gráficos"), label);
            int g = GUILayout.Toolbar(GameSettings.Graphics, GraphicsNames, button, GUILayout.Height(32));
            if (g != GameSettings.Graphics) GameSettings.Graphics = g;
            CrosshairButton();
        }
    }
}
