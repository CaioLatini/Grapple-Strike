using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Perfil da ilha vista de lado. Triangular = cone de rocha com uma face reta; Retangular = disco com duas faces.</summary>
    public enum IslandShape { Triangular, Retangular }

    /// <summary>Tamanho da ilha: G = grande (a ilha central de cada nível), P = pequena.</summary>
    public enum IslandSize { G, P }

    /// <summary>Uma ilha do mapa.</summary>
    public struct IslandSpec
    {
        /// <summary>Nível: 1 = n1 (de cabeça para baixo), 0 = n0 (duas faces), -1 = n-1 (normal).</summary>
        public int level;
        public IslandShape shape;
        public IslandSize size;
        /// <summary>Posição vista de cima, em metros (x = leste, y = norte). O centro do mapa é (0, 0).</summary>
        public Vector2 pos;
        /// <summary>Altura (m): da face jogável nas triangulares, do centro entre as duas faces nas retangulares.</summary>
        public float height;
        /// <summary>Semente do formato: muda contorno, relevo e enfeites.</summary>
        public int seed;
        /// <summary>Quanto a rocha alcança para os lados a partir do centro (m), medido no contorno de verdade.</summary>
        public float bound;
    }

    /// <summary>
    /// Mapa "Lapso Temporal": medidas das ilhas e o sorteio delas. Feito a partir do esboço human/lapso_temporal.
    /// O sorteio acontece no começo da partida e na troca de lados; todos os jogadores recebem a mesma semente.
    ///
    /// Unidades em METROS. Eixos: X = leste, Y = cima, Z = norte.
    /// </summary>
    public static class LapsoLayout
    {
        // ------------------------------------------------------------------ medidas gerais
        /// <summary>Lado do mapa inteiro (m).</summary>
        public const float MapSize = 500f;
        /// <summary>Distância vertical entre os níveis (m): as ilhas G ficam fixas em +150, 0 e -150 (o meio de cada faixa).</summary>
        public const float LevelGap = 150f;

        // ------------------------------------------------------------------ tamanhos das ilhas
        /// <summary>Raio da ilha G (m). 66 m de largura.</summary>
        public const float RadiusG = 33f;
        /// <summary>Raio da ilha P (m). 19 m de largura.</summary>
        public const float RadiusP = 9.5f;
        /// <summary>Espessura da ilha G (m): altura do cone da triangular, ou distância entre as faces da retangular.</summary>
        public const float ThicknessG = 12f;
        /// <summary>Espessura da ilha P (m).</summary>
        public const float ThicknessP = 3.5f;

        // ------------------------------------------------------------------ sorteio
        /// <summary>Quantas ilhas P o n1 e o n-1 recebem (sorteado entre os dois valores, inclusive).</summary>
        public const int SmallMin = 30, SmallMax = 50;
        /// <summary>Ilhas P extras do n0, sorteadas em qualquer lugar do nível, além das 16 fixas do esboço.</summary>
        public const int ExtraN0 = 16;
        /// <summary>Faixa de altura (m) em que as ilhas P de cada nível podem ficar.</summary>
        public static readonly Vector2 BandN1 = new Vector2(100f, 200f), BandN0 = new Vector2(-75f, 75f), BandNm1 = new Vector2(-200f, -100f);
        /// <summary>Folga mínima entre ilhas na vertical (m) quando uma está em cima da outra.</summary>
        public const float GapVertical = 5f;
        /// <summary>Folga mínima entre ilhas na horizontal (m) quando estão lado a lado.</summary>
        public const float GapHorizontal = 1f;

        /// <summary>
        /// Áreas onde a ilha G pode ser sorteada (delimitadores). n-1: zona noroeste; n1: zona sudeste. Cada área é um
        /// contorno irregular em volta do centro dado, com o raio dado (m).
        /// </summary>
        public static readonly Vector2 ZoneCenterNm1 = new Vector2(-150f, 150f), ZoneCenterN1 = new Vector2(150f, -150f);
        public const float ZoneRadius = 70f;

        public static float Radius(IslandSize s) => s == IslandSize.G ? RadiusG : RadiusP;
        public static float Thickness(IslandSize s) => s == IslandSize.G ? ThicknessG : ThicknessP;

        /// <summary>Altura (m) fixa da ilha G do nível.</summary>
        public static float LevelY(int level) => level * LevelGap;

        /// <summary>Formato das ilhas de cada nível: n1 e n-1 triangulares, n0 retangular.</summary>
        public static IslandShape ShapeOf(int level) => level == 0 ? IslandShape.Retangular : IslandShape.Triangular;

        public static string LevelName(int level) => level > 0 ? "n1" : level == 0 ? "n0" : "n-1";

        public static Vector2 Band(int level) => level > 0 ? BandN1 : level == 0 ? BandN0 : BandNm1;

        /// <summary>Contorno do delimitador (raio em cada direção), irregular para não parecer um círculo.</summary>
        public static float ZoneEdge(int level, float angle) =>
            ZoneRadius * (1f + 0.16f * Mathf.Sin(3f * angle + (level > 0 ? 1.3f : 0.2f)) + 0.08f * Mathf.Sin(5f * angle + 2.1f));

        public static Vector2 ZoneCenter(int level) => level > 0 ? ZoneCenterN1 : ZoneCenterNm1;

        public static bool InZone(int level, Vector2 p)
        {
            Vector2 d = p - ZoneCenter(level);
            return d.magnitude <= ZoneEdge(level, Mathf.Atan2(d.y, d.x));
        }

        // ------------------------------------------------------------------ n0: sempre igual visto de cima
        static readonly Vector2 GN0 = new Vector2(9.5f, -0.7f);

        static readonly Vector2[] PN0 =
        {
            new Vector2(9f, 61.1f), new Vector2(-0.1f, 104.3f), new Vector2(71.2f, -0.1f), new Vector2(42.6f, 32.7f), new Vector2(80.9f, 61.1f),
            new Vector2(-23.8f, 32.7f), new Vector2(-71.2f, 32.7f), new Vector2(-80.9f, 61.1f), new Vector2(-23.8f, -34f), new Vector2(-61.8f, -43.6f),
            new Vector2(-42.8f, -94.7f), new Vector2(42.8f, -33.7f), new Vector2(71.2f, -104.3f), new Vector2(80.9f, -34.2f), new Vector2(9f, -62.4f),
            new Vector2(-52.2f, -0.3f),
        };

        // ======================= sorteio =======================


        /// <summary>Vertical extent of the rock (m).</summary>
        public static Vector2 RockExtent(IslandSpec s)
        {
            float th = Thickness(s.size);
            if (s.shape == IslandShape.Retangular) return new Vector2(s.height - th * 0.5f - 0.5f, s.height + th * 0.5f + 0.5f);
            return s.level > 0 ? new Vector2(s.height, s.height + th * 1.3f) : new Vector2(s.height - th * 1.3f, s.height);
        }

        /// <summary>Vertical extent of the decorations on each playable face (m): one range, or two for the n0 discs.</summary>
        static Vector2[] PropExtents(IslandSpec s)
        {
            float th = Thickness(s.size), props = s.size == IslandSize.G ? 19f : 10f;
            if (s.shape == IslandShape.Retangular)
            {
                float top = s.size == IslandSize.G ? 13f : 7f, bottom = s.size == IslandSize.G ? 10f : 7f;
                return new[] { new Vector2(s.height + th * 0.5f, s.height + th * 0.5f + top), new Vector2(s.height - th * 0.5f - bottom, s.height - th * 0.5f) };
            }
            return new[] { s.level > 0 ? new Vector2(s.height - props, s.height) : new Vector2(s.height, s.height + props) };
        }

        /// <summary>How far from the center decorations can stand (m).</summary>
        static float PropRadius(IslandSpec s) => s.bound * (s.size == IslandSize.G ? 0.9f : 0.62f);

        static float Gap(Vector2 a, Vector2 b) => Mathf.Max(b.x - a.y, a.x - b.y);

        /// <summary>
        /// Two islands never touch: their rocks sit side by side (1 m apart) or one above the other (5 m apart), and the
        /// decorations of one never reach the other.
        /// </summary>
        public static bool Clear(IslandSpec a, IslandSpec b)
        {
            float d = Vector2.Distance(a.pos, b.pos);
            if (d - a.bound - b.bound < GapHorizontal && Gap(RockExtent(a), RockExtent(b)) < GapVertical) return false;
            if (!PropsClear(a, b, d) || !PropsClear(b, a, d)) return false;
            return true;
        }

        static bool PropsClear(IslandSpec a, IslandSpec b, float d)
        {
            if (d - PropRadius(a) - b.bound >= GapHorizontal) return true;
            Vector2 rock = RockExtent(b);
            foreach (var p in PropExtents(a)) if (Gap(p, rock) < GapHorizontal) return false;
            return true;
        }

        /// <summary>All islands for a seed: the G of each level first, then the P islands.</summary>
        public static IslandSpec[] Generate(int seed)
        {
            var rnd = new System.Random(seed);
            var list = new List<IslandSpec>();
            int n = 0;
            IslandSpec Make(int level, IslandSize size, Vector2 p, float y)
            {
                var s = new IslandSpec { level = level, shape = ShapeOf(level), size = size, pos = p, height = y, seed = seed * 31 + 7919 * (++n) + 104729 * (level + 2) };
                s.bound = IslandMesh.Bound(s);
                return s;
            }
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // the big islands: n0 fixed, n1 and n-1 anywhere inside their zones, always at +150 / -150
            list.Add(Make(0, IslandSize.G, GN0, 0f));
            foreach (int level in new[] { 1, -1 })
            {
                Vector2 c = ZoneCenter(level);
                Vector2 p = c;
                for (int tries = 0; tries < 200; tries++)
                {
                    var q = c + new Vector2(R(-1f, 1f), R(-1f, 1f)) * ZoneRadius * 1.25f;
                    if (InZone(level, q) && Mathf.Abs(q.x) < MapSize * 0.5f - RadiusG && Mathf.Abs(q.y) < MapSize * 0.5f - RadiusG) { p = q; break; }
                }
                list.Add(Make(level, IslandSize.G, p, LevelY(level)));
            }

            // n0 small islands: the 16 of the sketch (fixed seen from above, random height), plus 16 anywhere in the level
            foreach (var p in PN0) Place(list, rnd, () => Make(0, IslandSize.P, p, R(BandN0.x, BandN0.y)));
            float limN0 = MapSize * 0.5f - RadiusP * 1.4f;
            for (int i = 0; i < ExtraN0; i++)
                Place(list, rnd, () => Make(0, IslandSize.P, new Vector2(R(-limN0, limN0), R(-limN0, limN0)), R(BandN0.x, BandN0.y)));

            // n1 and n-1 small islands: random everywhere
            foreach (int level in new[] { 1, -1 })
            {
                int count = rnd.Next(SmallMin, SmallMax + 1);
                float lim = MapSize * 0.5f - RadiusP * 1.4f;
                Vector2 band = Band(level);
                for (int i = 0; i < count; i++)
                    Place(list, rnd, () => Make(level, IslandSize.P, new Vector2(R(-lim, lim), R(-lim, lim)), R(band.x, band.y)));
            }
            return list.ToArray();
        }

        /// <summary>Tries random spots until the island touches none of the others.</summary>
        static void Place(List<IslandSpec> list, System.Random rnd, System.Func<IslandSpec> make)
        {
            for (int tries = 0; tries < 80; tries++)
            {
                var s = make();
                bool ok = true;
                foreach (var o in list) if (!Clear(s, o)) { ok = false; break; }
                if (ok) { list.Add(s); return; }
            }
        }

        // ======================= spawns =======================

        /// <summary>How many spawn spots each big island of n1 / n-1 has (5x5 at most).</summary>
        public const int SpawnSlots = 10;

        /// <summary>Spawn spot on the face of a big island, in island space (face at y = 0).</summary>
        public static Vector2 SpawnSpot(int seed, int i, float faceRadius)
        {
            float start = (seed % 360) * Mathf.Deg2Rad;
            float r = faceRadius * 0.7f;
            float step = 3f / r;
            float a = start + (i - (SpawnSlots - 1) * 0.5f) * step;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
    }
}
