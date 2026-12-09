using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Friction of a surface for the player's movement (1 = normal). Surfaces without it are normal.</summary>
    public class SurfaceFriction : MonoBehaviour
    {
        public float friction = 1f;

        static readonly Dictionary<Collider, float> cache = new Dictionary<Collider, float>();

        public static float Of(Collider c)
        {
            if (c == null) return 1f;
            if (cache.TryGetValue(c, out var f)) return f;
            var s = c.GetComponent<SurfaceFriction>();
            f = s != null ? s.friction : 1f;
            if (cache.Count > 4096) cache.Clear();
            cache[c] = f;
            return f;
        }
    }
}
