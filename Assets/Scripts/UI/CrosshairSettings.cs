using System;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Modelos base da retícula. Circulo = quatro arcos; Ponto = quadrado; Cruz = quatro traços.</summary>
    public enum CrosshairStyle { Circulo, Ponto, Cruz }

    /// <summary>
    /// Ajustes de UM modelo de retícula. Cada modelo guarda os seus, então trocar de modelo não perde nada.
    /// Tamanhos em PIXELS numa tela 1080p (em outras resoluções a retícula acompanha a altura da tela).
    /// </summary>
    [Serializable]
    public class CrosshairConfig
    {
        /// <summary>Modelo a que estes ajustes pertencem.</summary>
        public CrosshairStyle style;
        /// <summary>Cor (vermelho, verde e azul de 0 a 1).</summary>
        public float r = 1f, g = 1f, b = 1f;
        /// <summary>Opacidade da retícula inteira, com o contorno: 1 = sólida.</summary>
        public float opacity = 1f;
        /// <summary>Círculo: raio. Ponto: lado do quadrado. Cruz: comprimento de cada traço.</summary>
        public float size = 4f;
        /// <summary>Espessura dos arcos ou dos traços (não vale para o Ponto).</summary>
        public float thickness = 2f;
        /// <summary>Cruz: espaço livre entre o centro e cada traço. Círculo: abertura entre os arcos, em GRAUS.</summary>
        public float gap;
        /// <summary>Espessura do contorno preto. 0 = sem contorno.</summary>
        public float outline;
        /// <summary>Desenha também um ponto no centro (Círculo e Cruz).</summary>
        public bool centerDot;
        /// <summary>Abre quando a precisão cai: andando, no ar ou atirando (Círculo e Cruz).</summary>
        public bool dynamic;

        public Color Color => new Color(r, g, b, opacity);
        public bool CanOpen => style != CrosshairStyle.Ponto;

        public void SetRgb(Color c) { r = c.r; g = c.g; b = c.b; }
        public CrosshairConfig Clone() => (CrosshairConfig)MemberwiseClone();

        /// <summary>Keeps values inside the menu limits (a damaged save must never break the HUD).</summary>
        public void Clamp()
        {
            var l = CrosshairLimits.For(style);
            r = Safe(r, 0f, 1f, 1f);
            g = Safe(g, 0f, 1f, 1f);
            b = Safe(b, 0f, 1f, 1f);
            opacity = Safe(opacity, CrosshairLimits.MinOpacity, 1f, 1f);
            size = Safe(size, l.size.x, l.size.y, l.size.x);
            thickness = Safe(thickness, l.thickness.x, l.thickness.y, l.thickness.x);
            gap = Safe(gap, l.gap.x, l.gap.y, l.gap.x);
            outline = Safe(outline, 0f, CrosshairLimits.MaxOutline, 0f);
        }

        static float Safe(float v, float min, float max, float fallback) => float.IsNaN(v) ? fallback : Mathf.Clamp(v, min, max);
    }

    /// <summary>Limites dos controles do menu (x = mínimo, y = máximo).</summary>
    public struct CrosshairLimits
    {
        public const float MinOpacity = 0.2f, MaxOutline = 4f;

        public Vector2 size, thickness, gap;

        public static CrosshairLimits For(CrosshairStyle s)
        {
            switch (s)
            {
                case CrosshairStyle.Circulo: return new CrosshairLimits { size = new Vector2(5f, 40f), thickness = new Vector2(1f, 6f), gap = new Vector2(0f, 80f) };
                case CrosshairStyle.Ponto: return new CrosshairLimits { size = new Vector2(1f, 16f), thickness = new Vector2(1f, 6f), gap = new Vector2(0f, 20f) };
                default: return new CrosshairLimits { size = new Vector2(1f, 25f), thickness = new Vector2(1f, 6f), gap = new Vector2(0f, 20f) };
            }
        }
    }

    /// <summary>Retícula escolhida e ajustes salvos de cada modelo.</summary>
    public static class CrosshairSettings
    {
        /// <summary>
        /// Dispersão (graus) que NÃO abre a retícula dinâmica. Cobre todas as armas paradas (menos a sniper sem luneta),
        /// então parado a retícula fica igual à prévia do menu.
        /// </summary>
        public const float RestSpread = 0.6f;

        public static readonly string[] Names = { "Círculo", "Ponto", "Cruz" };

        /// <summary>Tests use another prefix so they never touch the player's crosshair.</summary>
        public static string KeyPrefix = "gs_xh_";

        static CrosshairConfig[] all;
        static CrosshairStyle selected = CrosshairStyle.Cruz;

        /// <summary>Os três modelos base, como aparecem antes de qualquer ajuste.</summary>
        public static CrosshairConfig Default(CrosshairStyle s)
        {
            switch (s)
            {
                case CrosshairStyle.Circulo:
                    return new CrosshairConfig { style = s, opacity = 0.85f, size = 16.5f, thickness = 2f, gap = 43f, outline = 0f, dynamic = true };
                case CrosshairStyle.Ponto:
                    return new CrosshairConfig { style = s, size = 3f, outline = 2f };
                default:
                    return new CrosshairConfig { style = s, r = 0f, g = 0.9f, b = 1f, size = 4f, thickness = 2f, gap = 2f, outline = 1f, dynamic = true };
            }
        }

        /// <summary>The crosshair in use. Edit it and call <see cref="Save"/>.</summary>
        public static CrosshairConfig Current
        {
            get
            {
                if (all == null) Load();
                return all[(int)selected];
            }
        }

        public static void Select(CrosshairStyle s)
        {
            if (all == null) Load();
            selected = s;
            Save();
        }

        public static void ResetCurrent()
        {
            if (all == null) Load();
            all[(int)selected] = Default(selected);
            Save();
        }

        public static void Save()
        {
            Current.Clamp();
            PlayerPrefs.SetInt(KeyPrefix + "style", (int)selected);
            PlayerPrefs.SetString(KeyPrefix + selected, JsonUtility.ToJson(Current));
        }

        public static void Load()
        {
            int n = Names.Length;
            all = new CrosshairConfig[n];
            for (int i = 0; i < n; i++)
            {
                var s = (CrosshairStyle)i;
                var c = Default(s);
                string json = PlayerPrefs.GetString(KeyPrefix + s, "");
                if (json.Length > 0)
                {
                    try { JsonUtility.FromJsonOverwrite(json, c); }
                    catch (ArgumentException) { c = Default(s); }
                }
                c.style = s;
                c.Clamp();
                all[i] = c;
            }
            selected = (CrosshairStyle)Mathf.Clamp(PlayerPrefs.GetInt(KeyPrefix + "style", (int)CrosshairStyle.Cruz), 0, n - 1);
        }

        /// <summary>Deletes everything saved under the current prefix (tests).</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(KeyPrefix + "style");
            for (int i = 0; i < Names.Length; i++) PlayerPrefs.DeleteKey(KeyPrefix + (CrosshairStyle)i);
            all = null;
            selected = CrosshairStyle.Cruz;
        }
    }
}
