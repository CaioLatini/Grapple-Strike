using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// Abertura do jogo, depois do logo da Unity: a animação do logo e a passagem para o menu.
    /// Toca uma vez por execução; qualquer tecla ou clique pula.
    /// </summary>
    public class IntroSequence : MonoBehaviour
    {
        // ------------------------------------------------------------------ tempos (segundos desde o começo da abertura)
        /// <summary>A mira do logo começa a aparecer.</summary>
        public const float RingAt = 0.2f;
        /// <summary>O gancho crava na mira (impacto da trilha).</summary>
        public const float HookHit = RingAt + 0.55f;
        /// <summary>O logo começa a ir para o lugar dele no menu.</summary>
        public const float ToMenu = RingAt + 3.0f;
        /// <summary>Fim: o menu assume.</summary>
        public const float End = ToMenu + 0.8f;
        /// <summary>Duração da passagem para o menu quando o jogador pula a abertura.</summary>
        const float SkipFade = 0.35f;
        const float MusicVolume = 0.8f;

        /// <summary>True from startup until the menu takes over.</summary>
        public static bool Playing { get; private set; }
        /// <summary>True while the logo is moving to its place: the menu is already drawn underneath.</summary>
        public static bool MenuVisible { get; private set; }
        /// <summary>Seconds since the opening started (-1 = still waiting for the Unity logo).</summary>
        public static float Now { get; private set; } = -1f;

        static IntroSequence inst;
        static readonly Color Back = new Color(0.035f, 0.04f, 0.055f); // same as the Unity splash (see Branding.cs)
        static readonly Color Orange = new Color(1f, 0.48f, 0.1f);

        AudioSource music;
        Texture2D white, ring, hook, word;
        GUIStyle hint;
        float t = -1f, shake, skipAt = -1f;
        bool ready, hit;

        public static void Begin(GameObject host)
        {
            if (inst != null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu") return; // a map opened directly in the editor
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "+connect_lobby") >= 0) return; // opened by a Steam invite: go straight to the lobby
            Playing = true;
            inst = host.AddComponent<IntroSequence>();
        }

        public static AudioClip BuildMusic() => IntroMusic.Build(HookHit, End + 1.2f);

        IEnumerator Start()
        {
            white = Texture2D.whiteTexture;
            ring = Resources.Load<Texture2D>("Branding/emblem_ring");
            hook = Resources.Load<Texture2D>("Branding/emblem_hook");
            word = Resources.Load<Texture2D>("Branding/wordmark");
            if (ring == null || hook == null || word == null)
            {
                Debug.LogWarning("[GrappleStrike] Opening skipped: logo images not found.");
                Finish();
                yield break;
            }

            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.volume = MusicVolume;
            music.clip = BuildMusic();

#if !UNITY_EDITOR
            float wait = Time.realtimeSinceStartup;
            while (!SplashScreen.isFinished && Time.realtimeSinceStartup - wait < 15f) yield return null;
#endif
            yield return null;
            yield return null; // one clean frame after the loading hitch
            ready = true;
            t = Now = 0f;
            music.Play();
        }

        void Update()
        {
            if (!Playing || !ready) return;
            var net = NetBootstrap.I != null ? NetBootstrap.I.Net : null;
            if (net != null && (net.IsListening || net.IsConnectedClient))
            {
                skipAt = t; // e.g. joined by a Steam invite: stop at once, music included
                Finish();
                return;
            }

            float dt = Time.captureFramerate > 0 ? 1f / Time.captureFramerate : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            t += dt;
            Now = t;
            shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);

            if (skipAt < 0f && t < ToMenu && t > 0.15f && Input.anyKeyDown) Skip();
            if (skipAt >= 0f)
            {
                float u = (t - skipAt) / SkipFade;
                music.volume = MusicVolume * Mathf.Clamp01(1f - u);
                if (u >= 1f) Finish();
                return;
            }

            if (!hit && t >= HookHit) { hit = true; shake = 0.8f; }
            if (t >= ToMenu) MenuVisible = true;
            if (t >= End) Finish();
        }

        /// <summary>Goes straight to the menu with a short fade (also used by AutoTest).</summary>
        public static void Skip()
        {
            if (inst == null || !Playing || !inst.ready || inst.skipAt >= 0f) return;
            inst.skipAt = inst.t;
            MenuVisible = true;
        }

        void Finish()
        {
            Playing = false;
            MenuVisible = false;
            if (music != null)
            {
                // the chord rings out over the menu; only a skipped opening is silenced
                if (skipAt >= 0f || !music.isPlaying) Destroy(music);
                else Destroy(music, 2f);
            }
            inst = null;
            enabled = false;
            Destroy(this, 2.1f);
        }

        // ======================= drawing =======================

        float sc, W;
        const float H = 1080f;

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static float Out(float x) { x = 1f - Mathf.Clamp01(x); return 1f - x * x * x; }
        static Rect Mix(Rect a, Rect b, float u) => new Rect(Vector2.Lerp(a.position, b.position, u), Vector2.Lerp(a.size, b.size, u));

        void OnGUI()
        {
            GUI.depth = -10; // over the menu
            if (!Playing || Event.current.type != EventType.Repaint) return;
            sc = Screen.height / H;
            W = Screen.width / sc;
            GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));

            if (hint == null) hint = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.LowerRight };
            if (!ready)
            {
                Hint(1f); // loads the font now, hidden under the dark screen, instead of causing a hitch later
                Fill(new Rect(0, 0, W, H), Back);
                return;
            }

            if (skipAt >= 0f)
            {
                Fill(new Rect(0, 0, W, H), new Color(Back.r, Back.g, Back.b, 1f - Mathf.Clamp01((t - skipAt) / SkipFade)));
                GameUI.MenuLogoRects(out var e, out var w);
                Image(ring, e, 1f);
                Image(hook, e, 1f);
                Image(word, w, 1f);
            }
            else
            {
                DrawLogo();
                float h = Mathf.Clamp01((t - 0.8f) / 0.6f) * Mathf.Clamp01((ToMenu - t) / 0.4f) * 0.6f;
                if (h > 0f) Hint(h);
            }
            GUI.color = Color.white;
        }

        void Hint(float alpha)
        {
            GUI.color = Color.white;
            hint.normal.textColor = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(W - 640, H - 60, 600, 36), "Qualquer tecla para pular", hint);
        }

        void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, white);
        }

        static Matrix4x4 Rotated(Matrix4x4 m, Vector2 pivot, float angle)
            => m * Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle));

        void Image(Texture2D tex, Rect r, float alpha, float angle = 0f, float reveal = 1f)
        {
            if (alpha <= 0f || reveal <= 0f) return;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            var m = GUI.matrix;
            if (angle != 0f) GUI.matrix = Rotated(m, r.center, angle) * Matrix4x4.Translate(-r.center);
            if (reveal < 1f) GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, r.width * reveal, r.height), tex, new Rect(0f, 0f, reveal, 1f));
            else GUI.DrawTexture(r, tex);
            GUI.matrix = m;
        }

        void DrawLogo()
        {
            // starts as solid as the Unity splash, then lets a hint of the map through, then opens to the menu
            float move = Ease((t - ToMenu) / (End - ToMenu));
            float dark = Mathf.Lerp(1f, 0.93f, Ease(t / 0.8f));
            Fill(new Rect(0, 0, W, H), new Color(Back.r, Back.g, Back.b, Mathf.Lerp(dark, 0f, move)));

            Vector2 jolt = UnityEngine.Random.insideUnitCircle * (14f * shake * shake);
            GameUI.MenuLogoRects(out var menuEmblem, out var menuWord);
            const float size = 470f;
            float wordH = Mathf.Min(170f, (W - 160f) * word.height / word.width), wordW = wordH * word.width / word.height;
            var emblem = Mix(new Rect(W * 0.5f - size * 0.5f + jolt.x, 170f + jolt.y, size, size), menuEmblem, move);
            var words = Mix(new Rect((W - wordW) * 0.5f + jolt.x, 690f + jolt.y, wordW, wordH), menuWord, move);

            // the ring locks in, spinning
            float k = Out((t - RingAt) / 0.45f);
            float grow = 1f + 1.4f * (1f - k);
            Image(ring, new Rect(emblem.center - emblem.size * grow * 0.5f, emblem.size * grow), k, -135f * (1f - k));

            // the hook flies in along its rope and bites
            float s = t - HookHit; // seconds since the bite
            float fly = Mathf.Clamp01((s + 0.2f) / 0.2f);
            if (fly > 0f)
            {
                fly *= fly;
                var r = new Rect(emblem.position + new Vector2(-1f, 1f) * (1000f * (1f - fly)), emblem.size);
                float rope = 1f - Ease((s - 0.05f) / 0.35f);
                if (rope > 0f)
                {
                    // rope from the hook's tail to the corner, gone after the hit
                    var m = GUI.matrix;
                    GUI.matrix = Rotated(m, r.center + new Vector2(-1f, 1f) * (0.33f * r.width), 135f);
                    Fill(new Rect(0f, -0.0125f * r.width, 1700f, 0.025f * r.width), new Color(0.96f, 0.97f, 0.98f, rope));
                    GUI.matrix = m;
                }
                Image(hook, r, 1f);
            }

            // shock lines from the bite
            float burst = s / 0.45f;
            if (burst > 0f && burst < 1f)
            {
                var m = GUI.matrix;
                for (int i = 0; i < 12; i++)
                {
                    GUI.matrix = Rotated(m, emblem.center, i * 30f + 15f);
                    Fill(new Rect(size * (0.52f + 0.55f * Out(burst)), -2f, 120f * (1f - burst), 4f), new Color(Orange.r, Orange.g, Orange.b, 1f - burst));
                }
                GUI.matrix = m;
            }

            // the name is uncovered behind a bright edge
            float open = Out((s - 0.15f) / 0.55f);
            Image(word, words, 1f, 0f, open);
            if (open > 0f && open < 1f) Fill(new Rect(words.x + words.width * open - 4f, words.y + 10f, 8f, words.height - 20f), new Color(1f, 0.85f, 0.6f, 1f - open * open));
        }
    }
}