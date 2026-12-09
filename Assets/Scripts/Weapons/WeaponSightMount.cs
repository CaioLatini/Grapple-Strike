using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Where the sights sit on a weapon model (local space, barrel along +Z). The physical sight is built at runtime
    /// by <see cref="SightBuilder"/> according to the weapon's <see cref="SightType"/>.
    /// </summary>
    public class WeaponSightMount : MonoBehaviour
    {
        [Tooltip("Altura do eixo da mira (m).")] public float y = 0.08f;
        [Tooltip("Profundidade da alça / red dot (m).")] public float zRear = 0.1f;
        [Tooltip("Profundidade da massa (mira aberta) (m).")] public float zFront = 0.5f;
        [Tooltip("Escala das peças da mira.")] public float scale = 1f;
        [Tooltip("Altura do suporte sob a alça / red dot (m).")] public float riserRear;
        [Tooltip("Altura do suporte sob a massa (m).")] public float riserFront;

        [Tooltip("Peça em que a mira fica presa (ex.: o ferrolho da pistola). Vazio = corpo da arma.")] public Transform anchor;

        public void Apply(SightType type)
        {
            var t = anchor != null ? anchor : transform;
            switch (type)
            {
                case SightType.Iron: SightBuilder.AddIron(t, y, zRear, zFront, scale, riserRear, riserFront); break;
                case SightType.RedDot: SightBuilder.AddRedDot(t, y, zRear, scale, riserRear); break;
            }
        }
    }
}
