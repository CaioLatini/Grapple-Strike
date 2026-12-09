using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// A body left behind on death. Its Animator stops once the limp pose is reached (nothing left to animate), and in
    /// the modes without rounds it sinks into the ground and goes away after <see cref="life"/> seconds: a long
    /// deathmatch would otherwise pile up hundreds of ragdolls (physics, skinning and shadows every frame).
    /// </summary>
    public class CorpseLife : MonoBehaviour
    {
        /// <summary>Seconds before sinking; 0 or less = stays until the next round clears it.</summary>
        public float life = -1f;
        const float PoseTime = 2.5f, SinkTime = 1.5f, SinkDepth = 1.4f;

        float born;
        Animator an;
        Rigidbody rb;
        bool sinking;
        Vector3 sinkDir;

        void Start()
        {
            born = Time.time;
            an = GetComponentInChildren<Animator>();
            if (an != null) an.cullingMode = AnimatorCullingMode.CullCompletely;
            rb = GetComponent<Rigidbody>();
        }

        void Update()
        {
            float age = Time.time - born;
            if (an != null && an.enabled && age > PoseTime) an.enabled = false;
            if (life <= 0f || age < life) return;
            if (!sinking)
            {
                sinking = true;
                if (rb != null) { rb.interpolation = RigidbodyInterpolation.None; rb.isKinematic = true; }
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                Vector3 g = Gravity.At(transform.position);
                sinkDir = g.sqrMagnitude > 1e-4f ? g.normalized : -transform.up;
            }
            transform.position += sinkDir * (SinkDepth / SinkTime * Time.deltaTime);
            if (age > life + SinkTime) Destroy(gameObject);
        }
    }
}
