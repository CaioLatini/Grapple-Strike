namespace GrappleStrike
{
    /// <summary>
    /// Regras de física do jogador: dano de queda e de batida, giro no ar, gravidade das ilhas do Lapso Temporal e o
    /// limite do mapa. Velocidades em u/s (a unidade do velocímetro do jogo; 1 u = 2,54 cm), distâncias em metros.
    /// </summary>
    public static class PhysicsRules
    {
        // ------------------------------------------------------------------ dano de queda (todos os mapas)
        /// <summary>
        /// A queda é medida pela velocidade com que você bate no chão (a parte da velocidade contra o chão), não pela
        /// altura. Assim, descer pela corda do arpão (o balanço troca velocidade vertical por horizontal) e pousar numa
        /// rampa amortecem a queda, e correr rente ao chão em alta velocidade não machuca. Cair de cabeça não dobra mais.
        /// As faixas abaixo estão em metros de queda livre, para ficar fácil de ajustar: a velocidade equivalente é
        /// calculada por <see cref="FallSpeedU"/>. No Lapso Temporal não há dano de queda.
        /// </summary>
        public const float FallSafeHeight = 10f;
        /// <summary>Queda livre (m) que mata de vida cheia. Entre as duas, o dano cresce em linha reta com a velocidade.</summary>
        public const float FallLethalHeight = 35f;
        /// <summary>Dano logo acima da queda segura.</summary>
        public const int FallMinDamage = 5;
        /// <summary>Dano na queda letal (ou mais rápida).</summary>
        public const int FallMaxDamage = 100;
        /// <summary>Gravidade do jogo (u/s²), a mesma do SourceMovement.</summary>
        public const float GravityU = 800f;

        // ------------------------------------------------------------------ dano de batida (todos os mapas)
        /// <summary>Velocidade contra a parede (u/s) a partir da qual uma batida machuca (10 de dano).</summary>
        public const float CrashMinSpeedU = 900f;
        /// <summary>Velocidade contra a parede (u/s) que dá 100 de dano.</summary>
        public const float CrashMaxSpeedU = 3200f;
        public const int CrashMinDamage = 10, CrashMaxDamage = 100;
        /// <summary>
        /// Só é "batida bruta" se, depois do choque, sobrar no máximo esta fração da velocidade. Raspar na parede de
        /// lado (perdendo pouca velocidade) não machuca.
        /// </summary>
        public const float CrashSpeedLeft = 0.5f;

        // ------------------------------------------------------------------ giro no ar e pouso (todos os mapas)
        /// <summary>
        /// Velocidade do giro de lado com Q/E no ar (graus por segundo). É constante: gira enquanto a tecla estiver
        /// apertada e para quando soltar. No chão, Q/E continuam sendo o lean. O mouse só mexe a cabeça para cima e
        /// para baixo (no chão e no ar); o corpo não gira para frente nem para trás.
        /// </summary>
        public const float RollSpeed = 180f;
        /// <summary>
        /// Pouso: se o corpo estiver inclinado até este ângulo (graus) em relação ao chão, ele se endireita aos poucos.
        /// Mais inclinado que isso (muito de lado ou de cabeça), o boneco cai, rola com física solta e depois se levanta.
        /// </summary>
        public const float SoftLandAngle = 60f;
        /// <summary>Rapidez com que o corpo se endireita no chão (maior = mais rápido; 10 leva uns 0,3 s).</summary>
        public const float SoftLandRate = 10f;
        /// <summary>Queda: tempo máximo (s) rolando antes de levantar, mesmo que o corpo ainda não tenha parado.</summary>
        public const float KnockMaxTumble = 4f;
        /// <summary>Queda: abaixo destas velocidades (m/s e graus/s) por um instante, o corpo é considerado parado.</summary>
        public const float KnockStillSpeed = 0.4f, KnockStillSpin = 40f;
        /// <summary>Queda: atrito do corpo rolando no chão (0 = sabão, 1 = borracha).</summary>
        public const float KnockFriction = 0.7f;
        /// <summary>Levantar: quanto dura cada parte (s). Caído de costas, ele senta, ajoelha e fica de pé; de frente ou de lado, ajoelha e fica de pé.</summary>
        public const float GetUpTurn = 0.35f, GetUpSitHold = 0.35f, GetUpSitToKneel = 0.5f, GetUpKneelHold = 0.2f, GetUpKneelToStand = 0.6f;

        // ------------------------------------------------------------------ gravidade das ilhas (Lapso Temporal)
        /// <summary>Força normal (m/s²): a mesma gravidade dos outros mapas (800 u/s²). As ilhas G puxam com esta força.</summary>
        public const float NormalGravity = 800f * SourceMovement.U;
        /// <summary>Ilha G: até esta distância do chão (m) a gravidade é total.</summary>
        public const float BigFullRange = 4f;
        /// <summary>Ilha G: até esta distância (m) a gravidade cai para 50%. Mais longe que isso, zero.</summary>
        public const float BigHalfRange = 8f;
        /// <summary>Ilha P: força em relação à normal (0,5 = metade).</summary>
        public const float SmallStrength = 0.5f;
        /// <summary>Ilha P: até esta distância (m, 1,5 boneco) a força dela é total.</summary>
        public const float SmallFullRange = 2.75f;
        /// <summary>Ilha P: até esta distância (m, 2 bonecos) cai para 50%. Mais longe, zero.</summary>
        public const float SmallHalfRange = 3.66f;
        /// <summary>
        /// Atrito da parte não habitável das ilhas triangulares (o cone de rocha), em relação ao normal.
        /// Quase zero: dá para andar, mas não dá para frear.
        /// </summary>
        public const float ConeFriction = 0.03f;
        /// <summary>
        /// A gravidade só existe sobre as faces retas jogáveis (n1 e n-1: a face de cima; n0: as duas faces). Ela vale
        /// na coluna em cima da face, que vai até esta distância (m) além da borda dela. Nas laterais das ilhas, zero.
        /// </summary>
        public const float FaceGravityMargin = 1f;
        /// <summary>Quanto um ponto pode estar abaixo da face (m, relevo e pés) e ainda ser puxado por ela.</summary>
        public const float FaceGravityDepth = 1f;

        // ------------------------------------------------------------------ limite do mapa (Lapso Temporal)
        /// <summary>
        /// A área do mapa é uma caixa: 500 x 500 m na horizontal e, na vertical, do fundo do n-1 (-200 m) ao topo do
        /// n1 (+200 m). Entre as ilhas, dentro dela, não há limite. A esta distância (m) para fora da caixa aparece o
        /// aviso de que você está à deriva no espaço.
        /// </summary>
        public const float DriftWarning = 70f;
        /// <summary>A esta distância (m) para fora da caixa do mapa começa a contagem regressiva.</summary>
        public const float DriftDeath = 80f;
        /// <summary>Segundos além dos 80 m até morrer. Voltar para dentro cancela a contagem.</summary>
        public const float DriftTime = 4f;

        // ------------------------------------------------------------------ cálculos
        /// <summary>Damage of a fall from this height (m).</summary>
        /// <summary>Speed (u/s) reached falling freely from this height (m).</summary>
        public static float FallSpeedU(float heightM) => UnityEngine.Mathf.Sqrt(2f * GravityU * UnityEngine.Mathf.Max(0f, heightM) / 0.0254f);

        /// <summary>Fall damage for the speed into the ground at touchdown (u/s).</summary>
        public static int FallDamage(float speedIntoGroundU)
        {
            float safe = FallSpeedU(FallSafeHeight), lethal = FallSpeedU(FallLethalHeight);
            if (speedIntoGroundU <= safe) return 0;
            float t = UnityEngine.Mathf.Clamp01((speedIntoGroundU - safe) / (lethal - safe));
            return UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Lerp(FallMinDamage, FallMaxDamage, t));
        }

        /// <summary>Fall damage of a straight free fall from this height (tests, docs).</summary>
        public static int FallDamageForHeight(float heightM) => FallDamage(FallSpeedU(heightM));

        public static int CrashDamage(float impactU)
        {
            if (impactU < CrashMinSpeedU) return 0;
            float t = UnityEngine.Mathf.Clamp01((impactU - CrashMinSpeedU) / (CrashMaxSpeedU - CrashMinSpeedU));
            return UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Lerp(CrashMinDamage, CrashMaxDamage, t));
        }
    }
}
