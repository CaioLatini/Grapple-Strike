using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    public static class Effects
    {
        static ParticleSystem sparks, blood, dust;
        static readonly GameObject[] decals = new GameObject[160];
        static int decalIdx;
        static Transform decalRoot;
        static readonly Casing[] casings = new Casing[48];
        static int casingIdx;
        static Transform casingRoot;
        static readonly List<GameObject> corpses = new List<GameObject>();
        // Tracers and muzzle flashes are pooled: a firefight would otherwise create and destroy objects every shot.
        static readonly LineRenderer[] tracers = new LineRenderer[64];
        static readonly FxLifetime[] tracerFx = new FxLifetime[64];
        static int tracerIdx;
        static readonly FxLifetime[] flashes = new FxLifetime[16], flashLights = new FxLifetime[16];
        static readonly Transform[] flashRoll = new Transform[16];
        static int flashIdx;
        static Transform fxRoot;
        static Transform FxRoot => fxRoot != null ? fxRoot : (fxRoot = new GameObject("FX").transform);
        public static IReadOnlyList<GameObject> Corpses => corpses;

        static ParticleSystem MakePS(string name, Material mat, float gravity)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 3000;
            main.startLifetime = 0.5f;
            main.startSpeed = 0f;
            main.startSize = 0.05f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static ParticleSystem Sparks => sparks != null ? sparks : (sparks = MakePS("FX_Sparks", MatCache.Additive(new Color(1f, 0.75f, 0.4f, 1f)), 1.2f));
        static ParticleSystem Blood => blood != null ? blood : (blood = MakePS("FX_Blood", MatCache.ParticleAlpha(), 1.5f));
        static ParticleSystem Dust => dust != null ? dust : (dust = MakePS("FX_Dust", MatCache.ParticleAlpha(), 0.2f));

        static void Burst(ParticleSystem ps, Vector3 p, Vector3 n, int count, float speed, float spread, Color c, float size, float life)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p;
                ep.velocity = (n + Random.insideUnitSphere * spread).normalized * speed * Random.Range(0.4f, 1f);
                ep.startColor = c;
                ep.startSize = size * Random.Range(0.6f, 1.3f);
                ep.startLifetime = life * Random.Range(0.6f, 1.1f);
                ps.Emit(ep, 1);
            }
        }

        public static void Tracer(Vector3 a, Vector3 b)
        {
            if ((b - a).sqrMagnitude < 1f) return;
            var lr = tracers[tracerIdx];
            if (lr == null)
            {
                var go = new GameObject("tracer");
                go.transform.SetParent(FxRoot, false);
                lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = MatCache.Additive(new Color(1f, 0.8f, 0.45f, 0.8f));
                lr.positionCount = 2;
                lr.startWidth = 0.025f;
                lr.endWidth = 0.012f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                tracers[tracerIdx] = lr;
                tracerFx[tracerIdx] = go.AddComponent<FxLifetime>();
            }
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            tracerFx[tracerIdx].Play(0.07f);
            tracerIdx = (tracerIdx + 1) % tracers.Length;
        }

        /// <summary>kind: 1 = world, 2 = flesh</summary>
        public static void Impact(Vector3 p, Vector3 n, byte kind, bool sound = true)
        {
            if (kind == 2)
            {
                Burst(Blood, p, n, 10, 2.5f, 0.8f, new Color(0.55f, 0.02f, 0.02f, 0.9f), 0.09f, 0.45f);
                if (sound) AudioPool.Play3D("flesh", p, 0.6f, 0.1f, SoundRange.Impact);
                return;
            }
            Burst(Sparks, p, n, 6, 5f, 0.6f, Color.white, 0.04f, 0.25f);
            Burst(Dust, p, n, 4, 1.2f, 0.5f, new Color(0.6f, 0.55f, 0.5f, 0.45f), 0.25f, 0.7f);
            PlaceDecal(p, n);
            if (sound) AudioPool.Play3D("impact", p, 0.45f, 0.2f, SoundRange.Impact);
        }

        static void PlaceDecal(Vector3 p, Vector3 n)
        {
            if (decalRoot == null) decalRoot = new GameObject("Decals").transform;
            var go = decals[decalIdx];
            if (go == null)
            {
                go = Prim.Part(decalRoot, PrimitiveType.Quad, Vector3.zero, Vector3.one * 0.09f, MatCache.Unlit(new Color(0.06f, 0.06f, 0.06f)));
                var mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                decals[decalIdx] = go;
            }
            go.transform.SetPositionAndRotation(p + n * 0.006f, Quaternion.LookRotation(-n) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            decalIdx = (decalIdx + 1) % decals.Length;
        }

        /// <summary>Ejects a cartridge case (pooled).</summary>
        public static void Casing(CasingKind kind, Vector3 pos, Quaternion rot, Vector3 velocity)
        {
            if (kind == CasingKind.None) return;
            if (casingRoot == null) casingRoot = new GameObject("Casings").transform;
            var c = casings[casingIdx];
            if (c == null) c = casings[casingIdx] = GrappleStrike.Casing.Create(casingRoot);
            c.Launch(kind, pos, rot, velocity);
            casingIdx = (casingIdx + 1) % casings.Length;
        }

        public static void MuzzleFlash(Transform muzzle, int layer, float scale, bool light = true)
        {
            if (muzzle == null) return;
            int k = flashIdx;
            flashIdx = (flashIdx + 1) % flashes.Length;

            // the flash rides on the muzzle; it is rebuilt if the weapon it was parented to got destroyed
            if (flashes[k] == null)
            {
                var go = new GameObject("flash");
                var m = MatCache.Additive(new Color(1f, 0.65f, 0.25f, 1f));
                flashRoll[k] = Prim.Part(go.transform, PrimitiveType.Quad, new Vector3(0, 0, 0.02f), Vector3.one * 0.13f, m).transform;
                Prim.Part(go.transform, PrimitiveType.Quad, new Vector3(0, 0, 0.07f), new Vector3(0.16f, 0.07f, 1f), m, new Vector3(0f, 90f, 0f));
                Prim.Part(go.transform, PrimitiveType.Quad, new Vector3(0, 0, 0.07f), new Vector3(0.16f, 0.07f, 1f), m, new Vector3(90f, 90f, 0f));
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
                flashes[k] = go.AddComponent<FxLifetime>();
            }
            var t = flashes[k].transform;
            t.SetParent(muzzle, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * scale;
            flashRoll[k].localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            if (t.gameObject.layer != layer) Layers.SetRecursive(t.gameObject, layer);
            flashes[k].Play(0.045f);
            if (!light) return; // silenced: no light thrown around

            if (flashLights[k] == null)
            {
                var lgo = new GameObject("flashlight");
                lgo.transform.SetParent(FxRoot, false);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 6f;
                l.intensity = 2.2f;
                l.color = new Color(1f, 0.75f, 0.4f);
                l.shadows = LightShadows.None;
                flashLights[k] = lgo.AddComponent<FxLifetime>();
            }
            flashLights[k].transform.position = muzzle.position;
            flashLights[k].Play(0.06f);
        }

        /// <summary>Bodies kept at once (the oldest goes first) and, in the modes without rounds, seconds each one stays.</summary>
        public const int MaxCorpses = 12;
        public const float CorpseSeconds = 12f;

        static float CorpseLifeNow()
        {
            var gs = GameState.Instance;
            return gs != null && gs.Mode != GameMode.Eliminacao ? CorpseSeconds : -1f;
        }

        public static void SpawnCorpse(AvatarVisuals v, Vector3 impulse)
        {
            if (v == null) return;
            if (v.HasCharacter)
            {
                corpses.RemoveAll(x => x == null);
                while (corpses.Count >= MaxCorpses)
                {
                    if (corpses[0] != null) Object.Destroy(corpses[0]);
                    corpses.RemoveAt(0);
                }
                var c = v.CreateCorpse(impulse);
                if (c != null)
                {
                    c.AddComponent<CorpseLife>().life = CorpseLifeNow();
                    corpses.Add(c);
                }
                return;
            }
            foreach (var r in v.BodyRenderers)
            {
                if (r == null) continue;
                var t = r.transform;
                var go = new GameObject("gib");
                go.layer = Layers.Corpse;
                go.transform.SetPositionAndRotation(t.position, t.rotation);
                go.transform.localScale = t.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial;
                go.AddComponent<BoxCollider>();
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 3f;
                rb.linearVelocity = Vector3.ClampMagnitude(v.Velocity, 30f) + impulse * Random.Range(0.6f, 1.2f) + Random.insideUnitSphere * 1.5f + Vector3.up * 1.5f;
                rb.angularVelocity = Random.insideUnitSphere * 6f;
                go.AddComponent<GravityBody>();
                go.AddComponent<CorpseLife>().life = CorpseLifeNow();
                corpses.Add(go);
            }
        }

        public static void ClearCorpses()
        {
            foreach (var c in corpses) if (c != null) Object.Destroy(c);
            corpses.Clear();
        }
    }
}
