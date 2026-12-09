using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// An ejected cartridge case. Purely visual and local: simple ballistics with raycast bounces (no Rigidbody),
    /// recycled by the pool in <see cref="Effects.Casing"/>.
    /// </summary>
    public class Casing : MonoBehaviour
    {
        const float Life = 1.6f, Shrink = 0.25f, Bounce = 0.38f;
        static float lastSound = -10f;

        Transform body, rim;
        MeshRenderer bodyR;
        Vector3 vel, spinAxis;
        float spin, born, radius;
        bool bounced, resting;

        public static Casing Create(Transform parent)
        {
            var go = new GameObject("casing");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Casing>();
            var brass = MatCache.Flat(new Color(0.86f, 0.64f, 0.24f), 0.65f, 0.6f);
            c.body = Prim.Part(go.transform, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, brass, new Vector3(90f, 0f, 0f)).transform;
            c.rim = Prim.Part(go.transform, PrimitiveType.Cylinder, Vector3.zero, Vector3.one, brass, new Vector3(90f, 0f, 0f)).transform;
            c.bodyR = c.body.GetComponent<MeshRenderer>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return c;
        }

        public void Launch(CasingKind kind, Vector3 pos, Quaternion rot, Vector3 velocity)
        {
            float len = kind == CasingKind.Shell ? 0.062f : kind == CasingKind.Rifle ? 0.046f : 0.024f;
            float dia = kind == CasingKind.Shell ? 0.021f : kind == CasingKind.Rifle ? 0.012f : 0.011f;
            float rimLen = kind == CasingKind.Shell ? 0.016f : 0.003f;
            bodyR.sharedMaterial = kind == CasingKind.Shell
                ? MatCache.Flat(new Color(0.75f, 0.1f, 0.08f), 0.35f)
                : MatCache.Flat(new Color(0.86f, 0.64f, 0.24f), 0.65f, 0.6f);
            body.localScale = new Vector3(dia, len * 0.5f, dia); // Unity's cylinder is 2 units tall
            rim.localScale = new Vector3(dia * 1.12f, rimLen * 0.5f, dia * 1.12f);
            rim.localPosition = new Vector3(0f, 0f, -len * 0.5f + rimLen * 0.5f);

            radius = dia * 0.5f;
            transform.SetPositionAndRotation(pos, rot);
            transform.localScale = Vector3.one;
            vel = velocity;
            spinAxis = (rot * Vector3.up + Random.insideUnitSphere * 0.5f).normalized;
            spin = Random.Range(700f, 1400f);
            born = Time.time;
            bounced = resting = false;
            gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime, age = Time.time - born;
            if (age >= Life) { gameObject.SetActive(false); return; }
            if (age > Life - Shrink) transform.localScale = Vector3.one * Mathf.Clamp01((Life - age) / Shrink);
            if (resting || dt <= 0f) return;

            vel += Physics.gravity * dt;
            Vector3 step = vel * dt;
            float dist = step.magnitude;
            if (dist > 1e-5f && Physics.Raycast(transform.position, step / dist, out var hit, dist + radius, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + hit.normal * (radius * 1.1f);
                Vector3 n = Vector3.Project(vel, hit.normal);
                vel = (vel - n) * 0.55f - n * Bounce;
                spin *= 0.5f;
                if (!bounced)
                {
                    bounced = true;
                    if (Time.time - lastSound > 0.06f)
                    {
                        lastSound = Time.time;
                        AudioPool.Play3D("casing", hit.point, 0.22f, 0.18f, SoundRange.Casing);
                    }
                }
                if (hit.normal.y > 0.6f && vel.sqrMagnitude < 0.35f)
                {
                    resting = true; // lies flat on its side
                    Vector3 f = Vector3.ProjectOnPlane(transform.forward, hit.normal);
                    if (f.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(f, hit.normal);
                }
            }
            else transform.position += step;
            if (!resting) transform.Rotate(spinAxis, spin * dt, Space.World);
        }
    }
}
