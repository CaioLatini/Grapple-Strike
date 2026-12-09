using UnityEngine;

namespace GrappleStrike
{
    public class AudioPool : MonoBehaviour
    {
        static AudioPool inst;
        AudioSource[] srcs;
        int next;

        static AudioPool I
        {
            get
            {
                if (inst == null)
                {
                    var go = new GameObject("[AudioPool]");
                    DontDestroyOnLoad(go);
                    inst = go.AddComponent<AudioPool>();
                    inst.Init();
                }
                return inst;
            }
        }

        void Init()
        {
            srcs = new AudioSource[40];
            for (int i = 0; i < srcs.Length; i++)
            {
                var c = new GameObject("src" + i);
                c.transform.SetParent(transform);
                var s = c.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;
                srcs[i] = s;
            }
        }

        AudioSource NextSrc()
        {
            for (int k = 0; k < srcs.Length; k++)
            {
                int idx = (next + k) % srcs.Length;
                if (!srcs[idx].isPlaying)
                {
                    next = (idx + 1) % srcs.Length;
                    return srcs[idx];
                }
            }
            var s = srcs[next];
            next = (next + 1) % srcs.Length;
            return s;
        }

        /// <summary>A sound in the world: heard only within its range (see SoundRange).</summary>
        public static void Play3D(string id, Vector3 pos, float vol, float pitchVar, SoundRange.Range range)
        {
            var clip = Sfx.Get(id);
            if (clip == null) return;
            var s = I.NextSrc();
            s.transform.position = pos;
            SoundRange.Apply(s, range);
            s.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            s.volume = vol;
            s.clip = clip;
            s.Play();
        }

        public static void Play2D(string id, float vol = 1f, float pitchVar = 0.03f)
        {
            var clip = Sfx.Get(id);
            if (clip == null) return;
            var s = I.NextSrc();
            s.spatialBlend = 0f;
            s.pitch = 1f + Random.Range(-pitchVar, pitchVar);
            s.volume = vol;
            s.clip = clip;
            s.Play();
        }
    }
}
