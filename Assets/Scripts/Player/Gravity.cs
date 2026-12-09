using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Gravity at a point. Normal maps: straight down (800 u/s², like CS). Lapso Temporal: pulled toward the nearest
    /// island surface, or none at all in open space.
    /// </summary>
    public static class Gravity
    {
        public static Vector3 At(Vector3 p)
        {
            var map = LapsoTemporalMap.Instance;
            if (map != null && Application.isPlaying) return map.GravityAt(p);
            return Vector3.down * PhysicsRules.NormalGravity;
        }
    }
}
