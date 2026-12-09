using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Pacífico (does not shoot), Comum (relaxed, for learning) and Difícil (the old Comum).</summary>
    public enum BotSkill : byte { Pacifico = 0, Comum = 1, Dificil = 2 }

    /// <summary>
    /// Ficha de dificuldade dos bots. Todos os números de comportamento dos bots ficam aqui.
    ///
    /// Os bots usam exatamente o mesmo movimento, arpão e armas dos jogadores (inclusive spread e recuo);
    /// estes parâmetros só controlam as "decisões" e a "mão" deles.
    /// Unidades: ângulos em GRAUS, tempos em SEGUNDOS, distâncias em METROS, velocidades em u/s (unidades do CS).
    /// </summary>
    public class BotProfile
    {
        public static readonly string[] Names = { "Pacífico", "Comum", "Difícil" };

        // ------------------------------------------------------------------ combate
        /// <summary>Se o bot atira. Falso = alvo de treino que só se movimenta.</summary>
        public bool shoots;
        /// <summary>Tempo mínimo de reação (s) entre VER um inimigo e começar a atirar nele.</summary>
        public float reactionMin;
        /// <summary>Tempo máximo de reação (s). A cada inimigo novo é sorteado um valor entre o mínimo e o máximo.</summary>
        public float reactionMax;
        /// <summary>Velocidade máxima com que o bot gira a mira (graus por segundo). Humano médio ≈ 200–400.</summary>
        public float turnSpeed;
        /// <summary>
        /// Erro de mira (graus): a mira do bot oscila lentamente em volta do alvo com esta amplitude.
        /// No Comum o erro cresce quando o alvo está correndo. 1° a 20 m ≈ 35 cm de erro.
        /// </summary>
        public float aimError;
        /// <summary>Quanto do recuo do spray o bot compensa puxando o mouse para baixo (0 = nada, 1 = perfeito).</summary>
        public float recoilComp;
        /// <summary>Chance (0–1) de mirar na cabeça em vez do peito. Sorteada de novo a cada 1,5 s.</summary>
        public float headChance;
        /// <summary>
        /// O bot só aperta o gatilho quando a linha da bala está a menos de X graus do ponto que ele quer acertar.
        /// Menor = espera a mira ficar boa antes de atirar (mais preciso, mais lento). Dobra de valor a menos de 8 m.
        /// </summary>
        public float fireThreshold;
        /// <summary>Mínimo de tiros por rajada antes de pausar.</summary>
        public int burstMin;
        /// <summary>Máximo de tiros por rajada antes de pausar.</summary>
        public int burstMax;
        /// <summary>Pausa mínima entre rajadas (s), para o recuo voltar.</summary>
        public float pauseMin;
        /// <summary>Pausa máxima entre rajadas (s).</summary>
        public float pauseMax;
        /// <summary>Counter-strafe: para de andar (dando um toque na direção oposta) antes de atirar, como no CS. Muito mais preciso.</summary>
        public bool counterStrafe;

        // ------------------------------------------------------------------ percepção
        /// <summary>Campo de visão (graus). Inimigos fora deste cone não são vistos (exceto a menos de 5 m).</summary>
        public float fov;
        /// <summary>Distância máxima em que o bot enxerga um inimigo (m). Paredes sempre bloqueiam a visão.</summary>
        public float sightRange;

        // ------------------------------------------------------------------ movimento
        /// <summary>Intervalo mínimo (s) entre usos do arpão para se locomover.</summary>
        public float hookMin;
        /// <summary>Intervalo máximo (s) entre usos do arpão para se locomover.</summary>
        public float hookMax;
        /// <summary>Velocidade (u/s) que o bot tenta atingir fazendo bhop com air strafe. Acima disso só mantém. Chão normal = 250.</summary>
        public float bhopSpeedCap;

        public static BotProfile Get(BotSkill s)
        {
            switch (s)
            {
                case BotSkill.Pacifico:
                    return new BotProfile
                    {
                        shoots = false,
                        reactionMin = 9f, reactionMax = 9f,
                        turnSpeed = 320f, aimError = 4f, recoilComp = 0f, headChance = 0f, fireThreshold = 0f,
                        burstMin = 1, burstMax = 1, pauseMin = 1f, pauseMax = 1f, counterStrafe = false,
                        fov = 140f, sightRange = 90f,
                        hookMin = 3.5f, hookMax = 7f, bhopSpeedCap = 420f,
                    };
                case BotSkill.Comum:
                    // relaxed: slow to react and to turn, misses more (more still when you move), short bursts,
                    // sees less and moves around less
                    return new BotProfile
                    {
                        shoots = true,
                        reactionMin = 0.75f, reactionMax = 1.15f,
                        turnSpeed = 165f, aimError = 3.8f, recoilComp = 0.1f, headChance = 0.05f, fireThreshold = 4.5f,
                        burstMin = 2, burstMax = 4, pauseMin = 0.5f, pauseMax = 0.9f, counterStrafe = false,
                        fov = 95f, sightRange = 70f,
                        hookMin = 8f, hookMax = 13f, bhopSpeedCap = 320f,
                    };
                default: // Difícil (the old Comum)
                    return new BotProfile
                    {
                        shoots = true,
                        reactionMin = 0.45f, reactionMax = 0.75f,
                        turnSpeed = 230f, aimError = 2.6f, recoilComp = 0.3f, headChance = 0.12f, fireThreshold = 3.5f,
                        burstMin = 3, burstMax = 6, pauseMin = 0.3f, pauseMax = 0.6f, counterStrafe = false,
                        fov = 110f, sightRange = 90f,
                        hookMin = 6f, hookMax = 10f, bhopSpeedCap = 380f,
                    };
            }
        }
    }
}
