using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Fades line width / light intensity over <see cref="life"/> seconds, then switches the object off so the pool in
    /// <see cref="Effects"/> can reuse it (tracers, muzzle flashes and their lights).
    /// </summary>
    public class FxLifetime : MonoBehaviour
    {
        float life = 0.1f, t0, w0, i0;
        LineRenderer lr;
        Light lt;
        bool ready;

        void Init()
        {
            if (ready) return;
            ready = true;
            lr = GetComponent<LineRenderer>();
            if (lr) w0 = lr.widthMultiplier;
            lt = GetComponent<Light>();
            if (lt) i0 = lt.intensity;
        }

        /// <summary>Shows the effect again from full strength for <paramref name="seconds"/>.</summary>
        public void Play(float seconds)
        {
            Init();
            life = Mathf.Max(0.001f, seconds);
            t0 = Time.time;
            if (lr) lr.widthMultiplier = w0;
            if (lt) lt.intensity = i0;
            gameObject.SetActive(true);
        }

        void Update()
        {
            float u = (Time.time - t0) / life;
            if (u >= 1f) { gameObject.SetActive(false); return; }
            if (lr) lr.widthMultiplier = w0 * (1f - u);
            if (lt) lt.intensity = i0 * (1f - u);
        }
    }
}
