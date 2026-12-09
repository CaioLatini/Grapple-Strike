using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Original sound of the opening, synthesized at startup like every other sound: a short whoosh, the impact of the
    /// hook biting into the ring, then a chord that fades out over the menu. Times come from <see cref="IntroSequence"/>.
    /// </summary>
    public static class IntroMusic
    {
        const int SR = 44100;
        const float TAU = Mathf.PI * 2f;

        public static AudioClip Build(float hookAt, float length)
        {
            int n = (int)(SR * length);
            var d = new float[n];
            var r = new System.Random(7);

            // whoosh: rising noise and tone that end exactly when the hook bites
            float phase = 0f, y = 0f;
            for (int i = 0; i < Mathf.Min(n, (int)(hookAt * SR)); i++)
            {
                float u = i / (hookAt * SR);
                y += Mathf.Lerp(0.02f, 0.5f, u * u) * (Noise(r) - y);
                phase += TAU * Mathf.Lerp(110f, 700f, u * u) / SR;
                d[i] += (y * 0.4f + Mathf.Sin(phase) * 0.08f) * u * u;
            }

            Impact(d, r, hookAt);
            Clang(d, hookAt, 0.4f);
            // D minor chord under the logo, fading out to the menu
            float[] chord = { 73.42f, 110f, 146.83f, 174.61f, 220f };
            for (int i = (int)(hookAt * SR); i < n; i++)
            {
                float k = i / (float)SR - hookAt;
                float env = Mathf.Clamp01(k / 0.05f) * Mathf.Exp(-k / 1.5f);
                float s = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    float f = chord[c];
                    s += Mathf.Sin(TAU * f * k) + 0.5f * Mathf.Sin(TAU * f * 1.004f * k) + 0.25f * Mathf.Sin(TAU * f * 2f * k);
                }
                d[i] += s * env * 0.075f;
            }

            // soft limiter + short fade out
            int fade = SR / 2;
            for (int i = 0; i < n; i++)
            {
                float v = (float)System.Math.Tanh(d[i] * 1.1f) * 0.9f;
                if (i > n - fade) v *= (n - i) / (float)fade;
                d[i] = v;
            }
            var clip = AudioClip.Create("intro_music", n, 1, SR, false);
            clip.SetData(d, 0);
            return clip;
        }

        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        static void Drum(float[] d, System.Random r, float at, float vol)
        {
            int s = (int)(at * SR), len = (int)(0.9f * SR);
            float y = 0f, phase = 0f;
            for (int i = 0; i < len && s + i < d.Length; i++)
            {
                float k = i / (float)SR;
                y += 0.1f * (Noise(r) - y);
                phase += TAU * (42f + 70f * Mathf.Exp(-k / 0.04f)) / SR;
                d[s + i] += (Mathf.Sin(phase) * Mathf.Exp(-k / 0.22f) + y * Mathf.Exp(-k / 0.09f) * 1.2f) * vol;
            }
        }

        static void Impact(float[] d, System.Random r, float at)
        {
            Drum(d, r, at, 1.3f);
            int s = (int)(at * SR), len = (int)(2.6f * SR);
            float y = 0f;
            for (int i = 0; i < len && s + i < d.Length; i++)
            {
                float k = i / (float)SR;
                y += Mathf.Lerp(0.3f, 0.02f, Mathf.Clamp01(k / 1.5f)) * (Noise(r) - y);
                d[s + i] += y * Mathf.Exp(-k / 0.7f) * 0.7f + Mathf.Sin(TAU * 36.71f * k) * Mathf.Exp(-k / 0.8f) * 0.5f;
            }
        }

        /// <summary>The hook biting into the ring.</summary>
        static void Clang(float[] d, float at, float vol)
        {
            float[] f = { 587f, 1244f, 1857f, 2741f };
            int s = (int)(at * SR), len = (int)(1.4f * SR);
            for (int i = 0; i < len && s + i < d.Length; i++)
            {
                float k = i / (float)SR, v = 0f;
                for (int h = 0; h < f.Length; h++) v += Mathf.Sin(TAU * f[h] * k) * Mathf.Exp(-k / (0.35f / (1f + h * 0.5f)));
                d[s + i] += v * vol * Mathf.Clamp01(k / 0.001f);
            }
        }
    }
}
