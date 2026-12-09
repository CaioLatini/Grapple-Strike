using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Balanceamento do arpão. Asset em Assets/Resources/GrappleTuning.asset (menu GrappleStrike > Grapple Tuning).
    /// Os valores são lidos a cada frame: dá para ajustar com o jogo rodando no editor.
    /// Velocidades com sufixo "U" estão em unidades do CS (u/s); 1 u = 2,54 cm.
    /// </summary>
    [CreateAssetMenu(menuName = "GrappleStrike/Grapple Tuning", fileName = "GrappleTuning")]
    public class GrappleTuning : ScriptableObject
    {
        [Header("Disparo (tecla X, segure para ficar preso)")]
        [Tooltip("Alcance máximo do gancho (m).")]
        public float range = 80f;
        [Tooltip("Velocidade de voo do gancho até prender (m/s).")]
        public float hookSpeed = 190f;
        [Tooltip("Raio da assistência quando o raio exato no centro da mira erra (m). 0 = desliga.")]
        public float aimAssistRadius = 0.6f;
        [Tooltip("Quanto abaixo da câmera a corda sai, só visual (m).")]
        public float ropeOriginDrop = 0.38f;

        [Header("Cargas")]
        [Tooltip("Número de cargas do arpão.")]
        [Min(1)] public int charges = 3;
        [Tooltip("Tempo de recarga de cada carga (s).")]
        public float rechargeTime = 6f;
        [Tooltip("Ligado: cada carga gasta recarrega em paralelo, com seu próprio cronômetro. Desligado: uma de cada vez.")]
        public bool parallelRecharge = true;
        [Tooltip("Devolve a carga quando o gancho não acerta nada.")]
        public bool refundOnMiss = true;

        [Header("Puxão automático (ao prender)")]
        [Tooltip("Se ligado, o gancho puxa você em direção ao ponto preso.")]
        public bool autoPull = true;
        [Tooltip("Velocidade extra somada à velocidade que você tinha no momento em que prendeu (u/s).")]
        public float pullBonusSpeedU = 250f;
        [Tooltip("Velocidade mínima de puxão, mesmo saindo parado (u/s).")]
        public float minPullSpeedU = 450f;
        [Tooltip("Teto da velocidade de puxão (u/s).")]
        public float maxPullSpeedU = 1800f;
        [Tooltip("Aceleração do puxão até atingir a velocidade alvo (m/s²).")]
        public float pullAcceleration = 45f;
        [Tooltip("Impulso instantâneo na direção do ponto ao prender (u/s).")]
        public float attachImpulseU = 120f;
        [Tooltip("Para de puxar quando estiver mais perto que isto do ponto (m).")]
        public float arriveDistance = 2.5f;
        [Tooltip("Gravidade enquanto preso (1 = normal).")]
        [Range(0f, 1f)] public float gravityScaleWhileHooked = 0.6f;

        [Header("Corda")]
        [Tooltip("Comprimento mínimo da corda (m).")]
        public float minRope = 1.5f;
        [Tooltip("Folga máxima antes da corda esticar (m).")]
        public float slack = 0.75f;
        [Tooltip("Quanto da velocidade é preservada quando a corda estica (1 = toda, redirecionada na tangente).")]
        [Range(0f, 1f)] public float speedPreservation = 1f;

        static GrappleTuning instance;

        public static GrappleTuning I
        {
            get
            {
                if (instance == null)
                {
                    instance = Resources.Load<GrappleTuning>("GrappleTuning");
                    if (instance == null) instance = CreateInstance<GrappleTuning>();
                }
                return instance;
            }
        }
    }
}
