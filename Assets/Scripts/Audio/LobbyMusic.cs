using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Music of the menu and the lobby: an original minuet in D minor (3/4, 32 bars, about a minute, loops without a
    /// seam), synthesized at startup like every other sound. A plucked harpsichord carries the tune and the broken
    /// chords, a string section holds the harmony and a cello plays the bass, all in a small hall. Rendered a few
    /// milliseconds per frame so the menu never hitches; it fades in when the menu or the lobby is on screen and
    /// fades out when a match starts.
    /// </summary>
    public class LobbyMusic : MonoBehaviour
    {
        const int SR = 32000;
        const float TAU = Mathf.PI * 2f;
        const float Eighth = 60f / 92f / 2f;       // 92 beats per minute
        const float Bar = Eighth * 6f;
        const int Bars = 32;
        const float Level = 0.375f; // at the default music volume (80%) the same level as before

        static LobbyMusic instance;
        AudioSource src;
        Synth job;
        float vol;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || (AutoTest.Requested && !AutoTest.Has("-gs-music"))) return; // tests run silent and quick (-gs-music: render it and save a WAV)
            var go = new GameObject("LobbyMusic");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LobbyMusic>();
        }

        void Start()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            job = new Synth();
        }

        static bool Wanted()
        {
            if (IntroSequence.Playing || Spectator.Active) return false;
            var gs = GameState.Instance;
            return gs == null || !gs.InMatch;
        }

        void Update()
        {
            if (job != null)
            {
                if (Time.realtimeSinceStartup < 1.5f) return; // let the opening start first
                if (job.Step(4.0))
                {
                    src.clip = job.Clip;
                    job = null;
                    if (AutoTest.Has("-gs-music")) SaveWav(src.clip);
                }
                else return;
            }
            float target = Wanted() ? Level * GameSettings.MusicVolume : 0f;
            vol = Mathf.MoveTowards(vol, target, Time.unscaledDeltaTime * (target > vol ? 0.25f : 0.6f));
            src.volume = vol;
            if (vol > 0.001f && !src.isPlaying) src.Play();
            else if (vol <= 0.001f && src.isPlaying && target <= 0.001f) src.Pause();
        }

        /// <summary>Tests: the rendered piece as a 16-bit WAV next to the screenshots, and how long it took.</summary>
        static void SaveWav(AudioClip c)
        {
            var data = new float[c.samples];
            c.GetData(data, 0);
            string dir = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-gs-shots") dir = args[i + 1];
            Debug.Log("AUTOTEST[music] rendered " + c.length.ToString("0.0") + " s of music, ready at t=" + Time.realtimeSinceStartup.ToString("0.0") + " s");
            if (string.IsNullOrEmpty(dir)) return;
            System.IO.Directory.CreateDirectory(dir);
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(dir, "lobby_music.wav"))))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(data.Length * 2);
                foreach (float s in data) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
            }
        }

        // ---------------------------------------------------------------- the piece

        struct Note { public float at, dur, vol; public int midi; public byte inst; }
        const byte Harpsi = 0, Arp = 1, Strings = 2, Cello = 3;

        // chords: root pitch class, intervals of the third and fifth (and the seventh, 0 = none)
        struct Chord { public int root, third, fifth, seventh; }
        static Chord Ch(int root, int third, int fifth = 7, int seventh = 0) => new Chord { root = root, third = third, fifth = fifth, seventh = seventh };
        static readonly Chord Dm = Ch(2, 3), A7 = Ch(9, 4, 7, 10), Gm = Ch(7, 3), Cmaj = Ch(0, 4), Fmaj = Ch(5, 4), Bb = Ch(10, 4), Amaj = Ch(9, 4), C7 = Ch(0, 4, 7, 10);

        // one chord per bar (bar 7 and its repeat change to A7 on the third beat)
        static readonly Chord[] Harmony =
        {
            Dm, A7, Dm, Gm, Cmaj, Fmaj, Gm, Dm,
            Dm, Bb, Gm, Amaj, Dm, Gm, A7, Dm,
            Fmaj, Cmaj, Dm, Bb, Gm, C7, Fmaj, A7,
            Dm, A7, Dm, Gm, Cmaj, Fmaj, Gm, Dm,
        };

        // the tune: (midi, eighths) per bar, 6 eighths each; 0 = rest
        static readonly int[][] Tune =
        {
            new[] { 74, 4, 77, 1, 76, 1 }, new[] { 73, 2, 69, 2, 76, 2 }, new[] { 77, 2, 76, 1, 74, 1, 81, 2 }, new[] { 79, 2, 77, 1, 76, 1, 74, 2 },
            new[] { 76, 2, 72, 1, 74, 1, 76, 2 }, new[] { 81, 2, 79, 1, 77, 1, 72, 2 }, new[] { 70, 2, 74, 2, 73, 2 }, new[] { 74, 6 },
            new[] { 81, 2, 77, 1, 79, 1, 81, 2 }, new[] { 77, 2, 74, 2, 70, 2 }, new[] { 70, 1, 74, 1, 79, 2, 77, 2 }, new[] { 76, 2, 73, 2, 69, 2 },
            new[] { 77, 2, 81, 2, 77, 2 }, new[] { 79, 1, 81, 1, 82, 2, 79, 2 }, new[] { 76, 2, 79, 2, 73, 2 }, new[] { 74, 4, 0, 2 },
            new[] { 72, 2, 77, 2, 81, 2 }, new[] { 79, 3, 77, 1, 76, 2 }, new[] { 77, 2, 74, 2, 69, 2 }, new[] { 70, 2, 74, 1, 77, 1, 82, 2 },
            new[] { 81, 1, 79, 1, 77, 1, 76, 1, 74, 2 }, new[] { 76, 2, 79, 2, 82, 2 }, new[] { 81, 4, 77, 2 }, new[] { 76, 2, 73, 2, 76, 2 },
            new[] { 74, 4, 77, 1, 76, 1 }, new[] { 73, 2, 69, 2, 76, 2 }, new[] { 77, 2, 76, 1, 74, 1, 81, 2 }, new[] { 79, 2, 77, 1, 76, 1, 74, 2 },
            new[] { 76, 2, 72, 1, 74, 1, 76, 2 }, new[] { 81, 2, 79, 1, 77, 1, 72, 2 }, new[] { 70, 2, 74, 2, 73, 2 }, new[] { 74, 6 },
        };

        static List<Note> Score()
        {
            var notes = new List<Note>();
            var rng = new System.Random(5);
            for (int b = 0; b < Bars; b++)
            {
                float t0 = b * Bar;
                // tune
                var tune = Tune[b];
                int e = 0;
                for (int i = 0; i + 1 < tune.Length; i += 2)
                {
                    int m = tune[i], len = tune[i + 1];
                    if (m > 0)
                        notes.Add(new Note { at = t0 + e * Eighth, dur = len * Eighth * 0.92f, midi = m, inst = Harpsi,
                            vol = (e == 0 ? 1f : e % 2 == 0 ? 0.85f : 0.72f) * (0.95f + 0.1f * (float)rng.NextDouble()) });
                    e += len;
                }
                // broken chords in eighths (up and back down), bass and strings
                for (int k = 0; k < 6; k++)
                {
                    var c = (b == 6 || b == 30) && k >= 4 ? A7 : Harmony[b];
                    int r = 48 + c.root;
                    if (r > 55) r -= 12;
                    int[] shape = { r, r + c.third, r + c.fifth, r + (c.seventh > 0 ? c.seventh : 12), r + c.fifth, r + c.third };
                    notes.Add(new Note { at = t0 + k * Eighth, dur = Eighth * 1.6f, midi = shape[k], inst = Arp, vol = k == 0 ? 0.9f : 0.7f });
                }
                var h = Harmony[b];
                int root = 48 + h.root;
                if (root > 55) root -= 12;
                bool last = b == Bars - 1;
                notes.Add(new Note { at = t0, dur = Bar * (last ? 1.0f : 0.96f), midi = root - 12, inst = Cello, vol = 1f });
                int[] pad = { root + 12, root + 12 + h.third, root + 12 + h.fifth };
                foreach (int m in pad) notes.Add(new Note { at = t0, dur = Bar * 0.98f, midi = m, inst = Strings, vol = 1f });
            }
            return notes;
        }

        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        // ---------------------------------------------------------------- synthesis, a few ms per frame

        class Synth
        {
            readonly float[] buf;
            readonly List<Note> notes;
            readonly System.Random rng = new System.Random(11);
            int next, stage, revPos;
            public AudioClip Clip;
            // reverb state
            readonly float[][] comb;
            readonly int[] combPos = new int[4];
            readonly float[] combLp = new float[4];
            readonly float[][] ap;
            readonly int[] apPos = new int[2];
            readonly float[] wet;

            public Synth()
            {
                buf = new float[(int)(Bar * Bars * SR)];
                wet = new float[buf.Length];
                notes = Score();
                int[] cd = { 810, 862, 927, 984 };
                comb = new float[4][];
                for (int i = 0; i < 4; i++) comb[i] = new float[cd[i]];
                ap = new[] { new float[403], new float[320] };
            }

            /// <summary>Works for about 'ms' milliseconds; true once the clip is ready.</summary>
            public bool Step(double ms)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.Elapsed.TotalMilliseconds < ms)
                {
                    if (stage == 0)
                    {
                        if (next >= notes.Count) { stage = 1; continue; }
                        Play(notes[next++]);
                    }
                    else if (stage == 1)
                    {
                        // hall reverb, run twice around the loop so the end's tail falls on the start
                        int end = Mathf.Min(revPos + 8000, buf.Length * 2);
                        for (int i = revPos; i < end; i++)
                        {
                            int j = i % buf.Length;
                            float x = buf[j] * 0.3f, y = 0f;
                            for (int c = 0; c < 4; c++)
                            {
                                var line = comb[c];
                                float o = line[combPos[c]];
                                combLp[c] = o * 0.75f + combLp[c] * 0.25f;
                                line[combPos[c]] = x + combLp[c] * 0.83f;
                                combPos[c] = (combPos[c] + 1) % line.Length;
                                y += o;
                            }
                            for (int a = 0; a < 2; a++)
                            {
                                var line = ap[a];
                                float o = line[apPos[a]];
                                float v = y + o * 0.5f;
                                line[apPos[a]] = v;
                                y = o - v * 0.5f;
                                apPos[a] = (apPos[a] + 1) % line.Length;
                            }
                            if (i >= buf.Length) wet[j] = y;
                        }
                        revPos = end;
                        if (revPos >= buf.Length * 2) stage = 2;
                    }
                    else
                    {
                        float max = 0.0001f;
                        for (int i = 0; i < buf.Length; i++) { buf[i] += wet[i] * 0.28f; max = Mathf.Max(max, Mathf.Abs(buf[i])); }
                        float k = 0.85f / max;
                        for (int i = 0; i < buf.Length; i++) buf[i] = (float)System.Math.Tanh(buf[i] * k * 1.1f) * 0.9f;
                        Clip = AudioClip.Create("lobby_music", buf.Length, 1, SR, false);
                        Clip.SetData(buf, 0);
                        return true;
                    }
                }
                return false;
            }

            void Play(Note n)
            {
                switch (n.inst)
                {
                    case Harpsi: Pluck(n, 0.62f, 0.27f, 2.0f); break;
                    case Arp: Pluck(n, 0.42f, 0.11f, 1.6f); break;
                    case Strings: Bowed(n, 2200f, 0.38f, 0.5f, 0.032f, true); break;
                    default: Bowed(n, 700f, 0.07f, 0.3f, 0.12f, false); break;
                }
            }

            /// <summary>Karplus-Strong string with a fractional delay (in tune up high) and a damper at note off.</summary>
            void Pluck(Note n, float bright, float level, float t60)
            {
                float f = Hz(n.midi);
                float period = SR / f - 0.5f;
                int M = Mathf.Max(2, (int)period);
                float frac = period - M;
                float C = (1f - frac) / (1f + frac);
                var ring = new float[M];
                float y = 0f, mean = 0f;
                for (int i = 0; i < M; i++) { y += bright * ((float)(rng.NextDouble() * 2.0 - 1.0) - y); ring[i] = y; mean += y; }
                mean /= M;
                for (int i = 0; i < M; i++) ring[i] -= mean;
                float decay = Mathf.Pow(0.001f, 1f / (f * t60 * Mathf.Lerp(1.2f, 0.7f, Mathf.InverseLerp(48f, 84f, n.midi))));
                int start = (int)(n.at * SR), len = (int)((n.dur + 0.25f) * SR), off = (int)(n.dur * SR);
                int p = 0;
                float last = 0f, apx = 0f, apy = 0f, amp = level * n.vol;
                for (int i = 0; i < len; i++)
                {
                    float x = ring[p];
                    float lp = 0.5f * (x + last) * decay;
                    last = x;
                    float a = C * (lp - apy) + apx;
                    apx = lp; apy = a;
                    ring[p] = a;
                    p++; if (p >= M) p = 0;
                    float env = i < off ? 1f : Mathf.Exp(-(i - off) / (0.05f * SR));
                    buf[(start + i) % buf.Length] += x * amp * env;
                }
            }

            /// <summary>Bowed string (strings section / cello): two detuned saws, low-pass, slow bow attack, vibrato.</summary>
            void Bowed(Note n, float cutoff, float attack, float release, float level, bool vibrato)
            {
                float f = Hz(n.midi);
                int start = (int)(n.at * SR), len = (int)((n.dur + release) * SR), off = (int)(n.dur * SR);
                float p1 = (float)rng.NextDouble(), p2 = (float)rng.NextDouble(), lp = 0f, lp2 = 0f;
                float alpha = 1f - Mathf.Exp(-TAU * cutoff / SR);
                float vibPhase = (float)rng.NextDouble() * TAU;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)SR;
                    float vib = vibrato ? 1f + 0.0035f * Mathf.Sin(TAU * 5.2f * t + vibPhase) * Mathf.Clamp01((t - 0.25f) * 3f) : 1f;
                    p1 += f * 1.003f * vib / SR; if (p1 >= 1f) p1 -= 1f;
                    p2 += f * 0.997f * vib / SR; if (p2 >= 1f) p2 -= 1f;
                    float s = (p1 * 2f - 1f) + (p2 * 2f - 1f);
                    lp += alpha * (s - lp);
                    lp2 += alpha * (lp - lp2);
                    float env = Mathf.Clamp01(t / attack) * (i < off ? 1f : Mathf.Exp(-(i - off) / (release * 0.35f * SR)));
                    buf[(start + i) % buf.Length] += lp2 * level * n.vol * env;
                }
            }
        }
    }
}
