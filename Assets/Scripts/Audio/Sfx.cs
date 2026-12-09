using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Procedural sound synthesis: every sound in the game is generated at runtime (no audio assets needed).
    /// </summary>
    public static class Sfx
    {
        const int SR = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cache.TryGetValue(id, out var c) && c != null) return c;
            c = Build(id);
            cache[id] = c;
            return c;
        }

        static AudioClip Build(string id)
        {
            switch (id)
            {
                case "pistol": return Gun(id, 0.35f, 0.06f, 0.38f, 160f, 0.75f);
                case "magnum": return Gun(id, 0.75f, 0.13f, 0.24f, 85f, 1f);
                case "rifle": return Gun(id, 0.5f, 0.09f, 0.3f, 105f, 0.95f);
                case "rifle2": return Gun(id, 0.45f, 0.075f, 0.42f, 130f, 0.85f);
                case "lmg": return Gun(id, 0.5f, 0.1f, 0.22f, 80f, 1f);
                case "smg": return Gun(id, 0.28f, 0.045f, 0.5f, 175f, 0.7f);
                case "pistol_sil": return Suppressed(id, 0.2f, 0.032f, 190f, 0.6f);
                case "lmg_sil": return Suppressed(id, 0.24f, 0.04f, 135f, 0.68f);
                case "shotgun": return Gun(id, 0.9f, 0.18f, 0.17f, 65f, 1f);
                case "sniper": return Gun(id, 1.4f, 0.28f, 0.2f, 55f, 1f);
                case "knife_swing": return Swoosh(id, 0.2f);
                case "knife_hit": return Thud(id, 0.18f, 110f, 0.7f, 0.9f);
                case "knife_wall": return Metal(id, 0.22f, new[] { 1250f, 2650f, 3900f }, 0.04f, 0.5f);
                case "hit": return Tone(id, 0.08f, 1700f, 0.025f, 0.55f);
                case "headshot": return Bell(id);
                case "kill": return Chime(id);
                case "hurt": return Thud(id, 0.2f, 75f, 0.5f, 0.9f);
                case "flesh": return Thud(id, 0.12f, 160f, 0.8f, 0.7f);
                case "impact": return Thud(id, 0.09f, 420f, 0.9f, 0.45f);
                case "hook_fire": return Zip(id, 0.3f, 300f, 1500f);
                case "hook_release": return Zip(id, 0.14f, 1200f, 500f);
                case "hook_attach": return Metal(id, 0.4f, new[] { 820f, 1240f, 1750f, 2600f }, 0.09f, 0.8f);
                case "gas": return Hiss(id, 1.0f);
                case "jump": return Thud(id, 0.12f, 140f, 0.35f, 0.45f);
                case "land": return Thud(id, 0.2f, 85f, 0.6f, 0.8f);
                case "step": return Step(id);
                case "mag_out": return Clicks(id, new[] { 0f, 0.06f }, 0.2f);
                case "mag_in": return Clicks(id, new[] { 0f, 0.12f, 0.17f }, 0.26f);
                case "shell": return Clicks(id, new[] { 0f, 0.05f }, 0.12f);
                // Moving parts (played by WeaponAnimator). Rack: metal sliding for N seconds, then a clack.
                case "pump_back": return Rack(id, 0.13f, 620f, 0.8f);
                case "pump_fwd": return Rack(id, 0.065f, 480f, 1.3f);
                case "bolt_up": return Rack(id, 0.03f, 1500f, 0.3f);
                case "bolt_back": return Rack(id, 0.14f, 980f, 0.5f);
                case "bolt_fwd": return Rack(id, 0.06f, 760f, 0.9f);
                case "slide_fwd": return Rack(id, 0.035f, 1150f, 0.7f);
                case "cyl_open": return Rack(id, 0.05f, 1350f, 0.4f);
                case "cyl_close": return Rack(id, 0.04f, 900f, 0.8f);
                case "shells_out": return Clicks(id, new[] { 0f, 0.035f, 0.06f, 0.11f, 0.15f, 0.21f }, 0.3f);
                case "casing": return Metal(id, 0.16f, new[] { 3900f, 5600f, 7300f }, 0.022f, 0.5f);
                case "dry": return Clicks(id, new[] { 0f }, 0.06f);
                case "deploy": return Clicks(id, new[] { 0f, 0.08f }, 0.15f);
                case "zoom": return Clicks(id, new[] { 0f }, 0.06f);
                case "beep": return Tone(id, 0.15f, 880f, 0.06f, 0.5f);
                case "round_start": return Arp(id, new[] { 523f, 659f, 784f }, 0.12f);
                case "win": return Arp(id, new[] { 523f, 659f, 784f, 1046f }, 0.15f);
                case "lose": return Arp(id, new[] { 440f, 415f, 349f, 262f }, 0.17f);
                case "death": return Thud(id, 0.5f, 55f, 0.8f, 1f);
                case "ui": return Tone(id, 0.05f, 1200f, 0.015f, 0.35f);
            }
            return Tone(id, 0.1f, 440f, 0.05f, 0.3f);
        }

        static System.Random Rng(string name) => new System.Random(name.GetHashCode());
        static float N(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        const float TAU = Mathf.PI * 2f;

        static AudioClip Make(string name, float[] d, bool normalize = true)
        {
            if (normalize)
            {
                float max = 0.0001f;
                for (int i = 0; i < d.Length; i++) max = Mathf.Max(max, Mathf.Abs(d[i]));
                float k = 1.4f / max;
                float norm = (float)System.Math.Tanh(1.4);
                for (int i = 0; i < d.Length; i++) d[i] = (float)System.Math.Tanh(d[i] * k) / norm * 0.92f;
            }
            int fade = Mathf.Min(d.Length / 4, SR / 200);
            for (int i = 0; i < fade; i++) d[d.Length - 1 - i] *= i / (float)fade;
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Gun(string name, float len, float decay, float lp, float thumpHz, float vol)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f, y2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float noise = N(r);
                y += lp * (noise - y);
                y2 += lp * 0.3f * (y - y2);
                float body = (y * 0.7f + y2 * 1.4f) * Mathf.Exp(-t / decay);
                float crack = noise * Mathf.Exp(-t / 0.007f) * 0.9f;
                float thump = Mathf.Sin(TAU * thumpHz * t * (1f - 0.5f * t / len)) * Mathf.Exp(-t / 0.05f);
                float tail = y2 * Mathf.Exp(-t / (decay * 3.5f)) * 0.45f;
                d[i] = (body + crack + thump * 0.9f + tail) * vol;
            }
            return Make(name, d);
        }

        /// <summary>Silenced shot: a low "thup" with a burst of air and the clack of the action, no crack; quieter than a normal shot but clearly heard.</summary>
        static AudioClip Suppressed(string name, float len, float decay, float thumpHz, float level)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                y += 0.08f * (N(r) - y);
                float puff = y * Mathf.Exp(-t / decay) * 2.2f;
                float thump = Mathf.Sin(TAU * thumpHz * t) * Mathf.Exp(-t / (decay * 0.8f));
                float click = N(r) * Mathf.Exp(-t / 0.0015f) * 0.35f;
                // the action cycling right after the shot: a short metallic clack
                float ta = t - 0.018f;
                float clack = ta > 0f ? (Mathf.Sin(TAU * 2300f * ta) + 0.6f * Mathf.Sin(TAU * 3700f * ta)) * Mathf.Exp(-ta / 0.006f) * 0.32f : 0f;
                d[i] = puff + thump * 0.9f + click + clack;
            }
            float max = 0.0001f;
            for (int i = 0; i < n; i++) max = Mathf.Max(max, Mathf.Abs(d[i]));
            for (int i = 0; i < n; i++) d[i] = d[i] / max * level;
            return Make(name, d, false);
        }

        static AudioClip Swoosh(string name, float len)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float lp = Mathf.Lerp(0.02f, 0.3f, Mathf.Sin(u * Mathf.PI));
                y += lp * (N(r) - y);
                float env = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2f);
                d[i] = y * env;
            }
            return Make(name, d);
        }

        static AudioClip Thud(string name, float len, float freq, float noiseAmt, float vol)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                y += 0.15f * (N(r) - y);
                float s = Mathf.Sin(TAU * freq * t * (1f - 0.45f * t / len)) * Mathf.Exp(-t / (len * 0.25f));
                float nz = y * Mathf.Exp(-t / 0.02f) * noiseAmt * 2f;
                d[i] = (s + nz) * vol;
            }
            return Make(name, d);
        }

        static AudioClip Metal(string name, float len, float[] freqs, float decay, float vol)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++) s += Mathf.Sin(TAU * freqs[k] * t) * Mathf.Exp(-t / (decay * (1f + k * 0.4f)));
                s += N(r) * Mathf.Exp(-t / 0.004f) * 1.5f;
                d[i] = s * vol;
            }
            return Make(name, d);
        }

        static AudioClip Tone(string name, float len, float freq, float decay, float vol)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float att = Mathf.Clamp01(t / 0.002f);
                d[i] = Mathf.Sin(TAU * freq * t) * Mathf.Exp(-t / decay) * att * vol;
            }
            return Make(name, d, false);
        }

        static AudioClip Bell(string name)
        {
            int n = (int)(SR * 0.4f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                d[i] = (Mathf.Sin(TAU * 1800f * t) * 0.6f + Mathf.Sin(TAU * 2710f * t) * 0.35f + Mathf.Sin(TAU * 3620f * t) * 0.2f) * Mathf.Exp(-t / 0.09f) * 0.55f;
            }
            return Make(name, d, false);
        }

        static AudioClip Chime(string name)
        {
            int n = (int)(SR * 0.35f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float a = Mathf.Sin(TAU * 1046f * t) * Mathf.Exp(-t / 0.06f);
                float t2 = t - 0.07f;
                float b = t2 > 0 ? Mathf.Sin(TAU * 1568f * t2) * Mathf.Exp(-t2 / 0.1f) : 0f;
                d[i] = (a + b) * 0.4f;
            }
            return Make(name, d, false);
        }

        static AudioClip Zip(string name, float len, float f0, float f1)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float a = 0f, b = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)n;
                float nz = N(r);
                float cut = Mathf.Lerp(0.05f, 0.5f, u);
                a += cut * (nz - a);
                b += cut * 0.25f * (a - b);
                phase += TAU * Mathf.Lerp(f0, f1, u) / SR;
                float env = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.5f);
                d[i] = ((a - b) * 1.2f + Mathf.Sin(phase) * 0.25f) * env;
            }
            return Make(name, d);
        }

        static AudioClip Hiss(string name, float len)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float nz = N(r);
                y += 0.08f * (nz - y);
                d[i] = (nz - y) * 0.35f;
            }
            return Make(name, d, false);
        }

        static AudioClip Step(string name)
        {
            int n = (int)(SR * 0.1f);
            var d = new float[n];
            var r = Rng(name);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                y += 0.25f * (N(r) - y);
                d[i] = (y * Mathf.Exp(-t / 0.012f) * 2f + Mathf.Sin(TAU * 70f * t) * Mathf.Exp(-t / 0.02f)) * 0.6f;
            }
            return Make(name, d);
        }

        static AudioClip Clicks(string name, float[] times, float len)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var r = Rng(name);
            for (int c = 0; c < times.Length; c++)
            {
                int start = (int)(times[c] * SR);
                float f = 1800f + c * 650f;
                for (int i = start; i < Mathf.Min(n, start + SR / 25); i++)
                {
                    float t = (i - start) / (float)SR;
                    d[i] += (N(r) * Mathf.Exp(-t / 0.002f) + Mathf.Sin(TAU * f * t) * Mathf.Exp(-t / 0.006f) * 0.6f) * 0.8f;
                }
            }
            return Make(name, d);
        }

        /// <summary>Metal sliding on metal that ends in a clack (pump, bolt, slide).</summary>
        static AudioClip Rack(string name, float slide, float freq, float weight)
        {
            int n = (int)(SR * (slide + 0.11f));
            var d = new float[n];
            var r = Rng(name);
            float lo = 0f, smooth = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float nz = N(r);
                lo += 0.12f * (nz - lo);
                smooth += 0.4f * ((nz - lo) - smooth); // band-passed noise
                if (t < slide) d[i] += smooth * Mathf.Sqrt(t / slide) * 0.35f;
                float k = t - slide;
                if (k < 0f) continue;
                d[i] += nz * Mathf.Exp(-k / 0.0035f) * 1.1f;
                d[i] += Mathf.Sin(TAU * freq * k) * Mathf.Exp(-k / 0.016f) * 0.6f;
                d[i] += Mathf.Sin(TAU * freq * 2.37f * k) * Mathf.Exp(-k / 0.009f) * 0.4f;
                d[i] += Mathf.Sin(TAU * 150f * k) * Mathf.Exp(-k / 0.02f) * weight;
            }
            return Make(name, d);
        }

        static AudioClip Arp(string name, float[] freqs, float noteLen)
        {
            int n = (int)(SR * (noteLen * freqs.Length + 0.25f));
            var d = new float[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                int start = (int)(k * noteLen * SR);
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)SR;
                    float s = Mathf.Sin(TAU * freqs[k] * t) + 0.3f * Mathf.Sin(TAU * freqs[k] * 3f * t);
                    d[i] += s * Mathf.Exp(-t / 0.12f) * Mathf.Clamp01(t / 0.004f) * 0.3f;
                }
            }
            return Make(name, d, false);
        }
    }
}
