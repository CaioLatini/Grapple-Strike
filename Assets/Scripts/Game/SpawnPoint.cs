using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    public class SpawnPoint : MonoBehaviour
    {
        public int side;
        public static readonly List<SpawnPoint> AllPoints = new List<SpawnPoint>();

        void OnEnable() => AllPoints.Add(this);
        void OnDisable() => AllPoints.Remove(this);

        public static List<SpawnPoint> ForSide(int side)
        {
            var list = new List<SpawnPoint>();
            foreach (var s in AllPoints) if (s.side == side) list.Add(s);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = side == 0 ? new Color(0.3f, 0.6f, 1f) : new Color(1f, 0.5f, 0.2f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.9f, new Vector3(0.8f, 1.8f, 0.8f));
            Gizmos.DrawRay(transform.position + Vector3.up * 1.6f, transform.forward);
        }
    }
}
