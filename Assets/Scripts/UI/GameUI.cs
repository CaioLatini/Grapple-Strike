using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>All UI (IMGUI, resolution independent at a 1080p virtual canvas): menu, lobby, HUD, scoreboard, arsenal, pause.</summary>
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I;
        public static bool InputBlocked = true;

        bool pauseOpen, loadoutOpen;
        /// <summary>Tests: keeps the scoreboard open (as if Tab were held).</summary>
        public static bool ShowScoreboard;
        GUIStyle countdownStyle, teamTitle;

        GUIStyle CountdownStyle()
        {
            if (countdownStyle == null) countdownStyle = new GUIStyle(h1Center()) { fontSize = Mathf.RoundToInt(h1Center().fontSize * 2.6f) };
            return countdownStyle;
        }
        int lastScreen;
        string nameField, joinCode = "";
        float sc, W;
        const float H = 1080f;

        GUIStyle title, h1, h2, label, small, warn, button, buttonOn, box, field, centerLbl, bigLbl, hpLbl, ammoLbl, rightSmall, feedLbl;
        Texture2D white, scopeTex;

        struct KillEntry { public string a, v; public int at, vt, w; public bool head, wall; public float time; }
        struct ScoreRow { public string name; public int team, kills, deaths; public bool dead; }
        static readonly List<KillEntry> kills = new List<KillEntry>();
        static int killsAdded;
        static string annBig = "", annSmall = "";
        static float annUntil, annStart;

        float hitTime = -10f;
        bool hitHead, hitKill;
        readonly List<Vector3> dmgFrom = new List<Vector3>();
        readonly List<float> dmgTime = new List<float>();

        void Awake()
        {
            I = this;
            nameField = GameSettings.PlayerName;
        }

        public static void Announce(string big, string sub, float dur)
        {
            annBig = big;
            annSmall = sub;
            annStart = Time.time;
            annUntil = Time.time + dur;
        }

        public static void AddKill(string a, string v, int at, int vt, int w, bool head, bool wall = false)
        {
            kills.Add(new KillEntry { a = a, v = v, at = at, vt = vt, w = w, head = head, wall = wall, time = Time.time });
            killsAdded++;
            if (kills.Count > 6) kills.RemoveAt(0);
        }

        public void ShowHitmarker(bool head, bool kill)
        {
            hitTime = Time.time;
            hitHead = head;
            hitKill = kill;
        }

        public void ShowDamage(Vector3 from)
        {
            dmgFrom.Add(from);
            dmgTime.Add(Time.time);
        }

        bool loadoutAutoOpened;

        /// <summary>Tests: opens or closes the arsenal.</summary>
        public void TestLoadout(bool open) { loadoutOpen = open; loadoutAutoOpened = false; }

        public void OpenLoadoutAuto()
        {
            loadoutOpen = true;
            loadoutAutoOpened = true;
            pauseOpen = false;
        }

        static bool Connected
        {
            get
            {
                var nb = NetBootstrap.I;
                var nm = nb != null ? nb.Net : null;
                return nm != null && (nm.IsServer || nm.IsConnectedClient);
            }
        }

        void Update()
        {
            CountFps();
            ArsenalViewer.Tick(Time.unscaledDeltaTime); // the Arsenal's 3D view lives only while that page is drawn
            if (Spectator.Active)
            {
                // spectator mode: no match, the ghost camera reads the mouse while it is not paused
                pauseOpen = loadoutOpen = crosshairOpen = false;
                InputBlocked = true;
                bool free = Spectator.Instance != null && !Spectator.Paused;
                SetCursor(free, !free);
                return;
            }
            var gs = GameState.Instance;
            bool inMatch = Connected && gs != null && gs.InMatch && PlayerAvatar.Local != null;
            int screen = inMatch ? 2 : Connected ? 1 : 0;
            if (screen != lastScreen) { lastScreen = screen; crosshairOpen = false; arsenalMenu = false; steamError = ""; } // menu -> lobby -> match
            if (screen == 0 && arsenalMenu) WeaponThumbs.Ensure();
            if (screen == 0 && Input.GetKeyDown(KeyCode.Escape)) { if (crosshairOpen) crosshairOpen = false; else MenuBack(); }
            if (inMatch)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (crosshairOpen) crosshairOpen = false;
                    else if (loadoutOpen) loadoutOpen = false;
                    else pauseOpen = !pauseOpen;
                }
                if (Input.GetKeyDown(KeyCode.B) && !pauseOpen) { loadoutOpen = !loadoutOpen; loadoutAutoOpened = false; }
                // dead: E takes over an allied bot (the one being watched, else the nearest)
                if (Input.GetKeyDown(KeyCode.E) && !pauseOpen && !loadoutOpen)
                {
                    var me = PlayerAvatar.Local;
                    var bot = TakeoverCandidate(gs, me);
                    if (bot != null) me.RequestTakeoverRpc(bot.NetworkObjectId);
                }
                if (loadoutAutoOpened && gs.CurrentPhase == MatchPhase.Live) { loadoutOpen = false; loadoutAutoOpened = false; }
            }
            else
            {
                pauseOpen = false;
                loadoutOpen = false;
            }
            if (loadoutOpen && !WeaponThumbs.Ready) WeaponThumbs.Ensure(); // weapon pictures, once (not inside OnGUI)
            InputBlocked = !inMatch || pauseOpen || loadoutOpen;
            bool lockCursor = inMatch && !pauseOpen && !loadoutOpen;
            SetCursor(lockCursor, !lockCursor && (!IntroSequence.Playing || IntroSequence.MenuVisible));

            for (int i = kills.Count - 1; i >= 0; i--) if (Time.time - kills[i].time > 7f) kills.RemoveAt(i);
            for (int i = dmgTime.Count - 1; i >= 0; i--) if (Time.time - dmgTime[i] > 1.3f) { dmgTime.RemoveAt(i); dmgFrom.RemoveAt(i); }
        }

        /// <summary>Changes the cursor only when needed (setting it every frame makes it flicker on some systems).</summary>
        static void SetCursor(bool locked, bool visible)
        {
            var mode = locked ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible != visible) Cursor.visible = visible;
        }

        // ======================= styles =======================

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static readonly Color Accent = new Color(1f, 0.55f, 0.15f);

        void Styles()
        {
            if (title != null) return;
            white = Tex(Color.white);
            scopeTex = MakeScope();
            var panel = Tex(new Color(0.05f, 0.06f, 0.08f, 0.88f));
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(22, 22, 18, 18) };
            box.normal.background = panel;
            title = Lbl(64, FontStyle.Bold, Color.white);
            h1 = Lbl(36, FontStyle.Bold, Color.white);
            h2 = Lbl(24, FontStyle.Bold, Accent);
            label = Lbl(20, FontStyle.Normal, Color.white);
            small = Lbl(16, FontStyle.Normal, new Color(0.75f, 0.78f, 0.82f));
            small.wordWrap = true;
            warn = Lbl(17, FontStyle.Bold, new Color(1f, 0.6f, 0.4f));
            warn.wordWrap = true;
            centerLbl = Lbl(22, FontStyle.Bold, Color.white);
            centerLbl.alignment = TextAnchor.MiddleCenter;
            bigLbl = Lbl(56, FontStyle.Bold, Color.white);
            bigLbl.alignment = TextAnchor.MiddleCenter;
            hpLbl = Lbl(60, FontStyle.Bold, Color.white);
            ammoLbl = Lbl(60, FontStyle.Bold, Color.white);
            ammoLbl.alignment = TextAnchor.LowerRight;
            rightSmall = Lbl(20, FontStyle.Bold, Color.white);
            rightSmall.alignment = TextAnchor.MiddleRight;
            feedLbl = Lbl(18, FontStyle.Bold, Color.white);
            feedLbl.richText = true;
            feedLbl.alignment = TextAnchor.MiddleRight;

            button = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold, padding = new RectOffset(14, 14, 10, 10) };
            button.normal.background = Tex(new Color(0.17f, 0.19f, 0.23f));
            button.hover.background = Tex(new Color(0.27f, 0.3f, 0.36f));
            button.active.background = Tex(Accent * 0.8f);
            button.onNormal.background = Tex(Accent * 0.85f);
            button.onHover.background = Tex(Accent);
            button.onActive.background = Tex(Accent);
            foreach (var st in new[] { button.normal, button.hover, button.active, button.onNormal, button.onHover, button.onActive }) st.textColor = Color.white;
            buttonOn = new GUIStyle(button);
            buttonOn.normal.background = Tex(Accent * 0.85f);
            buttonOn.hover.background = Tex(Accent);

            field = new GUIStyle(GUI.skin.textField) { fontSize = 22, padding = new RectOffset(10, 10, 8, 8) };
            field.normal.background = Tex(new Color(0.12f, 0.13f, 0.16f));
            field.focused.background = Tex(new Color(0.16f, 0.17f, 0.21f));
            field.hover.background = field.focused.background;
            field.normal.textColor = field.focused.textColor = field.hover.textColor = Color.white;
        }

        static GUIStyle Lbl(int size, FontStyle fs, Color c)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = fs };
            s.normal.textColor = c;
            return s;
        }

        static Texture2D MakeScope()
        {
            const int N = 512;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - 0.47f) / 0.012f);
                    px[y * N + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        void Fill(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), white);
            GUI.color = old;
        }

        void Shadow(Rect r, string text, GUIStyle st, Color? color = null)
        {
            var old = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, st);
            st.normal.textColor = color ?? old;
            GUI.Label(r, text, st);
            st.normal.textColor = old;
        }

        /// <summary>Checkbox with a visible on/off state.</summary>
        bool Check(Rect r, bool on, string text)
        {
            float s = 22f, by = r.y + (r.height - s) * 0.5f;
            bool v = GUI.Toggle(r, on, GUIContent.none, GUIStyle.none);
            Fill(r.x, by, s, s, new Color(1f, 1f, 1f, 0.35f));
            Fill(r.x + 2, by + 2, s - 4, s - 4, new Color(0.1f, 0.11f, 0.14f));
            if (on) Fill(r.x + 5, by + 5, s - 10, s - 10, Accent);
            GUI.Label(new Rect(r.x + s + 10, r.y, r.width - s - 10, r.height), text, label);
            return v;
        }

        bool Check(bool on, string text) => Check(GUILayoutUtility.GetRect(new GUIContent(text), label, GUILayout.Height(30)), on, text);

        static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ======================= root =======================

        void OnGUI()
        {
            Styles();
            // Opening: the menu is drawn behind the dark screen while it loads (so fonts are ready and the logo moves
            // smoothly later), then hidden, then visible under the moving logo. Not clickable until the opening ends.
            if (IntroSequence.Playing && (!(IntroSequence.MenuVisible || IntroSequence.Now < 0f) || (Event.current.type != EventType.Repaint && Event.current.type != EventType.Layout))) return;
            sc = Screen.height / H;
            W = Screen.width / sc;
            GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
            Screens();
            if (GameSettings.ShowFps) FpsCounter();
        }

        // ---- FPS counter (Configurações > Exibir FPS): frames counted over half a second, drawn top left
        int fpsFrames, fpsShown;
        float fpsClock;
        string fpsText = "";

        void CountFps()
        {
            fpsFrames++;
            fpsClock += Time.unscaledDeltaTime;
            if (fpsClock < 0.5f) return;
            fpsShown = Mathf.RoundToInt(fpsFrames / fpsClock);
            fpsText = fpsShown + " FPS";
            fpsFrames = 0;
            fpsClock = 0f;
        }

        void FpsCounter()
        {
            if (Event.current.type != EventType.Repaint || fpsText.Length == 0) return;
            var st = Aligned(small, TextAnchor.MiddleLeft, true);
            Color c = fpsShown >= 100 ? new Color(0.55f, 1f, 0.55f) : fpsShown >= 50 ? new Color(1f, 0.9f, 0.45f) : new Color(1f, 0.5f, 0.4f);
            Fill(8, 6, 96, 26, new Color(0f, 0f, 0f, 0.55f));
            Shadow(new Rect(16, 6, 90, 26), fpsText, st, c);
        }

        void Screens()
        {
            var gs = GameState.Instance;

            if (Spectator.Active) { SpectatorScreen(); return; }

            // The configurator replaces the screen behind it, so clicks never reach hidden buttons.
            if (!Connected)
            {
                if (crosshairOpen) CrosshairEditor();
                else MainMenu();
                return;
            }
            if (gs == null) { Dim(0.5f); Shadow(new Rect(0, H / 2 - 30, W, 60), Loc.T("Conectando..."), bigLbl); return; }
            switch (gs.CurrentPhase)
            {
                case MatchPhase.Lobby: Lobby(gs); return;
                case MatchPhase.Loading: Loading(gs); return;
            }
            Hud(gs);
            bool highlight = KillReplay.Instance != null && KillReplay.Instance.IsHighlight;
            if (Input.GetKey(KeyCode.Tab) || ShowScoreboard || (gs.CurrentPhase == MatchPhase.MatchEnd && !highlight)) Scoreboard(gs);
            if (loadoutOpen) Loadout(gs);
            if (pauseOpen && crosshairOpen) CrosshairEditor();
            else if (pauseOpen) Pause(gs);
        }

        void Dim(float a) => Fill(0, 0, W, H, new Color(0f, 0f, 0f, a));

        static readonly Loc.List ModeTabs = new Loc.List("Eliminação", "Mata-mata", "Equipe", "Conquista");
        readonly List<float> pendingTimers = new List<float>(8);
        readonly List<ScoreRow> scoreRows = new List<ScoreRow>(24);
        static readonly Loc.List BotNames = new Loc.List(BotProfile.Names);
        static readonly Loc.List LanguageNames = new Loc.List("PORTUGUÊS", "ENGLISH");
        static readonly Loc.List GraphicsList = new Loc.List("Baixo", "Médio", "Alto", "Ultra");
        static string[] GraphicsNames => GraphicsList.Items;

        // ======================= main menu =======================

        static Texture2D logoRing, logoHook, logoWord;

        static bool LoadLogo()
        {
            if (logoRing == null) logoRing = Resources.Load<Texture2D>("Branding/emblem_ring");
            if (logoHook == null) logoHook = Resources.Load<Texture2D>("Branding/emblem_hook");
            if (logoWord == null) logoWord = Resources.Load<Texture2D>("Branding/wordmark");
            return logoRing != null && logoHook != null && logoWord != null;
        }

        /// <summary>Where the logo sits in the menu (1080p canvas). The opening ends exactly here.</summary>
        public static void MenuLogoRects(out Rect emblem, out Rect word)
        {
            emblem = new Rect(72f, 34f, 144f, 144f);
            word = new Rect(218f, 46f, LoadLogo() ? 92f * logoWord.width / logoWord.height : 800f, 92f);
        }

        void MenuLogo()
        {
            MenuLogoRects(out var e, out var w);
            if (!LoadLogo()) { Shadow(new Rect(80f, 60f, 1000, 80), Loc.T("GRAPPLE STRIKE"), title); return; }
            GUI.DrawTexture(e, logoRing);
            GUI.DrawTexture(e, logoHook);
            GUI.DrawTexture(w, logoWord);
        }

        // ======================= lobby =======================

        void Lobby(GameState gs)
        {
            var nb = NetBootstrap.I;
            bool host = nb.Net != null && nb.Net.IsServer;
            bool offline = nb.Offline;
            Dim(0.4f);
            Shadow(new Rect(80, 40, 1200, 80), offline ? Loc.T("CONTRA MÁQUINA") : Loc.T("LOBBY"), title);

            string info = "";
            if (nb.Mode == NetBootstrap.ConnMode.Relay || nb.Mode == NetBootstrap.ConnMode.Steam) info = Loc.T("CÓDIGO DA SALA:") + "   " + nb.RoomCode;
            else if (nb.Mode == NetBootstrap.ConnMode.Direct) info = host ? Loc.T("IP DIRETO:") + "   " + nb.DirectInfo : Loc.T("Conectado via IP direto");
            else if (nb.Mode == NetBootstrap.ConnMode.Web) info = host ? Loc.T("NAVEGADOR:") + "   " + nb.DirectInfo : Loc.T("Conectado ao PC pela rede");
            if (host && nb.Mode == NetBootstrap.ConnMode.Relay && NetBootstrap.IsBrowser)
                GUI.Label(new Rect(84, 160, 1100, 26), Loc.T("Você hospeda pelo navegador: mantenha esta aba aberta e visível. Em segundo plano, a partida trava para todos."), warn);
            else if (offline) info = Loc.T("Partida local: só você e os bots.");
            Shadow(new Rect(84, 120, 1100, 40), info, h2);
            bool copyable = (nb.Mode == NetBootstrap.ConnMode.Relay || nb.Mode == NetBootstrap.ConnMode.Steam) && !string.IsNullOrEmpty(nb.RoomCode);
            if (copyable && GUI.Button(new Rect(84 + 470, 116, 150, 42), Loc.T("COPIAR"), button))
                GUIUtility.systemCopyBuffer = nb.RoomCode;
            if (nb.Mode == NetBootstrap.ConnMode.Steam && GUI.Button(new Rect(84 + 640, 116, 280, 42), Loc.T("CONVIDAR AMIGOS"), buttonOn))
                SteamLobby.I.InviteFriends();

            // left: the two teams (always 10 slots each) and the mode; right: the maps of the mode and the start button
            float top = 190f, teamW = 430f, gap = 24f, leftW = 2 * teamW + gap, teamH = 470f;
            for (int t = 0; t < 2; t++) TeamPanel(gs, host, t, new Rect(80 + t * (teamW + gap), top, teamW, teamH));

            ModePanel(gs, host, new Rect(80, top + teamH + 16f, leftW, H - top - teamH - 16f - 125f));

            float sx = 80 + leftW + 30f;
            float sw = Mathf.Max(480f, W - sx - 80f);
            var right = new Rect(sx, top, sw, H - top - 125f);
            GUI.Box(right, "", box);
            GUI.Label(new Rect(right.x + 22, right.y + 16, sw - 44, 34), Loc.T("MAPA") + (gs.Mode == GameMode.Conquista ? "   •   " + Loc.T("só mapas com zonas") : ""), h2);
            var show = MapsFor(gs.Mode, MapInfo.Maps.Length);
            float bottomH = 140f;
            var grid = new Rect(right.x + 22, right.y + 62, sw - 44, right.height - 62 - bottomH);
            int pick = MapGrid(grid, MapInfo.Maps, show, gs.mapIndex.Value, host, show.Count <= 4 ? 2 : 3);
            if (host && pick >= 0 && pick != gs.mapIndex.Value) gs.mapIndex.Value = (byte)pick;

            float by = right.yMax - bottomH + 8f;
            bool anyBots = gs.botsTeam0.Value + gs.botsTeam1.Value > 0;
            if (anyBots)
            {
                GUI.Label(new Rect(right.x + 22, by + 4, 200, 34), Loc.T("Bots:"), label);
                if (host)
                {
                    int sk = GUI.Toolbar(new Rect(right.x + 100, by, Mathf.Min(480f, sw - 140f), 44), gs.botSkill.Value, BotNames.Items, button);
                    if (sk != gs.botSkill.Value) gs.botSkill.Value = (byte)sk;
                }
                else GUI.Label(new Rect(right.x + 100, by, 300, 34), Loc.T(BotProfile.Names[Mathf.Clamp(gs.botSkill.Value, 0, 2)]), label);
            }
            bool can = gs.CanStart(out string reason);
            var startR = new Rect(right.x + 22, right.yMax - 22 - 64, sw - 44, 64);
            if (host)
            {
                var goR = startR;
                if (offline)
                {
                    // offline: EXPLORAR (free camera on the selected map) next to the start button
                    goR.width -= 260f;
                    var exR = new Rect(goR.xMax + 16f, startR.y, 244f, startR.height);
                    var map = MapInfo.Maps[Mathf.Clamp(gs.mapIndex.Value, 0, MapInfo.Maps.Length - 1)];
                    if (GUI.Button(exR, Loc.T("EXPLORAR"), button)) nb.ExploreFromOffline(map.scene, map.name);
                }
                GUI.enabled = can;
                string go = offline && !anyBots ? Loc.T("INICIAR TREINO") : Loc.T("INICIAR PARTIDA");
                if (GUI.Button(goR, go, buttonOn)) gs.ServerStartMatch();
                GUI.enabled = true;
                if (!can) GUI.Label(new Rect(startR.x, startR.y - 30, startR.width, 28), Loc.T(reason), warn);
                else if (offline && !anyBots) GUI.Label(new Rect(startR.x, startR.y - 30, startR.width, 28), Loc.T("Sem bots: treino livre no mapa."), small);
            }
            else
            {
                Shadow(new Rect(startR.x, startR.y, startR.width, 64), Loc.T("Aguardando o host iniciar..."), h1Center(), Accent);
                if (!can) GUI.Label(new Rect(startR.x, startR.y - 30, startR.width, 28), Loc.T(reason), small);
            }

            if (GUI.Button(new Rect(80, H - 110, 280, 56), offline ? Loc.T("VOLTAR") : Loc.T("SAIR DA SALA"), button)) nb.Leave();
        }

        /// <summary>Lobby (host, online or offline): − N + bots of one team (0 up to the free slots).</summary>
        void BotCounter(GameState gs, int t, Rect r, int humans)
        {
            int max = Mathf.Max(0, GameState.MaxTeamSize - humans);
            int cur = t == 0 ? gs.botsTeam0.Value : gs.botsTeam1.Value;
            int v = Mathf.Min(cur, max);
            if (GUI.Button(new Rect(r.x, r.y, 40, r.height), "−", button)) v = Mathf.Max(0, v - 1);
            GUI.Label(new Rect(r.x + 40, r.y, 44, r.height), v.ToString(), centerLbl);
            if (GUI.Button(new Rect(r.x + 84, r.y, 40, r.height), "+", button)) v = Mathf.Min(max, v + 1);
            if (v != cur) { if (t == 0) gs.botsTeam0.Value = (byte)v; else gs.botsTeam1.Value = (byte)v; }
        }

        readonly Vector2[] teamScroll = new Vector2[2];
        readonly List<PlayerSession> teamList = new List<PlayerSession>(16);

        /// <summary>Lobby: one team, x/10 with its BOTS box (host), the players and, with bots on, the slots they will take.</summary>
        void TeamPanel(GameState gs, bool host, int t, Rect r)
        {
            GUI.Box(r, "", box);
            Fill(r.x, r.y, r.width, 6, AvatarVisuals.TeamColor(t));
            int count = PlayerSession.CountTeam(t);
            bool offline = NetBootstrap.I.Offline;
            int bots = Mathf.Min(t == 0 ? gs.botsTeam0.Value : gs.botsTeam1.Value, Mathf.Max(0, GameState.MaxTeamSize - count));
            if (teamTitle == null) teamTitle = new GUIStyle(h1) { wordWrap = false, clipping = TextClipping.Clip };
            // row 1: team name and how many slots are taken; row 2: the bots of this team (host sets them)
            GUI.Label(new Rect(r.x + 22, r.y + 14, r.width - 44, 44), AvatarVisuals.TeamName(t) + "  " + (count + bots) + "/" + GameState.MaxTeamSize, teamTitle);
            GUI.Label(new Rect(r.x + 22, r.y + 64, 120, 38), Loc.T("BOTS"), Aligned(label, TextAnchor.MiddleLeft, true));
            if (host) BotCounter(gs, t, new Rect(r.x + 120, r.y + 63, 124, 40), count);
            else GUI.Label(new Rect(r.x + 120, r.y + 64, 120, 38), bots.ToString(), Aligned(label, TextAnchor.MiddleLeft, true));

            var list = teamList; list.Clear();
            foreach (var s in PlayerSession.All) if (s != null && s.team.Value == t) list.Add(s);
            var me = PlayerSession.Local;
            bool joinBtn = me != null && me.team.Value != t;
            var view = new Rect(r.x + 14, r.y + 114, r.width - 28, r.height - 114 - (joinBtn ? 78 : 16));
            int rows = list.Count + bots;
            // rows shrink so a full team of 10 fits; below 30 px the list scrolls instead
            float rowH = rows > 0 ? Mathf.Clamp(Mathf.Floor(view.height / rows), 30f, 44f) : 44f;
            var rowStyle = Aligned(RichLabel(), TextAnchor.MiddleLeft, true);
            var botStyle = Aligned(small, TextAnchor.MiddleLeft, true);
            var content = new Rect(0, 0, view.width - (rows * rowH > view.height ? 18 : 0), rows * rowH);
            teamScroll[t] = GUI.BeginScrollView(view, teamScroll[t], content, false, false);
            float yy = 0f;
            foreach (var s in list)
            {
                string tag = (s.IsHostPlayer ? Loc.T("  ★ host") : "") + (s == PlayerSession.Local ? Loc.T("  (você)") : "");
                Fill(4, yy, content.width - 8, rowH - 6, new Color(1f, 1f, 1f, s == PlayerSession.Local ? 0.12f : 0.06f));
                GUI.Label(new Rect(16, yy, content.width - 24, rowH - 6), s.Name + "<color=#999999>" + tag + "</color>", rowStyle);
                yy += rowH;
            }
            for (int i = 0; i < bots; i++)
            {
                Fill(4, yy, content.width - 8, rowH - 6, new Color(1f, 1f, 1f, 0.025f));
                GUI.Label(new Rect(16, yy, content.width - 24, rowH - 6), Loc.T("BOT  •  ") + Loc.T(BotProfile.Names[Mathf.Clamp(gs.botSkill.Value, 0, BotProfile.Names.Length - 1)]), botStyle);
                yy += rowH;
            }
            GUI.EndScrollView();
            if (joinBtn && GUI.Button(new Rect(r.x + 22, r.yMax - 66, r.width - 44, 50), Loc.T("ENTRAR EM ") + AvatarVisuals.TeamName(t), button))
                me.RequestTeamRpc(t);
        }

        /// <summary>Lobby: game mode (host picks) and that mode's settings.</summary>
        bool modePanelHost;
        void ModePanel(GameState gs, bool host, Rect area)
        {
            // IMGUI layout needs the same controls in Layout and Repaint: the host flag can flip in between (back from
            // exploring a map), so it only changes on Layout
            if (Event.current.type == EventType.Layout) modePanelHost = host;
            host = modePanelHost;
            GUILayout.BeginArea(area, box);
            GUILayout.Label(Loc.T("MODO DE JOGO"), h2);
            int cur = (int)gs.Mode;
            if (host)
            {
                int m = GUILayout.Toolbar(cur, ModeTabs.Items, button, GUILayout.Height(44));
                if (m != cur) gs.ServerSetMode((GameMode)m);
            }
            else GUILayout.Label(Loc.T(GameState.ModeNames[cur]), h1);
            GUILayout.Label(Loc.T(GameState.ModeDescs[cur]), small);
            if (gs.Continuous) ContinuousSettingsRow(gs, host);
            else
            {
                MatchSettingsRow(gs, host);
                GUILayout.Label(Loc.T("Primeiro a ") + gs.RoundsToWin + Loc.T(" vence (máx. ") + gs.MaxRounds + Loc.T(" rounds); troca de lados após o round ") + gs.HalfRounds + ".", small);
            }
            if (gs.FreeForAll) GUILayout.Label(Loc.T("No mata-mata os times do lobby são só vagas: até ") + 2 * GameState.MaxTeamSize + Loc.T(" jogadores, todos contra todos."), small);
            GUILayout.EndArea();
        }

        /// <summary>Score limit and match length of the respawn modes.</summary>
        void ContinuousSettingsRow(GameState gs, bool host)
        {
            var m = gs.Mode;
            string unit = m == GameMode.Conquista ? Loc.T("pontos") : Loc.T("abates");
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.T("Limite: ") + gs.ScoreLimit + " " + unit, label, GUILayout.Width(250));
            if (host)
            {
                int step = GameState.LimitStep(m);
                int v = Mathf.RoundToInt(GUILayout.HorizontalSlider(gs.ScoreLimit, GameState.LimitMin(m), GameState.LimitMax(m), GUILayout.Width(220)) / step) * step;
                v = Mathf.Clamp(v, GameState.LimitMin(m), GameState.LimitMax(m));
                if (v != gs.scoreLimit.Value) gs.scoreLimit.Value = (ushort)v;
            }
            GUILayout.Space(30);
            GUILayout.Label(Loc.T("Tempo: ") + Mathf.RoundToInt(gs.MatchTime / 60f) + Loc.T(" min"), label, GUILayout.Width(170));
            if (host)
            {
                int mm = Mathf.RoundToInt(GUILayout.HorizontalSlider(gs.MatchTime / 60f, GameState.MinMinutes, GameState.MaxMinutes, GUILayout.Width(160)));
                if (mm != gs.matchMinutes.Value) gs.matchMinutes.Value = (byte)mm;
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>Rounds-to-win and round-time controls (editable by the host, read-only for everyone else).</summary>
        void MatchSettingsRow(GameState gs, bool host)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.T("Rounds para vencer: ") + gs.RoundsToWin, label, GUILayout.Width(250));
            if (host)
            {
                int r = Mathf.RoundToInt(GUILayout.HorizontalSlider(gs.RoundsToWin, GameState.MinRoundsToWin, GameState.MaxRoundsToWin, GUILayout.Width(160)));
                if (r != gs.roundsToWin.Value) gs.roundsToWin.Value = (byte)r;
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.T("Tempo de round: ") + Str.Time(gs.RoundTime), label, GUILayout.Width(250));
            if (host)
            {
                int tsec = Mathf.RoundToInt(GUILayout.HorizontalSlider(gs.RoundTime, GameState.MinRoundTime, GameState.MaxRoundTime, GUILayout.Width(160)) / 15f) * 15;
                if (tsec != gs.roundTime.Value) gs.roundTime.Value = (ushort)tsec;
            }
            GUILayout.EndHorizontal();
        }

        GUIStyle richLabel;
        GUIStyle RichLabel()
        {
            if (richLabel == null) { richLabel = new GUIStyle(label) { richText = true, fontStyle = FontStyle.Bold }; }
            return richLabel;
        }

        void Loading(GameState gs)
        {
            Dim(0.85f);
            var m = MapInfo.Maps[Mathf.Clamp(gs.mapIndex.Value, 0, MapInfo.Maps.Length - 1)];
            Shadow(new Rect(0, H / 2 - 60, W, 70), Loc.T("CARREGANDO"), bigLbl);
            Shadow(new Rect(0, H / 2 + 10, W, 40), m.name, centerLbl);
        }

        // ======================= HUD =======================

        void Hud(GameState gs)
        {
            var me = PlayerAvatar.Local;
            TopBar(gs);
            KillFeed();
            Announcement();
            if (me == null) return;

            var replayHud = KillReplay.Instance;
            if (replayHud != null && replayHud.Playing) { ReplayPanel(replayHud); return; }
            if (me.alive.Value && replayHud != null && replayHud.CanPlay)
            {
                var rr = new Rect(W / 2 - 260, 262, 520, 40); // round end / freeze time: the last death can still be watched
                if (GUI.Button(rr, "")) replayHud.Play();
                Shadow(rr, Loc.T("[G]  VER COMO MORREU"), centerLbl, Accent);
            }

            if (me.alive.Value)
            {
                var w = me.weapons;
                var d = w.Current;
                if (w.Zoom > 0) Scope();
                else
                {
                    // fixed in the center: it does not follow the recoil. Raising iron sights or a red dot hides it at once
                    bool sights = d.sight == SightType.Iron || d.sight == SightType.RedDot;
                    if (!sights || w.AdsAmount < 0.02f) Crosshair(w.lastInaccuracy, d, Vector2.zero);
                }
                Hitmarker();
                DamageIndicators(me);
                if (me.spawnShield.Value)
                    Shadow(new Rect(W / 2 - 400, H * 0.62f, 800, 36), Loc.T("PROTEGIDO  •  andar ou causar dano encerra a proteção"), centerLbl, new Color(0.55f, 0.9f, 1f));

                int hp = me.health.Value;
                Color hpc = hp > 50 ? Color.white : hp > 20 ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 0.3f, 0.25f);
                Shadow(new Rect(50, H - 140, 320, 80), "+ " + hp, hpLbl, hpc);
                HookCharges(me.hooks);

                if (d.kind != WeaponKind.Knife)
                    Shadow(new Rect(W - 470, H - 140, 420, 80), w.Mag + " / ∞", ammoLbl, w.Mag == 0 ? new Color(1f, 0.35f, 0.25f) : Color.white);
                string fireMode = d.burst > 0 ? (w.BurstMode ? "   •   " + Loc.T("RAJADA") + " " + d.burst + " [V]" : Loc.T("   •   AUTO [V]"))
                                : d.autoToggle ? (w.AutoMode ? Loc.T("   •   AUTO [V]") : Loc.T("   •   SEMI [V]")) : "";
                Shadow(new Rect(W - 620, H - 56, 570, 30), WeaponDB.Name(d) + fireMode + (w.Reloading ? "   •   " + Loc.T("RECARREGANDO") : ""), rightSmall);
                for (int i = 0; i < 3; i++)
                {
                    var sd = WeaponDB.Get(w.SlotWeapon(i));
                    bool curSlot = sd.id == d.id;
                    Shadow(new Rect(W - 470, H - 280 + i * 30, 420, 28), (i + 1) + "  " + sd.name, rightSmall, curSlot ? Accent : new Color(1f, 1f, 1f, 0.55f));
                }

                if (me.Hooked) Shadow(new Rect(0, H * 0.5f + 130f, W, 34), Loc.T("ARPOADO: −20% de velocidade"), centerLbl, new Color(1f, 0.6f, 0.3f));
                if (me.DriftDistance >= PhysicsRules.DriftWarning)
                {
                    float blink = 0.6f + 0.4f * Mathf.Sin(Time.time * 9f);
                    Shadow(new Rect(0, 300, W, 60), Loc.T("VOCÊ ESTÁ À DERIVA NO ESPAÇO"), h1Center(), new Color(1f, 0.3f, 0.25f, blink));
                    if (me.DriftTimeLeft >= 0f)
                    {
                        // beyond 80 m: countdown to death, cancelled by getting back within 80 m
                        Shadow(new Rect(0, 360, W, 150), me.DriftTimeLeft.ToString(), CountdownStyle(), new Color(1f, 0.25f, 0.2f));
                        Shadow(new Rect(0, 510, W, 30), Loc.P("Volte para a área do mapa antes de zerar (você está " + me.DriftDistance.ToString("0") + " m fora dela)", "Get back to the map area before it hits zero (you are " + me.DriftDistance.ToString("0") + " m outside it)"), centerLbl);
                    }
                    else Shadow(new Rect(0, 352, W, 30), Loc.P("Você saiu da área do mapa: a " + PhysicsRules.DriftDeath.ToString("0") + " m dela começa uma contagem de " + PhysicsRules.DriftTime.ToString("0") + " s (agora: " + me.DriftDistance.ToString("0") + " m fora)", "You left the map area: " + PhysicsRules.DriftDeath.ToString("0") + " m from it a " + PhysicsRules.DriftTime.ToString("0") + " s countdown starts (now: " + me.DriftDistance.ToString("0") + " m outside)"), centerLbl);
                }
                int ups = Mathf.RoundToInt(me.move.HorizontalSpeed / SourceMovement.U);
                Shadow(new Rect(0, H - 60, W, 30), ups + " u/s", centerLbl, ups > 300 ? Accent : new Color(1f, 1f, 1f, 0.7f));
            }
            else
            {
                var rig = CameraRig.Instance;
                var replay = KillReplay.Instance;
                if (replay != null && replay.CanPlay)
                {
                    var r = new Rect(W / 2 - 260, H - 76, 520, 40);
                    if (GUI.Button(r, "")) replay.Play();
                    Shadow(r, Loc.T("[F]  VER COMO MORREU"), centerLbl, Accent);
                }
                if (rig != null && rig.KillCamActive) DeathCamPanel(rig);
                else if (rig != null && rig.JustDied)
                {
                    Shadow(new Rect(0, H - 170, W, 50), Loc.T("VOCÊ MORREU"), h1Center(), new Color(1f, 0.35f, 0.3f));
                    Shadow(new Rect(0, H - 115, W, 30), rig.KillWeapon < 0 ? DeathCause.Screen(rig.KillWeapon) : "", centerLbl);
                }
                else
                {
                    var spec = rig != null ? rig.SpecTarget : null;
                    Shadow(new Rect(0, H - 170, W, 50), Loc.T("VOCÊ MORREU"), h1Center(), new Color(1f, 0.35f, 0.3f));
                    Shadow(new Rect(0, H - 115, W, 30),
                        spec != null ? Loc.T("Espectando ") + spec.DisplayName + " (" + spec.health.Value + Loc.T(" HP)  —  clique para trocar") : gs.Continuous ? "" : Loc.T("Aguardando o próximo round..."), centerLbl);
                }
                float rin = gs.RespawnIn(me);
                if (rin >= 0f)
                    Shadow(new Rect(0, H - 300, W, 50), rin > 0.05f ? Loc.T("RENASCENDO EM ") + Mathf.CeilToInt(rin) : Loc.T("RENASCENDO..."), h1Center(), new Color(1f, 0.85f, 0.4f));
                var take = TakeoverCandidate(gs, me);
                if (take != null)
                {
                    var tr = new Rect(W / 2 - 300, H - 360, 600, 44);
                    Fill(tr.x, tr.y, tr.width, tr.height, new Color(0f, 0f, 0f, 0.55f));
                    Fill(tr.x, tr.y, 6, tr.height, Accent);
                    Shadow(tr, Loc.T("[E]  ASSUMIR ") + take.DisplayName + "  (" + take.health.Value + Loc.T(" HP, ") + WeaponDB.Name(take.weapons.currentId.Value) + ")", centerLbl, Accent);
                }
            }

            if (gs.CurrentPhase == MatchPhase.Freeze)
                Shadow(new Rect(0, 220, W, 36), Loc.T("PREPARAÇÃO  —  pressione B para escolher suas armas"), centerLbl, new Color(1f, 0.85f, 0.4f));
        }

        /// <summary>
        /// The allied bot a dead player would take over with E: the one being watched if it is an allied bot,
        /// otherwise the nearest living allied bot. Null when there is none (or during the replay).
        /// </summary>
        static PlayerAvatar TakeoverCandidate(GameState gs, PlayerAvatar me)
        {
            if (gs == null || me == null || me.alive.Value) return null;
            if (gs.CurrentPhase != MatchPhase.Live && gs.CurrentPhase != MatchPhase.Freeze) return null;
            var replay = KillReplay.Instance;
            if (replay != null && replay.Playing) return null;
            var rig = CameraRig.Instance;
            var spec = rig != null ? rig.SpecTarget : null;
            if (GameState.CanTakeOver(me, spec)) return spec;
            PlayerAvatar best = null;
            float bestD = float.MaxValue;
            foreach (var a in PlayerAvatar.All)
            {
                if (a == null || !a.IsSpawned || !GameState.CanTakeOver(me, a)) continue;
                float d = (a.transform.position - me.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        /// <summary>While the death replay plays: whose eyes these are, a progress bar and the time left before the death.</summary>
        void ReplayPanel(KillReplay r)
        {
            if (r.IsHighlight) { HighlightPanel(r); return; }
            Fill(0, 0, W, 6, new Color(1f, 0.3f, 0.25f, 0.9f));
            Shadow(new Rect(40, 130, 900, 40), Loc.T("REPLAY  •  ") + (r.PovIsKiller ? Loc.T("visão de ") + r.PovName + Loc.T(" (quem te matou)") : Loc.T("sua visão")), h1, new Color(1f, 0.85f, 0.8f));
            float bw = 600f, x = W / 2 - bw / 2, y = H - 90;
            Fill(x, y, bw, 10, new Color(0f, 0f, 0f, 0.6f));
            Fill(x, y, bw * r.Progress, 10, new Color(1f, 0.3f, 0.25f, 0.95f));
            float left = r.SecondsToDeath;
            Shadow(new Rect(x, y + 16, bw, 30), left > 0f ? Loc.P("morte em ", "death in ") + left.ToString("0.0") + Loc.P(" s   •   [F] sair", " s   •   [F] skip") : Loc.P("[F] sair", "[F] skip"), centerLbl);
        }

        static readonly Color Gold = new Color(1f, 0.8f, 0.25f);

        /// <summary>JOGADA DA PARTIDA / DO LADO: the fastest kill, from the killer's eyes, shown to everyone.</summary>
        void HighlightPanel(KillReplay r)
        {
            Fill(0, 0, W, 6, Gold);
            float bx = 40f, by = 120f, bw2 = 760f;
            Fill(bx, by, bw2, 112, new Color(0.03f, 0.03f, 0.05f, 0.72f));
            Fill(bx, by, 8, 112, Gold);
            Shadow(new Rect(bx + 26, by + 8, bw2 - 40, 50), r.HighlightIsMatch ? Loc.T("JOGADA DA PARTIDA") : Loc.T("JOGADA DO LADO"), h1, Gold);
            string weapon = r.HighlightWeapon >= 0 ? WeaponDB.Name(r.HighlightWeapon) : "";
            Shadow(new Rect(bx + 26, by + 60, bw2 - 40, 40), r.HighlightKiller + "   •   " + r.HighlightSpeed + " u/s" + (weapon.Length > 0 ? "   •   " + weapon : ""), h2, Color.white);
            float bw = 600f, x = W / 2 - bw / 2, y = H - 90;
            Fill(x, y, bw, 10, new Color(0f, 0f, 0f, 0.6f));
            Fill(x, y, bw * r.Progress, 10, Gold);
            float left = r.SecondsToDeath;
            Shadow(new Rect(x, y + 16, bw, 30), left > 0f ? Loc.P("abate em ", "kill in ") + left.ToString("0.0") + Loc.P(" s   •   [F] pular", " s   •   [F] skip") : Loc.P("[F] pular", "[F] skip"), centerLbl);
        }

        GUIStyle h1c;
        GUIStyle h1Center()
        {
            if (h1c == null) { h1c = new GUIStyle(h1) { alignment = TextAnchor.MiddleCenter }; }
            return h1c;
        }

        void TopBar(GameState gs)
        {
            if (gs.Continuous) { TopBarContinuous(gs); return; }
            float bw = 560f, x = W / 2 - bw / 2, y = 18f;
            Fill(x, y, bw, 78, new Color(0f, 0f, 0f, 0.55f));
            Fill(x, y, 6, 78, AvatarVisuals.TeamColor(0));
            Fill(x + bw - 6, y, 6, 78, AvatarVisuals.TeamColor(1));
            var left = Aligned(h1, TextAnchor.MiddleLeft);
            var right = Aligned(h1, TextAnchor.MiddleRight);
            var mid = Aligned(h1, TextAnchor.MiddleCenter);
            GUI.Label(new Rect(x + 22, y, 200, 78), "<size=18>" + AvatarVisuals.TeamName(0) + "</size>  " + gs.scoreA.Value, Rich(left));
            GUI.Label(new Rect(x + bw - 222, y, 200, 78), gs.scoreB.Value + "  <size=18>" + AvatarVisuals.TeamName(1) + "</size>", Rich(right));
            string time = gs.CurrentPhase == MatchPhase.RoundEnd || gs.CurrentPhase == MatchPhase.MatchEnd ? "--:--" : Str.Time(gs.TimeLeft);
            Color tc = gs.CurrentPhase == MatchPhase.Freeze ? new Color(1f, 0.85f, 0.4f) : (gs.CurrentPhase == MatchPhase.Live && gs.TimeLeft < 15f ? new Color(1f, 0.4f, 0.3f) : Color.white);
            Shadow(new Rect(x, y, bw, 78), time, mid, tc);
            Shadow(new Rect(x, y + 80, bw, 24), Loc.T("ROUND ") + gs.round.Value + Loc.T(" de até ") + gs.MaxRounds + Loc.T("  •  primeiro a ") + gs.RoundsToWin, Aligned(small, TextAnchor.MiddleCenter, true));

            for (int t = 0; t < 2; t++)
            {
                int k = 0;
                foreach (var a in PlayerAvatar.All)
                {
                    if (a == null || a.team.Value != t) continue;
                    float px = t == 0 ? x - 28 - k * 24 : x + bw + 8 + k * 24; // up to 10 per side
                    Fill(px, y + 28, 20, 20, a.alive.Value ? AvatarVisuals.TeamColor(t) : new Color(0.2f, 0.2f, 0.2f, 0.8f));
                    k++;
                }
            }
        }

        /// <summary>Top bar of the respawn modes: time left, the score toward the limit and (conquest) the zones.</summary>
        void TopBarContinuous(GameState gs)
        {
            float bw = 560f, x = W / 2 - bw / 2, y = 18f;
            Fill(x, y, bw, 78, new Color(0f, 0f, 0f, 0.55f));
            var left = Aligned(h1, TextAnchor.MiddleLeft);
            var right = Aligned(h1, TextAnchor.MiddleRight);
            var mid = Aligned(h1, TextAnchor.MiddleCenter);
            var sub = Aligned(small, TextAnchor.MiddleCenter, true);
            string time = gs.CurrentPhase == MatchPhase.MatchEnd ? "--:--" : Str.Time(gs.TimeLeft);
            Color tc = gs.CurrentPhase == MatchPhase.Freeze ? new Color(1f, 0.85f, 0.4f) : (gs.CurrentPhase == MatchPhase.Live && gs.TimeLeft < 30f ? new Color(1f, 0.4f, 0.3f) : Color.white);
            int limit = gs.ScoreLimit;
            if (gs.FreeForAll)
            {
                var me = PlayerAvatar.Local;
                int mine = me != null ? (me.IsBot ? me.botKills.Value : me.Session != null ? me.Session.kills.Value : 0) : 0;
                GameState.Leader(out string lname, out int lk, out _);
                GUI.Label(new Rect(x + 22, y, 200, 78), "<size=18>" + Loc.T("VOCÊ") + "</size>  " + mine, Rich(left));
                GUI.Label(new Rect(x + bw - 232, y, 210, 78), lk + "  <size=18>" + Loc.T("LÍDER") + "</size>", Rich(right));
                Shadow(new Rect(x, y, bw, 78), time, mid, tc);
                Shadow(new Rect(x, y + 80, bw, 24), Loc.T("MATA-MATA  •  ") + limit + Loc.T(" abates vencem  •  líder: ") + lname, sub);
                return;
            }
            Fill(x, y, 6, 78, AvatarVisuals.TeamColor(0));
            Fill(x + bw - 6, y, 6, 78, AvatarVisuals.TeamColor(1));
            GUI.Label(new Rect(x + 22, y, 200, 78), "<size=18>" + AvatarVisuals.TeamName(0) + "</size>  " + gs.scoreA.Value, Rich(left));
            GUI.Label(new Rect(x + bw - 222, y, 200, 78), gs.scoreB.Value + "  <size=18>" + AvatarVisuals.TeamName(1) + "</size>", Rich(right));
            Shadow(new Rect(x, y, bw, 78), time, mid, tc);
            // progress toward the limit under each score
            Fill(x + 6, y + 74, (bw * 0.5f - 6) * Mathf.Clamp01(gs.scoreA.Value / (float)limit), 4, AvatarVisuals.TeamColor(0));
            float wb = (bw * 0.5f - 6) * Mathf.Clamp01(gs.scoreB.Value / (float)limit);
            Fill(x + bw - 6 - wb, y + 74, wb, 4, AvatarVisuals.TeamColor(1));
            if (gs.Mode == GameMode.Equipe)
            {
                Shadow(new Rect(x, y + 80, bw, 24), Loc.T("MATA-MATA EM EQUIPE  •  ") + limit + Loc.T(" abates vencem"), sub);
                return;
            }
            Shadow(new Rect(x, y + 80, bw, 24), Loc.T("CONQUISTA  •  ") + limit + Loc.T(" pontos vencem"), sub);
            ZoneStrip(gs, W / 2, y + 112);
        }

        /// <summary>Conquest: one tile per zone (letter in the owner color, a bar while it is being taken).</summary>
        void ZoneStrip(GameState gs, float cx, float y)
        {
            var z = gs.zones.Value;
            int main = ConquestZone.MainIndex;
            if (z.count == 0 || main < 0 || main >= z.count) return;
            float tw = 64f, x0 = cx - tw / 2;
            var me = PlayerAvatar.Local;
            var letter = Aligned(h1, TextAnchor.MiddleCenter);
            {
                int i = main;
                float x = x0;
                int o = z.Owner(i);
                float cap = z.Capture(i) / 100f;
                Fill(x, y, tw, tw, new Color(0f, 0f, 0f, 0.55f));
                Color oc = ConquestZone.OwnerColor(o);
                Fill(x, y, tw, 6, oc);
                bool taking = Mathf.Abs(cap) > 0.005f && (o < 0 || (o == 0) != (cap < 0f));
                if (taking) Fill(x, y + tw - 8, tw * Mathf.Abs(cap), 8, AvatarVisuals.TeamColor(cap < 0f ? 0 : 1));
                var zone = ConquestZone.Get(i);
                bool inside = zone != null && me != null && me.alive.Value && zone.Contains(me.move.Center);
                if (inside) { Fill(x - 3, y - 3, tw + 6, 3, Color.white); Fill(x - 3, y + tw, tw + 6, 3, Color.white); }
                Shadow(new Rect(x, y, tw, tw), ((char)(65 + i)).ToString(), letter, o >= 0 ? oc : Color.white);
            }
            ZoneMarkers(gs);
        }

        /// <summary>Conquest: the zone letters drawn over the world, with the distance.</summary>
        void ZoneMarkers(GameState gs)
        {
            var rig = CameraRig.Instance;
            var me = PlayerAvatar.Local;
            if (rig == null || rig.cam == null || me == null) return;
            var z = gs.zones.Value;
            var st = Aligned(h2, TextAnchor.MiddleCenter);
            var st2 = Aligned(small, TextAnchor.MiddleCenter, true);
            foreach (var zone in ConquestZone.All)
            {
                if (zone == null || zone.index >= z.count || !ConquestZone.IsActive(zone.index)) continue;
                Vector3 wp = zone.transform.position + zone.Up * 5.6f;
                Vector3 sp = rig.cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;
                float mx = sp.x / sc, my = (Screen.height - sp.y) / sc;
                int o = z.Owner(zone.index);
                Shadow(new Rect(mx - 40, my - 30, 80, 40), zone.Letter.ToString(), st, ConquestZone.OwnerColor(o));
                Shadow(new Rect(mx - 60, my + 6, 120, 24), Mathf.RoundToInt(Vector3.Distance(rig.cam.transform.position, zone.transform.position)) + " m", st2);
            }
        }

        // OnGUI must never create a GUIStyle per frame: each one holds native memory, and Rich() below caches by style,
        // so styles made every frame piled up forever (the HUD leaked ~0.3 MB/s and slowed the GC more and more).
        readonly Dictionary<(GUIStyle, TextAnchor, bool), GUIStyle> alignCache = new Dictionary<(GUIStyle, TextAnchor, bool), GUIStyle>();
        /// <summary>A copy of a base style with another alignment (and optionally no word wrap), made once.</summary>
        GUIStyle Aligned(GUIStyle s, TextAnchor a, bool noWrap = false)
        {
            var k = (s, a, noWrap);
            if (!alignCache.TryGetValue(k, out var r))
            {
                r = new GUIStyle(s) { alignment = a };
                if (noWrap) r.wordWrap = false;
                alignCache[k] = r;
            }
            return r;
        }

        readonly Dictionary<GUIStyle, GUIStyle> richCache = new Dictionary<GUIStyle, GUIStyle>();
        GUIStyle Rich(GUIStyle s)
        {
            if (!richCache.TryGetValue(s, out var r)) { r = new GUIStyle(s) { richText = true }; richCache[s] = r; }
            return r;
        }

        /// <summary>Death camera overlay: who killed you, with what, from how far and how much health they have left.</summary>
        void DeathCamPanel(CameraRig rig)
        {
            var k = rig.Killer;
            Color tc = AvatarVisuals.TeamColor(k.team.Value);

            // marker over the killer
            Vector3 sp = rig.cam.WorldToScreenPoint(k.transform.position + Vector3.up * 2.15f);
            if (sp.z > 0f)
            {
                float mx = sp.x / sc, my = (Screen.height - sp.y) / sc;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(sp.x, Screen.height - sp.y));
                Fill(mx - 9, my - 9, 18, 18, new Color(0f, 0f, 0f, 0.7f));
                Fill(mx - 7, my - 7, 14, 14, new Color(1f, 0.25f, 0.2f));
                GUI.matrix = m;
                Shadow(new Rect(mx - 200, my - 46, 400, 28), k.DisplayName, centerLbl, tc);
            }

            float bw = 620f, bh = 150f, x = W / 2 - bw / 2, y = H - 260f;
            Fill(x, y, bw, bh, new Color(0.03f, 0.04f, 0.06f, 0.85f));
            Fill(x, y, 6, bh, tc);
            GUI.Label(new Rect(x + 24, y + 12, bw, 24), Loc.T("ELIMINADO POR"), small);
            Shadow(new Rect(x + 24, y + 32, bw - 40, 46), k.DisplayName, h1, tc);
            string weapon = rig.KillWeapon >= 0 ? WeaponDB.Name(rig.KillWeapon) : "—";
            Shadow(new Rect(x + 24, y + 82, bw - 40, 28), weapon + (rig.KillHead ? Loc.T("   •   HEADSHOT") : "") + "   •   " + Mathf.RoundToInt(rig.KillDistance) + " m", label, rig.KillHead ? new Color(1f, 0.85f, 0.3f) : Color.white);
            int hp = k.alive.Value ? k.health.Value : 0;
            Shadow(new Rect(x + 24, y + 112, bw - 40, 28), k.alive.Value ? Loc.T("Vida restante: ") + hp + Loc.T(" HP") : Loc.T("Também morreu"), label, hp > 50 ? new Color(0.6f, 1f, 0.6f) : new Color(1f, 0.6f, 0.4f));
            Fill(x + bw - 220, y + 120, 196, 12, new Color(1f, 1f, 1f, 0.12f));
            Fill(x + bw - 220, y + 120, 196 * hp / 100f, 12, hp > 50 ? new Color(0.4f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.3f));
        }

        void HookCharges(GrappleHooks hooks)
        {
            int max = hooks.MaxCharges, have = hooks.Charges;
            Shadow(new Rect(52, H - 62, 300, 22), Loc.T("ARPÃO  [X]"), small);
            var timers = hooks.RechargeTimers;
            float rt = Mathf.Max(0.01f, GrappleTuning.I.rechargeTime);
            // soonest timers fill the first empty pips
            var pending = pendingTimers; pending.Clear(); pending.AddRange(timers);
            pending.Sort();
            float pw = 300f / max;
            for (int i = 0; i < max; i++)
            {
                float x = 50 + i * pw;
                Fill(x, H - 40, pw - 6, 18, new Color(0f, 0f, 0f, 0.6f));
                float fill;
                if (i < have) fill = 1f;
                else
                {
                    int k = i - have;
                    fill = k < pending.Count ? 1f - Mathf.Clamp01(pending[k] / rt) : 0f;
                }
                Color c = i < have ? new Color(0.3f, 0.9f, 1f) : new Color(0.3f, 0.9f, 1f, 0.35f);
                Fill(x + 2, H - 38, (pw - 10) * fill, 14, c);
            }
        }

        void Scope()
        {
            float s = H, x = W / 2 - s / 2;
            GUI.DrawTexture(new Rect(x, 0, s, s), scopeTex);
            Fill(0, 0, x + 1, H, Color.black);
            Fill(x + s - 1, 0, W - x - s + 1, H, Color.black);
            Fill(x, H / 2 - 0.5f, s, 1.5f, Color.black);
            Fill(W / 2 - 0.5f, 0, 1.5f, H, Color.black);
        }

        void Hitmarker()
        {
            float age = Time.time - hitTime;
            if (age > 0.25f) return;
            float a = 1f - age / 0.25f;
            Color c = hitKill ? new Color(1f, 0.25f, 0.2f, a) : hitHead ? new Color(1f, 0.85f, 0.2f, a) : new Color(1f, 1f, 1f, a);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(Screen.width / 2f, Screen.height / 2f));
            float cx = W / 2f, cy = H / 2f, g = 9f, l = 9f;
            Fill(cx - 1, cy - g - l, 2, l, c);
            Fill(cx - 1, cy + g, 2, l, c);
            Fill(cx - g - l, cy - 1, l, 2, c);
            Fill(cx + g, cy - 1, l, 2, c);
            GUI.matrix = m;
        }

        void DamageIndicators(PlayerAvatar me)
        {
            var m = GUI.matrix;
            Vector3 fwd = me.transform.forward;
            fwd.y = 0f;
            for (int i = 0; i < dmgFrom.Count; i++)
            {
                Vector3 dir = dmgFrom[i] - me.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) continue;
                float ang = Vector3.SignedAngle(fwd, dir, Vector3.up);
                float a = 1f - (Time.time - dmgTime[i]) / 1.3f;
                GUI.matrix = m;
                GUIUtility.RotateAroundPivot(ang, new Vector2(Screen.width / 2f, Screen.height / 2f));
                Fill(W / 2 - 50, H / 2 - 170, 100, 10, new Color(1f, 0.15f, 0.1f, 0.85f * a));
            }
            GUI.matrix = m;
        }

        /// <summary>Last kill feed line, for the tests: "attacker|weapon|head|wall|victim".</summary>
        public static string DebugLastKill => kills.Count == 0 ? "" : DebugLine(kills[kills.Count - 1]);
        /// <summary>Kills added since the game started (the feed itself keeps only the last 6), and the line of one of them.</summary>
        public static int DebugKillCount => killsAdded;
        public static string DebugKill(int n) { int i = kills.Count - (killsAdded - n); return i >= 0 && i < kills.Count ? DebugLine(kills[i]) : "?"; }
        static string DebugLine(KillEntry k) => k.a + "|" + k.w + "|" + k.head + "|" + k.wall + "|" + k.v;

        const float FeedIcon = 29f, FeedGap = 12f;
        static readonly Color FeedGray = new Color(0.87f, 0.87f, 0.87f);

        /// <summary>
        /// Kill feed, right to left: victim, icons (wallbang, headshot), weapon, attacker. A fall shows the fall icon in place
        /// of the weapon. Each line is as wide as its content.
        /// </summary>
        void KillFeed()
        {
            float y = 20f;
            foreach (var k in kills)
            {
                bool fell = k.w == DeathCause.Fall || (k.w == DeathCause.OutOfMap && LapsoTemporalMap.Instance == null);
                string w = fell ? "" : k.w >= 0 ? WeaponDB.Name(k.w) : DeathCause.Name(k.w);
                float vW = feedLbl.CalcSize(new GUIContent(k.v)).x;
                float wW = w.Length > 0 ? feedLbl.CalcSize(new GUIContent(w)).x : 0f;
                float aW = string.IsNullOrEmpty(k.a) ? 0f : feedLbl.CalcSize(new GUIContent(k.a)).x;
                int icons = (k.wall ? 1 : 0) + (k.head ? 1 : 0) + (fell ? 1 : 0);
                float iconsW = icons > 0 ? icons * FeedIcon + (icons - 1) * 4f : 0f;
                float total = vW + (icons > 0 ? FeedGap + iconsW : 0f) + (wW > 0f ? FeedGap + wW : 0f) + (aW > 0f ? FeedGap + aW : 0f);
                float x = W - 30f;
                Fill(x - total - 12f, y, total + 22f, 32, new Color(0f, 0f, 0f, 0.5f));
                x = FeedText(x, y, vW, k.v, AvatarVisuals.TeamColor(k.vt));
                if (icons > 0)
                {
                    x -= FeedGap;
                    if (k.head) x = FeedPic(x, y, FeedIcons.Head, FeedGray);
                    if (k.wall) x = FeedPic(x, y, FeedIcons.Wall, FeedGray);
                    if (fell) x = FeedPic(x, y, FeedIcons.Fall, FeedGray);
                    x += 4f;
                }
                if (wW > 0f) x = FeedText(x - FeedGap, y, wW, w, FeedGray);
                if (aW > 0f) FeedText(x - FeedGap, y, aW, k.a, AvatarVisuals.TeamColor(k.at));
                y += 36f;
            }
        }

        /// <summary>Draws text ending at x; returns where it starts.</summary>
        float FeedText(float x, float y, float w, string s, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.Label(new Rect(x - w, y, w + 2f, 32), s, feedLbl);
            GUI.color = old;
            return x - w;
        }

        /// <summary>Draws an icon ending at x; returns where the next one ends (4 px gap).</summary>
        float FeedPic(float x, float y, Texture2D t, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x - FeedIcon, y + (32f - FeedIcon) * 0.5f, FeedIcon, FeedIcon), t);
            GUI.color = old;
            return x - FeedIcon - 4f;
        }

        void Announcement()
        {
            if (Time.time > annUntil || string.IsNullOrEmpty(annBig)) return;
            float a = Mathf.Clamp01((annUntil - Time.time) / 0.4f) * Mathf.Clamp01((Time.time - annStart) / 0.15f);
            Shadow(new Rect(0, H * 0.28f, W, 70), annBig, bigLbl, new Color(1f, 1f, 1f, a));
            if (!string.IsNullOrEmpty(annSmall)) Shadow(new Rect(0, H * 0.28f + 70, W, 40), annSmall, centerLbl, new Color(1f, 0.8f, 0.4f, a));
        }

        // ======================= overlays =======================

        void Scoreboard(GameState gs)
        {
            float bw = 900f, x = W / 2 - bw / 2, y = 150f;
            var rows = scoreRows; rows.Clear();
            foreach (var s in PlayerSession.All)
            {
                if (s == null) continue;
                var pa = PlayerAvatar.FindByClient(s.OwnerClientId);
                rows.Add(new ScoreRow { name = s.Name + (s == PlayerSession.Local ? Loc.T("  (você)") : ""), team = s.team.Value, kills = s.kills.Value, deaths = s.deaths.Value, dead = pa != null && !pa.alive.Value });
            }
            foreach (var b in PlayerAvatar.All)
                if (b != null && b.IsBot)
                    rows.Add(new ScoreRow { name = b.DisplayName + (b.takenBy.Value.Length > 0 ? Loc.T("  (com ") + b.takenBy.Value + ")" : ""), team = b.team.Value, kills = b.botKills.Value, deaths = b.botDeaths.Value, dead = !b.alive.Value });
            rows.Sort((a, b) => b.kills.CompareTo(a.kills));
            const float rowH = 34f;
            float yy;
            if (gs.FreeForAll)
            {
                // up to 20 players: one list
                float h = 120f + rows.Count * rowH + (gs.CurrentPhase == MatchPhase.MatchEnd ? 100f : 10f);
                y = Mathf.Max(110f, (H - h) * 0.45f);
                Fill(x, y, bw, h, new Color(0.04f, 0.05f, 0.07f, 0.9f));
                GUI.Label(new Rect(x + 24, y + 14, bw, 40), Loc.T("PLACAR   —   ") + Loc.T(MapInfo.Maps[Mathf.Clamp(gs.mapIndex.Value, 0, MapInfo.Maps.Length - 1)].name), h2);
                yy = y + 64;
                Fill(x + 16, yy, bw - 32, 34, new Color(1f, 1f, 1f, 0.12f));
                GUI.Label(new Rect(x + 30, yy + 1, 500, 32), Loc.T("MATA-MATA   •   ") + gs.ScoreLimit + Loc.T(" abates vencem"), label);
                GUI.Label(new Rect(x + bw - 230, yy + 1, 100, 32), "K", label);
                GUI.Label(new Rect(x + bw - 130, yy + 1, 100, 32), "M", label);
                yy += 40;
                int pos = 1;
                foreach (var s in rows)
                {
                    var col = s.dead ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                    if (s.name.EndsWith("(você)")) Fill(x + 16, yy, bw - 32, rowH - 2, new Color(1f, 0.8f, 0.3f, 0.12f));
                    Shadow(new Rect(x + 30, yy, 560, rowH), pos++ + ".  " + s.name, label, col);
                    Shadow(new Rect(x + bw - 230, yy, 100, rowH), s.kills.ToString(), label, col);
                    Shadow(new Rect(x + bw - 130, yy, 100, rowH), s.deaths.ToString(), label, col);
                    yy += rowH;
                }
                yy += 10;
            }
            else
            {
                // teams side by side (10 each)
                bw = 1360f;
                x = W / 2 - bw / 2;
                int most = 0;
                for (int t = 0; t < 2; t++) { int c = 0; foreach (var s in rows) if (s.team == t) c++; most = Mathf.Max(most, c); }
                float h = 120f + most * rowH + (gs.CurrentPhase == MatchPhase.MatchEnd ? 100f : 10f);
                y = Mathf.Max(110f, (H - h) * 0.45f);
                Fill(x, y, bw, h, new Color(0.04f, 0.05f, 0.07f, 0.9f));
                GUI.Label(new Rect(x + 24, y + 14, bw, 40), Loc.T("PLACAR   —   ") + Loc.T(MapInfo.Maps[Mathf.Clamp(gs.mapIndex.Value, 0, MapInfo.Maps.Length - 1)].name), h2);
                float colW = (bw - 48f) / 2f;
                for (int t = 0; t < 2; t++)
                {
                    float cx = x + 16 + t * (colW + 16f);
                    yy = y + 64;
                    Fill(cx, yy, colW, 34, AvatarVisuals.TeamColor(t) * 0.6f);
                    GUI.Label(new Rect(cx + 14, yy + 1, 400, 32), AvatarVisuals.TeamName(t) + "   " + (t == 0 ? gs.scoreA.Value : gs.scoreB.Value), label);
                    GUI.Label(new Rect(cx + colW - 170, yy + 1, 80, 32), "K", label);
                    GUI.Label(new Rect(cx + colW - 80, yy + 1, 80, 32), "M", label);
                    yy += 40;
                    foreach (var s in rows)
                    {
                        if (s.team != t) continue;
                        var col = s.dead ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                        if (s.name.EndsWith("(você)")) Fill(cx, yy, colW, rowH - 2, new Color(1f, 0.8f, 0.3f, 0.12f));
                        Shadow(new Rect(cx + 14, yy, colW - 200, rowH), s.name, label, col);
                        Shadow(new Rect(cx + colW - 170, yy, 80, rowH), s.kills.ToString(), label, col);
                        Shadow(new Rect(cx + colW - 80, yy, 80, rowH), s.deaths.ToString(), label, col);
                        yy += rowH;
                    }
                }
                yy = y + 64 + 40 + most * rowH + 10;
            }
            if (gs.CurrentPhase == MatchPhase.MatchEnd && gs.matchWinner.Value >= 0)
            {
                int mw = gs.matchWinner.Value;
                Shadow(new Rect(x, yy + 6, bw, 40), gs.WinnerText(), h1Center(), mw <= 1 ? AvatarVisuals.TeamColor(mw) : Accent);
                Shadow(new Rect(x, yy + 48, bw, 28), Loc.T("voltando ao lobby..."), Aligned(small, TextAnchor.MiddleCenter), Color.white);
            }
        }

        void Loadout(GameState gs)
        {
            var s = PlayerSession.Local;
            if (s == null) return;
            float bw = 1240f, bh = 740f, x = W / 2 - bw / 2, y = 120f;
            Fill(x, y, bw, bh, new Color(0.04f, 0.05f, 0.07f, 0.94f));
            Fill(x, y, bw, 6, Accent);
            GUI.Label(new Rect(x + 30, y + 22, 600, 50), Loc.T("ARSENAL"), h1);
            GUI.Label(new Rect(x + 30, y + 70, 900, 30),
                gs.CurrentPhase == MatchPhase.Freeze ? Loc.T("Troca imediata durante a preparação.") : gs.Continuous ? Loc.T("A troca vale quando você renascer.") : Loc.T("A troca vale a partir do próximo round."), small);

            // picture cards like the map grid: the five primaries in shop order, the pistols in a row below
            int hover = -1;
            float gap = 16f, cw = (bw - 60f - 4 * gap) / 5f, ch = cw * 0.5f + 38f;
            GUI.Label(new Rect(x + 30, y + 108, 560, 30), Loc.T("PRIMÁRIA"), h2);
            for (int k = 0; k < ShopPrimaries.Length; k++)
            {
                var r = new Rect(x + 30 + k * (cw + gap), y + 144, cw, ch);
                WeaponCard(r, ShopPrimaries[k], s.primary.Value, s);
                if (r.Contains(Event.current.mousePosition)) hover = ShopPrimaries[k];
            }
            float sy = y + 144 + ch + 22f;
            GUI.Label(new Rect(x + 30, sy, 560, 30), Loc.T("SECUNDÁRIA"), h2);
            for (int k = 0; k < ShopSecondaries.Length; k++)
            {
                var r = new Rect(x + 30 + k * (cw + gap), sy + 36, cw, ch);
                WeaponCard(r, ShopSecondaries[k], s.secondary.Value, s);
                if (r.Contains(Event.current.mousePosition)) hover = ShopSecondaries[k];
            }
            float kx = x + 30 + 2 * (cw + gap) + 20f;
            GUI.Label(new Rect(kx, sy + 36 + 20, bw - (kx - x) - 30, 70), Loc.T("Corpo a corpo: Katana (tecla 3), sempre com você. 100 de dano, alcance de 4 m.") , small);

            int show = hover >= 0 ? hover : s.primary.Value;
            var w = WeaponDB.Get(show);
            float iy = y + bh - 210f;
            Fill(x + 30, iy, bw - 60, 190, new Color(1f, 1f, 1f, 0.04f));
            GUI.Label(new Rect(x + 50, iy + 14, 600, 34), WeaponDB.Name(w), h2);
            GUI.Label(new Rect(x + 50, iy + 50, 560, 120), WeaponDB.Desc(w), small);
            float dmg, rof, acc, mob = w.maxSpeedU / 250f, cap;
            if (w.kind == WeaponKind.Knife)
            {
                dmg = w.knifeLight / 100f;
                rof = 0.5f / w.knifeLightRate;
                acc = 1f;
                cap = 0f;
            }
            else
            {
                dmg = w.damage * w.pellets / 140f;
                rof = w.rpm / 900f; // 900 = cadência máxima do jogo (P67)
                acc = w.AccuracyBar;
                cap = w.mag / 100f;
            }
            Bar(x + 660, iy + 22, Loc.T("Dano"), dmg);
            Bar(x + 660, iy + 58, Loc.T("Cadência"), rof);
            Bar(x + 660, iy + 94, Loc.T("Precisão"), acc);
            Bar(x + 660, iy + 130, Loc.T("Mobilidade"), mob);
            if (w.kind != WeaponKind.Knife) GUI.Label(new Rect(x + 50, iy + 150, 580, 30), Loc.T("Pente: ") + w.mag + "  /  " + Loc.T("Reserva: infinita") + "   •   " + Loc.T("Mira: ") + Loc.T(w.SightLabel), small);

            if (GUI.Button(new Rect(x + bw - 250, y + 26, 220, 48), Loc.T("FECHAR  [B]"), button)) loadoutOpen = false;
        }

        /// <summary>Shop order asked for: P67, escopeta, AR-7, M60, Lança; pistols below.</summary>
        static readonly int[] ShopPrimaries = { WeaponDB.P67, WeaponDB.Shotgun, WeaponDB.AR7, WeaponDB.M60, WeaponDB.Sniper };
        static readonly int[] ShopSecondaries = { WeaponDB.P9, WeaponDB.Magnum };

        bool WeaponCard(Rect r, int id, int selected, PlayerSession s)
        {
            var d = WeaponDB.Get(id);
            string corner = d.burst > 0 ? Loc.T("RAJADA [V]") : d.autoToggle ? Loc.T("SEMI / AUTO [V]") : "";
            if (!Card(r, WeaponThumbs.Get(id), WeaponDB.Name(d), id == selected, true, d.name.Substring(0, 1), corner, ScaleMode.ScaleToFit)) return false;
            s.SetLoadout(d.slot, d.id);
            return true;
        }

        void Bar(float x, float y, string name, float v)
        {
            GUI.Label(new Rect(x, y - 4, 150, 30), name, small);
            Fill(x + 150, y, 360, 16, new Color(1f, 1f, 1f, 0.1f));
            Fill(x + 150, y, 360 * Mathf.Clamp01(v), 16, Accent);
            GUI.Label(new Rect(x + 520, y - 6, 80, 30), Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%", small);
        }

        Vector2 pauseScroll;

        void Pause(GameState gs)
        {
            var nb = NetBootstrap.I;
            Dim(0.5f);
            float bw = 600f, x = W / 2 - bw / 2;
            GUILayout.BeginArea(new Rect(x, 110, bw, H - 170), box);
            pauseScroll = GUILayout.BeginScrollView(pauseScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.Label(Loc.T("PAUSA"), h1);
            GUILayout.Label(Loc.T("O jogo continua rodando para os outros jogadores."), small);
            GUILayout.Space(10);
            if (GUILayout.Button(Loc.T("CONTINUAR"), buttonOn, GUILayout.Height(54))) pauseOpen = false;
            GUILayout.Space(14);
            SettingsBlock();
            GUILayout.FlexibleSpace();
            if (nb.Net != null && nb.Net.IsServer && GUILayout.Button(Loc.T("ENCERRAR PARTIDA (voltar ao lobby)"), button, GUILayout.Height(48)))
            {
                pauseOpen = false;
                gs.ServerReturnToLobby();
            }
            GUILayout.Space(8);
            if (GUILayout.Button(Loc.T("SAIR PARA O MENU"), button, GUILayout.Height(48))) nb.Leave();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
