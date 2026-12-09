using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Como a arma prepara o próximo tiro. Auto = sozinha; Pump = bomba (escopeta); Bolt = ferrolho manual (sniper).</summary>
    public enum ActionStyle { Auto, Pump, Bolt }

    /// <summary>Tipo de recarga. Magazine = troca de carregador; Shells = cartucho por cartucho; Revolver = tambor; None = facas.</summary>
    public enum ReloadStyle { None, Magazine, Shells, Revolver }

    /// <summary>
    /// O que acontece no fim de uma recarga feita com a arma VAZIA.
    /// SlideRelease = o ferrolho estava travado atrás e solta; Charge = a mão puxa a alavanca; BoltCycle = abre e fecha o ferrolho manual.
    /// </summary>
    public enum RackStyle { None, SlideRelease, Charge, BoltCycle }

    /// <summary>Cápsula ejetada: None = nenhuma, Pistol, Rifle ou Shell (cartucho vermelho de escopeta).</summary>
    public enum CasingKind { None, Pistol, Rifle, Shell }

    /// <summary>
    /// Momentos da bomba / ferrolho manual, em FRAÇÃO do intervalo entre tiros (0 = tiro, 1 = pode atirar de novo).
    /// Como é fração, a animação acompanha a cadência: mude o rpm da arma e a bomba acelera ou desacelera junto.
    /// </summary>
    public struct ManualTiming
    {
        /// <summary>Começa a destravar (ferrolho: levantar a alavanca). Na bomba é igual a <see cref="unlocked"/>.</summary>
        public float start;
        /// <summary>Destravado: começa a puxar para trás.</summary>
        public float unlocked;
        /// <summary>Todo para trás: a cápsula é ejetada aqui.</summary>
        public float back;
        /// <summary>Começa a empurrar para frente.</summary>
        public float forward;
        /// <summary>Todo para frente (nova bala na câmara).</summary>
        public float closed;
        /// <summary>Travado (ferrolho: alavanca abaixada). Na bomba é igual a <see cref="closed"/>. Deve ser menor que 1.</summary>
        public float locked;
    }

    /// <summary>Momentos da troca de carregador, em FRAÇÃO do tempo de recarga (reloadTime do WeaponProfile).</summary>
    public struct ReloadTiming
    {
        /// <summary>A mão chega ao carregador e começa a soltá-lo.</summary>
        public float grab;
        /// <summary>O carregador velho já saiu da tela.</summary>
        public float removed;
        /// <summary>O carregador novo começa a subir.</summary>
        public float bringNew;
        /// <summary>O carregador novo encaixa (com um tranco na arma).</summary>
        public float seated;
        /// <summary>A mão chega à alavanca. Só vale com a arma vazia.</summary>
        public float rackGrab;
        /// <summary>Alavanca toda puxada.</summary>
        public float rackBack;
        /// <summary>Alavanca / ferrolho solta e volta para frente.</summary>
        public float rackRelease;
        /// <summary>A arma começa a voltar para a posição normal (termina em 1).</summary>
        public float settle;
    }

    /// <summary>
    /// Ficha de ANIMAÇÃO de uma arma: coice, peças que se mexem no tiro, bomba/ferrolho e recarga.
    /// Só muda o visual e os sons mecânicos. Dano, cadência e tempo de recarga ficam no <see cref="WeaponProfile"/>,
    /// e as animações se ajustam sozinhas a esses tempos.
    ///
    /// Unidades: distâncias em METROS, ângulos em GRAUS, tempos em SEGUNDOS (ou FRAÇÃO, quando indicado).
    /// Eixos do modelo: X = direita, Y = cima, Z = frente (cano).
    /// </summary>
    public class WeaponAnimProfile
    {
        // ------------------------------------------------------------------ coice (primeira pessoa)
        /// <summary>Quanto a arma recua em direção ao ombro a cada tiro (m).</summary>
        public float recoilBack = 0.02f;
        /// <summary>Quanto o cano sobe a cada tiro (graus). É só visual: o recuo real da mira fica no WeaponProfile. Mirando (ADS) não é usado.</summary>
        public float recoilUp = 1.6f;
        /// <summary>Giro lateral aleatório a cada tiro (graus), para cada lado.</summary>
        public float recoilRoll = 1f;
        /// <summary>Rapidez da mola que traz a arma de volta. Maior = mais seco; menor = mais pesado.</summary>
        public float recoilSpeed = 24f;
        /// <summary>Amortecimento da mola: 1 = volta sem balançar; 0,6 = balança um pouco antes de parar.</summary>
        public float recoilDamping = 0.75f;

        // ------------------------------------------------------------------ peças no tiro
        /// <summary>Tempo do vaivém do ferrolho em cada tiro (s). Nunca passa de 90% do intervalo entre tiros.</summary>
        public float cycleTime = 0.08f;
        /// <summary>Quanto o ferrolho recua (m).</summary>
        public float cycleTravel = 0.03f;
        /// <summary>O ferrolho fica aberto quando a última bala é disparada.</summary>
        public bool locksOpen;
        /// <summary>Quanto o gatilho gira ao atirar (graus).</summary>
        public float triggerAngle = 18f;
        /// <summary>Quanto o cão gira (graus). Negativo = para trás.</summary>
        public float hammerAngle;
        /// <summary>Quanto o tambor gira por tiro (graus). 60 = seis câmaras. 0 = não tem tambor.</summary>
        public float cylinderStep;
        /// <summary>Cápsula ejetada. Com bomba ou ferrolho, ela sai quando a peça chega atrás, e não no tiro.</summary>
        public CasingKind casing;

        // ------------------------------------------------------------------ bomba / ferrolho manual
        /// <summary>Auto, Pump (bomba) ou Bolt (ferrolho manual).</summary>
        public ActionStyle action;
        /// <summary>Momentos da bomba/ferrolho, em fração do intervalo entre tiros.</summary>
        public ManualTiming manual;
        /// <summary>Curso da bomba/ferrolho para trás (m).</summary>
        public float manualTravel;
        /// <summary>Quanto a alavanca do ferrolho levanta antes de puxar (graus).</summary>
        public float boltLift;
        /// <summary>Deslocamento da arma enquanto a bomba/ferrolho trabalha (m).</summary>
        public Vector3 manualPos;
        /// <summary>Inclinação da arma enquanto a bomba/ferrolho trabalha (graus). X negativo = cano para cima; Z positivo = tomba para a esquerda.</summary>
        public Vector3 manualRot;

        // ------------------------------------------------------------------ recarga
        /// <summary>Carregador, cartucho por cartucho, tambor ou nenhuma.</summary>
        public ReloadStyle reload;
        /// <summary>Para onde a arma vai durante a recarga (m, a partir da posição normal).</summary>
        public Vector3 reloadPos = new Vector3(-0.03f, 0.02f, -0.02f);
        /// <summary>Como a arma inclina para mostrar o carregador (graus). X negativo = cano para cima; Z negativo = tomba para a direita.</summary>
        public Vector3 reloadRot = new Vector3(-14f, -8f, -24f);
        /// <summary>Para onde a arma vai enquanto a mão puxa a alavanca, no fim da recarga com a arma vazia (m).</summary>
        public Vector3 rackPos;
        /// <summary>Como a arma inclina enquanto a mão puxa a alavanca (graus). Use Z positivo se a alavanca fica do lado direito.</summary>
        public Vector3 rackRot;
        /// <summary>Direção em que o carregador sai (no espaço do modelo).</summary>
        public Vector3 magOutDir = Vector3.down;
        /// <summary>Distância em que o carregador sai reto antes de ir embora (m).</summary>
        public float magClear = 0.09f;
        /// <summary>Giro do carregador ao soltar (graus). Negativo = a base vai para frente, como num AK.</summary>
        public float magRock;
        /// <summary>O que acontece no fim da recarga com a arma vazia.</summary>
        public RackStyle rack;
        /// <summary>Curso da alavanca na recarga (m).</summary>
        public float chargeTravel = 0.05f;
        /// <summary>Momentos da recarga com bala ainda na câmara (sem puxar a alavanca).</summary>
        public ReloadTiming tactical = DefaultTactical;
        /// <summary>Momentos da recarga com a arma vazia (inclui alavanca ou ferrolho).</summary>
        public ReloadTiming empty = DefaultEmpty;

        public static readonly ReloadTiming DefaultTactical = new ReloadTiming
        {
            grab = 0.14f, removed = 0.36f, bringNew = 0.5f, seated = 0.76f, rackGrab = 2f, rackBack = 2f, rackRelease = 2f, settle = 0.82f
        };

        public static readonly ReloadTiming DefaultEmpty = new ReloadTiming
        {
            grab = 0.1f, removed = 0.27f, bringNew = 0.36f, seated = 0.56f, rackGrab = 0.68f, rackBack = 0.76f, rackRelease = 0.82f, settle = 0.88f
        };

        // ================================================================== fichas

        static readonly WeaponAnimProfile None = new WeaponAnimProfile { recoilBack = 0f, recoilUp = 0f, recoilRoll = 0f };

        static readonly WeaponAnimProfile P9 = new WeaponAnimProfile
        {
            recoilBack = 0.022f, recoilUp = 5f, recoilRoll = 1.2f, recoilSpeed = 28f, recoilDamping = 0.7f,
            cycleTime = 0.09f, cycleTravel = 0.036f, locksOpen = true, hammerAngle = -35f, casing = CasingKind.Pistol,
            reload = ReloadStyle.Magazine, rack = RackStyle.SlideRelease,
            reloadPos = new Vector3(-0.1f, 0.15f, 0.12f), reloadRot = new Vector3(-28f, -38f, -38f),
            magOutDir = new Vector3(0f, -0.968f, -0.249f), magClear = 0.11f,
            tactical = new ReloadTiming { grab = 0.12f, removed = 0.32f, bringNew = 0.48f, seated = 0.74f, rackGrab = 2f, rackBack = 2f, rackRelease = 2f, settle = 0.82f },
            empty = new ReloadTiming { grab = 0.1f, removed = 0.28f, bringNew = 0.4f, seated = 0.64f, rackGrab = 2f, rackBack = 2f, rackRelease = 0.78f, settle = 0.86f },
        };

        static readonly WeaponAnimProfile Magnum = new WeaponAnimProfile
        {
            recoilBack = 0.045f, recoilUp = 13f, recoilRoll = 2f, recoilSpeed = 17f, recoilDamping = 0.7f,
            cycleTime = 0.18f, hammerAngle = 28f, cylinderStep = 60f,
            reload = ReloadStyle.Revolver,
            reloadPos = new Vector3(-0.1f, 0.1f, 0.08f), reloadRot = new Vector3(-15f, -40f, -10f),
        };

        static readonly WeaponAnimProfile AR7 = new WeaponAnimProfile
        {
            recoilBack = 0.024f, recoilUp = 1.9f, recoilRoll = 1.3f, recoilSpeed = 26f,
            cycleTime = 0.075f, cycleTravel = 0.07f, casing = CasingKind.Rifle,
            reload = ReloadStyle.Magazine, rack = RackStyle.Charge, chargeTravel = 0.07f,
            reloadPos = new Vector3(-0.06f, 0.08f, 0f), reloadRot = new Vector3(-18f, -22f, -30f),
            rackPos = new Vector3(-0.05f, 0.04f, 0f), rackRot = new Vector3(-8f, -8f, 30f),
            magOutDir = new Vector3(0f, -0.94f, 0.34f), magClear = 0.08f, magRock = -28f,
        };

        static readonly WeaponAnimProfile R4 = new WeaponAnimProfile
        {
            recoilBack = 0.018f, recoilUp = 1.4f, recoilRoll = 0.9f, recoilSpeed = 28f,
            cycleTime = 0.065f, locksOpen = true, casing = CasingKind.Rifle,
            reload = ReloadStyle.Magazine, rack = RackStyle.Charge, chargeTravel = 0.055f,
            reloadPos = new Vector3(-0.1f, 0.13f, 0.12f), reloadRot = new Vector3(-18f, -26f, -28f),
            rackPos = new Vector3(-0.04f, 0.04f, 0.04f), rackRot = new Vector3(-10f, -20f, -10f),
            magOutDir = new Vector3(0f, -0.99f, 0.1f), magClear = 0.12f,
        };

        static readonly WeaponAnimProfile M60 = new WeaponAnimProfile
        {
            recoilBack = 0.026f, recoilUp = 1.2f, recoilRoll = 1.6f, recoilSpeed = 22f, recoilDamping = 0.65f,
            cycleTime = 0.06f, casing = CasingKind.Rifle,
            reload = ReloadStyle.Magazine, rack = RackStyle.Charge, chargeTravel = 0.1f,
            reloadPos = new Vector3(-0.16f, 0.11f, 0.12f), reloadRot = new Vector3(-14f, -24f, -22f),
            rackPos = new Vector3(-0.06f, 0.02f, 0.04f), rackRot = new Vector3(-8f, -14f, 20f),
            magClear = 0.13f,
        };

        static readonly WeaponAnimProfile Shotgun = new WeaponAnimProfile
        {
            recoilBack = 0.07f, recoilUp = 9f, recoilRoll = 1.5f, recoilSpeed = 15f, recoilDamping = 0.72f,
            hammerAngle = 25f, casing = CasingKind.Shell,
            action = ActionStyle.Pump, manualTravel = 0.072f,
            manual = new ManualTiming { start = 0.24f, unlocked = 0.24f, back = 0.46f, forward = 0.54f, closed = 0.8f, locked = 0.8f },
            manualPos = new Vector3(-0.08f, 0.06f, 0.02f), manualRot = new Vector3(-5f, -26f, -26f),
            reload = ReloadStyle.Shells,
            reloadPos = new Vector3(-0.08f, 0.1f, 0.04f), reloadRot = new Vector3(-16f, -28f, -60f),
        };

        static readonly WeaponAnimProfile Sniper = new WeaponAnimProfile
        {
            recoilBack = 0.085f, recoilUp = 8f, recoilRoll = 1.2f, recoilSpeed = 13f, recoilDamping = 0.8f,
            casing = CasingKind.Rifle,
            action = ActionStyle.Bolt, manualTravel = 0.075f, boltLift = 62f,
            manual = new ManualTiming { start = 0.28f, unlocked = 0.36f, back = 0.52f, forward = 0.58f, closed = 0.74f, locked = 0.84f },
            manualPos = new Vector3(-0.03f, -0.01f, -0.01f), manualRot = new Vector3(-3f, -4f, 14f),
            reload = ReloadStyle.Magazine, rack = RackStyle.BoltCycle,
            reloadPos = new Vector3(-0.06f, 0.07f, 0.02f), reloadRot = new Vector3(-14f, -22f, -28f),
            magClear = 0.08f,
        };

        static readonly WeaponAnimProfile P67 = new WeaponAnimProfile
        {
            recoilBack = 0.012f, recoilUp = 0.9f, recoilRoll = 0.7f, recoilSpeed = 32f,
            cycleTime = 0.05f, casing = CasingKind.Pistol,
            reload = ReloadStyle.Magazine, rack = RackStyle.Charge, chargeTravel = 0.05f,
            reloadPos = new Vector3(-0.05f, 0.03f, 0.02f), reloadRot = new Vector3(14f, -18f, 26f),
            rackPos = new Vector3(-0.04f, 0.03f, 0.02f), rackRot = new Vector3(-6f, -10f, 18f),
            magOutDir = new Vector3(0f, 0.55f, -0.83f), magClear = 0.1f, // o carregador fica deitado em cima e sai para trás
        };

        /// <summary>Ficha de animação da arma (facas usam os golpes do Viewmodel e recebem uma ficha vazia).</summary>
        public static WeaponAnimProfile Get(int weaponId)
        {
            switch (weaponId)
            {
                case WeaponDB.P9: return P9;
                case WeaponDB.Magnum: return Magnum;
                case WeaponDB.AR7: return AR7;
                case WeaponDB.R4: return R4;
                case WeaponDB.P67: return P67;
                case WeaponDB.M60: return M60;
                case WeaponDB.Shotgun: return Shotgun;
                case WeaponDB.Sniper: return Sniper;
                default: return None;
            }
        }
    }
}
