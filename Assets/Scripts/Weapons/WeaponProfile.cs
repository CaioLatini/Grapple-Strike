using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Em qual espaço do inventário a arma fica (tecla 1, 2 ou 3).</summary>
    public enum WeaponSlot { Primary = 0, Secondary = 1, Melee = 2 }

    /// <summary>Família da arma. Muda comportamentos específicos (faca usa golpes, escopeta dispara chumbos, sniper tem luneta...).</summary>
    public enum WeaponKind { Knife, Pistol, Rifle, LMG, Shotgun, Sniper, SMG }

    /// <summary>Iron = mira aberta (alça e massa), RedDot = mira holográfica com ponto vermelho, Scope = luneta.</summary>
    public enum SightType { None, Iron, RedDot, Scope }

    /// <summary>Parte do corpo atingida (Head/Body/Legs para tiros; os demais para golpes de faca).</summary>
    public enum HitRegion : byte { Head = 0, Body = 1, Legs = 2, KnifeLight = 3, KnifeHeavy = 4, KnifeLightBack = 5, KnifeHeavyBack = 6 }

    /// <summary>
    /// Ficha de uma arma. Todos os números de balanceamento das armas ficam aqui.
    ///
    /// Unidades usadas:
    ///  • ângulos em GRAUS (spread, recuo, FOV);
    ///  • distâncias em METROS;
    ///  • velocidades de movimento em UNIDADES DO CS por segundo (u/s), como no CS:GO (1 u = 2,54 cm; correr com faca = 250 u/s);
    ///  • tempos em SEGUNDOS.
    ///
    /// Como o tiro funciona: a bala sai na direção da mira + recuo acumulado (spray) + um desvio aleatório dentro de um cone
    /// cujo tamanho é a "imprecisão" (inaccuracy). A imprecisão = base + movimento + no ar + acúmulo por tiro.
    /// </summary>
    public class WeaponProfile
    {
        // ------------------------------------------------------------------ identidade
        /// <summary>Número da arma (use as constantes de <see cref="WeaponDB"/>). Também é o índice na lista.</summary>
        public int id;
        /// <summary>Nome mostrado no HUD, no arsenal e no killfeed.</summary>
        public string name;
        /// <summary>Descrição curta mostrada no arsenal (tecla B).</summary>
        public string desc;
        /// <summary>Espaço do inventário: Primary (1), Secondary (2) ou Melee (3).</summary>
        public WeaponSlot slot;
        /// <summary>Família da arma (faca, pistola, rifle, metralhadora, escopeta, sniper, submetralhadora).</summary>
        public WeaponKind kind;
        /// <summary>Fora do jogo: não aparece no arsenal e ninguém recebe. O número continua reservado (rede e modelos usam o id).</summary>
        public bool hidden;
        /// <summary>Nome do som de tiro gerado pelo sintetizador (Sfx.cs): pistol, magnum, rifle, rifle2, lmg, shotgun, sniper.</summary>
        public string sound;
        /// <summary>Silenciada: tiro abafado que só se ouve de perto (<see cref="SoundRange.ShotSilenced"/>) e clarão pequeno, sem luz.</summary>
        public bool silenced;
        /// <summary>Rajada sem recuo nem dispersão: as balas da rajada saem exatamente na mira (M60).</summary>
        public bool burstNoRecoil;

        // ------------------------------------------------------------------ dano
        /// <summary>Dano de cada bala no corpo, a curta distância (vida total = 100).</summary>
        public int damage;
        /// <summary>Multiplicador de dano na cabeça. 4 = como no CS (36 de dano vira 144 = morte).</summary>
        public float headMult = 4f;
        /// <summary>
        /// Queda de dano com a distância: o dano é multiplicado por este valor a cada 12,7 m (500 u, igual ao CS).
        /// 1 = sem queda; 0,98 = rifle (perde ~2% a cada 12,7 m); 0,45 = escopeta (perde mais da metade).
        /// </summary>
        public float rangeMod = 0.98f;
        /// <summary>Alcance máximo da bala (m). Além disso o tiro não acerta nada.</summary>
        public float range = 250f;
        /// <summary>Espessura máxima de parede que a bala atravessa (m), perdendo dano no caminho (wallbang). 0 = não atravessa.</summary>
        public float penetration;

        // ------------------------------------------------------------------ cadência e munição
        /// <summary>Cadência em tiros por minuto. 600 = um tiro a cada 0,1 s.</summary>
        public float rpm = 600f;
        /// <summary>Automática (segurar o botão atira sem parar) ou semiautomática (um clique por tiro).</summary>
        public bool auto;
        /// <summary>Modo rajada (tecla V alterna com o automático): tiros por clique; 0 = a arma não tem rajada.</summary>
        public int burst;
        /// <summary>Pausa depois de cada rajada (s): o recuo volta ao começo antes da próxima.</summary>
        public float burstPause = 0.3f;
        /// <summary>Cadência durante a rajada (tiros por minuto). 0 = a mesma de <see cref="rpm"/>.</summary>
        public float burstRpm;
        /// <summary>Multiplicador da imprecisão (spread) com o modo rajada ligado. 1 = igual ao automático; 0,05 = quase zero.</summary>
        public float burstInaccMul = 1f;
        /// <summary>A tecla V alterna entre semiautomática e automática (P9).</summary>
        public bool autoToggle;
        /// <summary>Balas no pente.</summary>
        public int mag;
        /// <summary>Balas de reserva (fora do pente) no começo do round.</summary>
        public int reserve;
        /// <summary>Tempo de recarga (s). Para escopeta com <see cref="shellReload"/>, é o tempo de CADA cartucho.</summary>
        public float reloadTime;
        /// <summary>Recarrega um cartucho por vez e pode ser interrompida atirando (escopeta pump).</summary>
        public bool shellReload;
        /// <summary>Duração da animação de sacar a arma (s). Não impede o tiro: trocar de arma zera o cooldown (quick-switch).</summary>
        public float deployTime = 0.6f;

        // ------------------------------------------------------------------ escopeta
        /// <summary>Quantos projéteis cada disparo solta (escopeta = 9, demais = 1).</summary>
        public int pellets = 1;
        /// <summary>Abertura do cone dos chumbos (graus). Quanto maior, mais espalhado.</summary>
        public float pelletSpread;

        // ------------------------------------------------------------------ precisão (spread)
        /// <summary>Imprecisão parado, em graus: o raio do cone onde a bala pode cair. Agachado reduz 25%.</summary>
        public float standInacc;
        /// <summary>Imprecisão EXTRA correndo na velocidade máxima (graus). Andando devagar (Shift) quase não soma.</summary>
        public float moveInacc;
        /// <summary>Imprecisão EXTRA no ar (graus). Pendurado no arpão conta pela metade.</summary>
        public float airInacc;
        /// <summary>Quanto cada tiro aumenta a imprecisão durante um spray (graus por tiro).</summary>
        public float perShotInacc;
        /// <summary>Velocidade com que essa imprecisão acumulada volta a zero (graus por segundo).</summary>
        public float inaccRecover = 5f;

        // ------------------------------------------------------------------ mobilidade
        /// <summary>Velocidade máxima correndo com a arma na mão (u/s). Faca 250, rifle ~215, metralhadora 195.</summary>
        public float maxSpeedU = 250f;
        /// <summary>Velocidade máxima com a luneta ativa (u/s). 0 = não muda.</summary>
        public float scopedSpeedU;

        // ------------------------------------------------------------------ luneta (sniper)
        /// <summary>FOV vertical de cada nível de zoom da luneta (graus). Menor = mais zoom. Null = sem luneta.</summary>
        public float[] zoomFovs;
        /// <summary>Imprecisão parado com a luneta ativa (graus). A sniper sem luneta usa <see cref="standInacc"/> (bem imprecisa).</summary>
        public float scopedInacc;
        /// <summary>Ferrolho: sai do zoom depois de cada tiro e volta sozinho quando a próxima bala estiver pronta.</summary>
        public bool boltAction;

        // ------------------------------------------------------------------ mira (botão direito, ADS)
        /// <summary>Tipo de mira: Iron (aberta), RedDot, Scope (luneta) ou None (facas: botão direito = golpe pesado).</summary>
        public SightType sight;
        /// <summary>Zoom ao mirar, como 1 / aumento: 0,667 = 1,5x (todos os red dots), 0,9 = 1,1x. 1 = sem zoom.</summary>
        public float adsFovMul = 0.85f;
        /// <summary>Multiplicador da imprecisão mirando. 0,5 = metade do spread.</summary>
        public float adsInaccMul = 0.6f;
        /// <summary>Multiplicador da velocidade de movimento mirando. 0,8 = anda 20% mais devagar.</summary>
        public float adsSpeedMul = 0.8f;
        /// <summary>Tempo para levantar a mira até o olho (s).</summary>
        public float adsTime = 0.16f;
        /// <summary>Distância visual entre o olho e a mira no modelo em primeira pessoa (m). Só estética.</summary>
        public float adsDistance = 0.18f;

        // ------------------------------------------------------------------ recuo (spray pattern)
        /// <summary>
        /// Quanto a mira sobe a cada tiro (graus). O padrão é fixo e aprendível como no CS: os primeiros
        /// <see cref="kickRiseShots"/> tiros sobem bastante, depois o spray "deita" e vai para os lados.
        /// A câmera mostra 45% do recuo; a mira da tela acompanha o resto e marca onde a bala vai.
        /// </summary>
        public float kickUp;
        /// <summary>Amplitude do zigue-zague lateral do spray (graus).</summary>
        public float kickSide;
        /// <summary>Quantos tiros sobem forte antes do spray estabilizar.</summary>
        public float kickRiseShots = 8f;
        /// <summary>Variação pseudoaleatória adicionada a cada tiro do padrão (graus).</summary>
        public float kickJitter;
        /// <summary>Rapidez com que a mira volta ao lugar quando você para de atirar (maior = volta mais rápido).</summary>
        public float punchDecay = 7f;
        /// <summary>Se maior que 0: tempo exato (s) para a mira e a precisão voltarem ao normal depois de cada tiro (Magnum = 0,5).</summary>
        public float recoverTime;

        // ------------------------------------------------------------------ faca
        /// <summary>Dano do golpe leve (botão esquerdo).</summary>
        public int knifeLight;
        /// <summary>Dano do golpe pesado (botão direito).</summary>
        public int knifeHeavy;
        /// <summary>Dano do golpe leve pelas costas.</summary>
        public int knifeLightBack;
        /// <summary>Dano do golpe pesado pelas costas (≥100 = mata na hora).</summary>
        public int knifeHeavyBack;
        /// <summary>Intervalo entre golpes leves (s).</summary>
        public float knifeLightRate;
        /// <summary>Intervalo entre golpes pesados (s).</summary>
        public float knifeHeavyRate;
        /// <summary>Alcance do golpe (m). O pesado alcança 85% disso.</summary>
        public float knifeRange;
        /// <summary>Precisão mostrada no arsenal: 100% = imprecisão parado 0°, 0% = 1° ou mais.</summary>
        public float AccuracyBar => Mathf.Clamp01(1f - standInacc);

        // ------------------------------------------------------------------ derivados
        public float MaxSpeed => maxSpeedU * SourceMovement.U;
        /// <summary>Som de tiro (o abafado quando silenciada) e até onde ele é ouvido.</summary>
        public string ShotSound => silenced ? sound + "_sil" : sound;
        public SoundRange.Range ShotRange => silenced ? SoundRange.ShotSilenced : SoundRange.Shot;
        /// <summary>Tamanho do clarão do cano (silenciada: bem menor e sem luz).</summary>
        public float FlashScale(float normal) => silenced ? normal * 0.35f : normal;
        public string SightLabel => sight == SightType.Iron ? "Mira aberta" : sight == SightType.RedDot ? "Red dot" : sight == SightType.Scope ? "Luneta" : "—";

        /// <summary>Spray pattern determinístico: recuo (lateral, para cima) do n-ésimo tiro de uma rajada.</summary>
        public Vector2 Kick(int i)
        {
            if (i == 0) return new Vector2(0f, kickUp * 0.55f);
            float rise = i < kickRiseShots ? 1f : 0.25f;
            float sideScale = i < kickRiseShots * 0.5f ? 0.25f : 1f;
            float side = Mathf.Sin(i * 0.52f + id * 1.3f) * kickSide * sideScale;
            float jitter = (Mathf.PerlinNoise(i * 0.37f, id * 1.7f) - 0.5f) * kickJitter;
            return new Vector2(side + jitter, kickUp * rise);
        }
    }

    /// <summary>Catálogo de armas do jogo. Edite os valores aqui para rebalancear (veja o significado de cada campo em <see cref="WeaponProfile"/>).</summary>
    public static class WeaponDB
    {
        /// <summary>
        /// Números das armas (são os índices em <see cref="All"/>, usados pela rede e pelos modelos: nunca reordene).
        /// Machete (1) e R4 (5) saíram do jogo (hidden) mas o número continua reservado.
        /// </summary>
        public const int Katana = 0, Machete = 1, P9 = 2, Magnum = 3, AR7 = 4, R4 = 5, M60 = 6, Shotgun = 7, Sniper = 8, P67 = 9;

        public static readonly WeaponProfile[] All =
        {
            // ============================== CORPO A CORPO ==============================
            // A única arma branca: fica sempre no espaço 3 e não aparece no arsenal.
            new WeaponProfile
            {
                id = Katana, name = "Katana", desc = "Lâmina longa: 100 de dano em qualquer golpe, alcance de 4 m. Esquerdo = corte horizontal, direito = vertical.",
                slot = WeaponSlot.Melee, kind = WeaponKind.Knife, maxSpeedU = 250f, deployTime = 0.45f,
                knifeLight = 100, knifeLightBack = 100, knifeHeavy = 100, knifeHeavyBack = 100, // esquerdo = horizontal, direito = vertical
                knifeLightRate = 1.25f, knifeHeavyRate = 1.25f, knifeRange = 3.96f // um golpe a cada 1,25 s; alcance 2,2 m + 80%, medido do olho
            },
            new WeaponProfile
            {
                id = Machete, name = "Machete", desc = "Fora do jogo.", hidden = true,
                slot = WeaponSlot.Melee, kind = WeaponKind.Knife, maxSpeedU = 240f, deployTime = 0.55f,
                knifeLight = 55, knifeLightBack = 110, knifeHeavy = 90, knifeHeavyBack = 200,
                knifeLightRate = 0.7f, knifeHeavyRate = 1.3f, knifeRange = 2.0f
            },

            // ============================== PISTOLAS ==============================
            new WeaponProfile
            {
                id = P9, name = "P9 Vespa", desc = "Pistola 9mm silenciada com red dot, precisa, pente grande. V alterna semiautomática / automática.", sound = "pistol", silenced = true,
                slot = WeaponSlot.Secondary, kind = WeaponKind.Pistol,
                damage = 28, rangeMod = 0.85f, penetration = 0.12f, // 28 = dano 20% no arsenal (28 / 140)
                rpm = 585f, auto = false, autoToggle = true, mag = 20, reserve = 120, reloadTime = 2.2f, deployTime = 0.5f,
                standInacc = 0.15f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0.55f, inaccRecover = 5f, // precisão 85%; 585 rpm = cadência 65%
                maxSpeedU = 240f,
                kickUp = 1.3f, kickSide = 0.3f, kickRiseShots = 4f, kickJitter = 0.3f,
                sight = SightType.RedDot, adsFovMul = 0.667f, adsInaccMul = 0.7f, adsSpeedMul = 0.85f, adsTime = 0.12f, adsDistance = 0.26f
            },
            new WeaponProfile
            {
                id = Magnum, name = "Magnum Trovão", desc = "Calibre .50: dois tiros no peito matam (60 cada), um tiro na cabeça derruba. Volta do recuo em 0,5 s.", sound = "magnum",
                slot = WeaponSlot.Secondary, kind = WeaponKind.Pistol,
                damage = 60, rangeMod = 0.96f, penetration = 0.35f, // 2 no peito matam até ~60 m (60 x 0,96^(d/12,7) >= 50)
                rpm = 267f, auto = false, mag = 7, reserve = 35, reloadTime = 2.2f, deployTime = 0.6f,
                standInacc = 0.3f, moveInacc = 0f, airInacc = 0f, perShotInacc = 2.8f, inaccRecover = 5.6f, recoverTime = 0.5f,
                maxSpeedU = 230f,
                kickUp = 4f, kickSide = 0.8f, kickRiseShots = 3f, kickJitter = 0.6f,
                sight = SightType.RedDot, adsFovMul = 0.667f, adsInaccMul = 0.6f, adsSpeedMul = 0.85f, adsTime = 0.14f, adsDistance = 0.24f
            },

            // ============================== RIFLES ==============================
            new WeaponProfile
            {
                id = AR7, name = "AR-7 Falcão", desc = "Fuzil pesado: 35 no corpo, 110 na cabeça (mata). Recuo moderado.", sound = "rifle",
                slot = WeaponSlot.Primary, kind = WeaponKind.Rifle,
                damage = 35, headMult = 110f / 35f, rangeMod = 0.98f, penetration = 0.45f,
                rpm = 600f, auto = true, mag = 30, reserve = 90, reloadTime = 2.45f,
                standInacc = 0.22f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0.28f, inaccRecover = 5f,
                maxSpeedU = 215f,
                kickUp = 0.525f, kickSide = 0.45f, kickRiseShots = 9f, kickJitter = 0.175f, // recuo -50%
                sight = SightType.Iron, adsFovMul = 0.8f, adsInaccMul = 0.55f, adsSpeedMul = 0.8f, adsTime = 0.18f, adsDistance = 0.15f
            },
            new WeaponProfile
            {
                id = R4, name = "R4 Tempest", desc = "Fora do jogo.", sound = "rifle2", hidden = true,
                slot = WeaponSlot.Primary, kind = WeaponKind.Rifle,
                damage = 33, rangeMod = 0.97f, penetration = 0.4f,
                rpm = 666f, auto = true, mag = 30, reserve = 90, reloadTime = 3.1f,
                standInacc = 0.17f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0.22f, inaccRecover = 5f,
                maxSpeedU = 225f,
                kickUp = 0.85f, kickSide = 0.6f, kickRiseShots = 9f, kickJitter = 0.25f,
                sight = SightType.RedDot, adsFovMul = 0.667f, adsInaccMul = 0.5f, adsSpeedMul = 0.8f, adsTime = 0.17f, adsDistance = 0.17f
            },

            // ============================== METRALHADORA LEVE ==============================
            new WeaponProfile
            {
                id = M60, name = "M60 Bigorna", desc = "Metralhadora leve silenciada com mira aberta: 50 balas, 35 no corpo, 90 na cabeça. Pesada. V alterna para rajada de 3 sem recuo: as 3 balas saem exatamente na mira.", sound = "lmg", silenced = true,
                slot = WeaponSlot.Primary, kind = WeaponKind.LMG,
                damage = 35, headMult = 90f / 35f, rangeMod = 0.97f, penetration = 0.5f,
                rpm = 675f, auto = true, burst = 3, burstRpm = 750f, burstPause = 0.3f, burstInaccMul = 0f, burstNoRecoil = true, mag = 50, reserve = 150, reloadTime = 4.6f, deployTime = 0.9f, // 675 = cadência 75%
                standInacc = 0.6f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0.12f, inaccRecover = 4f,
                maxSpeedU = 195f,
                kickUp = 0.7f, kickSide = 1.0f, kickRiseShots = 12f, kickJitter = 0.6f,
                sight = SightType.Iron, adsFovMul = 0.8f, adsInaccMul = 0.65f, adsSpeedMul = 0.7f, adsTime = 0.25f, adsDistance = 0.18f
            },

            // ============================== ESCOPETA ==============================
            new WeaponProfile
            {
                id = Shotgun, name = "Escopeta Brava", desc = "Pump de 9 chumbos. Devastadora de perto.", sound = "shotgun",
                slot = WeaponSlot.Primary, kind = WeaponKind.Shotgun,
                damage = 22, rangeMod = 0.45f, range = 60f, penetration = 0f,
                rpm = 135f, auto = false, mag = 7, reserve = 32, reloadTime = 0.48f, shellReload = true, // 135 = cadência 15%
                pellets = 9, pelletSpread = 2.2f, // era 3,2
                standInacc = 0.5f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0f, inaccRecover = 5f,
                maxSpeedU = 220f,
                kickUp = 5f, kickSide = 1f, kickRiseShots = 1f, kickJitter = 0.5f,
                sight = SightType.Iron, adsFovMul = 0.9f, adsInaccMul = 0.7f, adsSpeedMul = 0.85f, adsTime = 0.15f, adsDistance = 0.17f
            },

            // ============================== SNIPER ==============================
            // Precisão total sempre: sem luneta, correndo, no ar ou pendurado no arpão a bala vai exatamente na mira.
            new WeaponProfile
            {
                id = Sniper, name = "Lança-500", desc = "Rifle de precisão: um tiro no corpo mata. Precisão total, até sem luneta e no ar.", sound = "sniper",
                slot = WeaponSlot.Primary, kind = WeaponKind.Sniper,
                damage = 115, rangeMod = 0.99f, range = 400f, penetration = 0.9f,
                rpm = 41f, auto = false, mag = 5, reserve = 30, reloadTime = 3.6f, deployTime = 1.0f, boltAction = true,
                standInacc = 0f, scopedInacc = 0f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0f,
                maxSpeedU = 150f, scopedSpeedU = 100f, zoomFovs = new[] { 30f, 12f }, sight = SightType.Scope, // 150 = mobilidade 60%
                kickUp = 0f, kickSide = 0f, kickRiseShots = 1f, kickJitter = 0f // sem tranco na mira: ela não balança depois do tiro
            },

            // ============================== SUBMETRALHADORA ==============================
            new WeaponProfile
            {
                id = P67, name = "P67 Vespeiro", desc = "Submetralhadora bullpup: cadência máxima, 15 de dano.", sound = "smg",
                slot = WeaponSlot.Primary, kind = WeaponKind.SMG,
                damage = 15, rangeMod = 0.86f, range = 180f, penetration = 0.2f,
                rpm = 900f, auto = true, mag = 50, reserve = 150, reloadTime = 3.0f, deployTime = 0.5f,
                standInacc = 0.2f, moveInacc = 0f, airInacc = 0f, perShotInacc = 0.03f, inaccRecover = 6f,
                maxSpeedU = 240f,
                kickUp = 0.45f, kickSide = 0.45f, kickRiseShots = 10f, kickJitter = 0.3f, punchDecay = 9f,
                sight = SightType.RedDot, adsFovMul = 0.667f, adsInaccMul = 0.6f, adsSpeedMul = 0.85f, adsTime = 0.13f, adsDistance = 0.2f
            },
        };

        /// <summary>Name / description in the chosen language.</summary>
        public static string Name(WeaponProfile d) => Loc.T(d.name);
        public static string Name(int id) => Loc.T(Get(id).name);
        public static string Desc(WeaponProfile d) => Loc.T(d.desc);

        public static WeaponProfile Get(int id) => id >= 0 && id < All.Length ? All[id] : All[AR7];

        public static bool IsValidFor(int id, WeaponSlot slot) => id >= 0 && id < All.Length && All[id].slot == slot && !All[id].hidden;
    }
}
