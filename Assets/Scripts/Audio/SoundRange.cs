using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Alcance dos sons que vêm do mundo (tiros, passos, arpão e recargas dos outros jogadores e dos bots, impactos,
    /// cápsulas). Os sons do seu próprio personagem e os da interface não mudam: você sempre escuta os seus.
    ///
    /// Cada som tem dois números, em METROS:
    ///   cheio = até essa distância o som toca no volume normal;
    ///   some  = a partir dessa distância não se escuta mais nada.
    /// Entre os dois, o volume cai suavemente até zero (mais rápido no começo, como no mundo real).
    /// Para escutar de mais longe, aumente "some"; para o som ficar forte só bem perto, diminua "cheio".
    /// </summary>
    public static class SoundRange
    {
        public struct Range
        {
            public float full, silent;
            public Range(float full, float silent) { this.full = full; this.silent = silent; }
        }

        /// <summary>Tiros de qualquer arma.</summary>
        public static readonly Range Shot = new Range(4f, 45f);
        /// <summary>Tiros de armas silenciadas (P9, M60): só de perto.</summary>
        public static readonly Range ShotSilenced = new Range(3f, 22f);
        /// <summary>Faca (golpe no ar).</summary>
        public static readonly Range Knife = new Range(1.5f, 12f);
        /// <summary>Passos.</summary>
        public static readonly Range Step = new Range(1.5f, 15f), Jump = new Range(1.5f, 15f), Land = new Range(2f, 20f);
        /// <summary>Recarga, troca de arma, ferrolho, bomba da escopeta e outros barulhos da arma na mão.</summary>
        public static readonly Range Handling = new Range(1.5f, 10f);
        /// <summary>Arpão disparando e cravando.</summary>
        public static readonly Range Hook = new Range(2f, 25f);
        /// <summary>Corda do arpão puxando (o chiado contínuo).</summary>
        public static readonly Range Reel = new Range(2f, 18f);
        /// <summary>Bala acertando parede ou corpo.</summary>
        public static readonly Range Impact = new Range(1.5f, 20f);
        /// <summary>Cápsulas caindo no chão.</summary>
        public static readonly Range Casing = new Range(0.8f, 8f);
        /// <summary>Grito de morte.</summary>
        public static readonly Range Death = new Range(2f, 25f);

        static readonly Dictionary<int, AnimationCurve> curves = new Dictionary<int, AnimationCurve>();

        /// <summary>Configures a 3D source: normal volume up to "full", fading to silence at "silent".</summary>
        public static void Apply(AudioSource s, Range r)
        {
            float silent = Mathf.Max(r.silent, 0.1f);
            float knee = Mathf.Clamp01(r.full / silent);
            int key = Mathf.RoundToInt(knee * 1000f);
            if (!curves.TryGetValue(key, out var curve))
            {
                // the custom rolloff curve is in units of maxDistance: x = distance / silent
                var keys = new List<Keyframe> { new Keyframe(0f, 1f), new Keyframe(knee, 1f) };
                for (int i = 1; i <= 8; i++)
                {
                    float t = i / 8f;
                    keys.Add(new Keyframe(knee + (1f - knee) * t, (1f - t) * (1f - t)));
                }
                curve = new AnimationCurve(keys.ToArray());
                for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                curves[key] = curve;
            }
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Custom;
            s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
            s.minDistance = Mathf.Min(r.full, silent);
            s.maxDistance = silent;
        }

        /// <summary>Volume (0..1) the curve gives at a distance, for tests.</summary>
        public static float VolumeAt(Range r, float distance)
        {
            if (distance <= r.full) return 1f;
            if (distance >= r.silent) return 0f;
            float t = (distance - r.full) / (r.silent - r.full);
            return (1f - t) * (1f - t);
        }
    }
}
