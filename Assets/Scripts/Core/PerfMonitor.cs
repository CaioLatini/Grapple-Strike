using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrappleStrike
{
    /// <summary>
    /// Lightweight frame-time log written to Player.log (%USERPROFILE%\AppData\LocalLow\GrappleStrike\Grapple Strike\Player.log).
    /// Every 5 s in a map: fps, frame time percentiles, CPU main thread, GPU, garbage per frame, draw counts.
    /// Every frame slower than 50 ms: a HITCH line saying what that frame did (GC, CPU, GPU).
    /// </summary>
    public class PerfMonitor : MonoBehaviour
    {
        const float Window = 5f;
        static readonly float HitchMs = ArgF("-gs-hitch", 50f);
        static readonly bool NoGui = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gs-nogui") >= 0;
        static readonly bool ForceGc = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gs-perfgc") >= 0;

        static float ArgF(string name, float def)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == name && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v)) return v;
            return def;
        }

        ProfilerRecorder mainThread, gcAlloc, batches, setPass, tris, casters, gcUsed;
        readonly float[] frames = new float[4096];
        int n, hitches, gcRuns;
        float windowStart, cpuSum, cpuMax, gpuSum, allocSum, allocMax;
        int gpuN;
        long lastHeap;
        int lastGcCount;
        readonly FrameTiming[] ft = new FrameTiming[1];
        readonly StringBuilder sb = new StringBuilder(256);

        public static void Attach(GameObject host) => host.AddComponent<PerfMonitor>();

        // deep mode (development build + -gs-perfdeep): every timed profiler marker, to name what slow frames spend their time on
        static readonly bool DeepWanted = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gs-perfdeep") >= 0;
        readonly List<ProfilerRecorder> deep = new List<ProfilerRecorder>();
        readonly List<string> deepNames = new List<string>();
        double[] deepSum;
        string deepScene;

        void StartDeep()
        {
            StopDeep();
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if (d.Name == "PlayerLoop" || d.Name == "Main Thread" || d.Name.StartsWith("Profiler.")) continue;
                deep.Add(ProfilerRecorder.StartNew(d.Category, d.Name, 1, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.WrapAroundWhenCapacityReached));
                deepNames.Add(d.Name);
            }
            deepSum = new double[deep.Count];
            deepScene = SceneManager.GetActiveScene().name;
            Debug.Log("[Perf] deep mode: " + deep.Count + " markers");
        }

        void StopDeep()
        {
            foreach (var r in deep) r.Dispose();
            deep.Clear(); deepNames.Clear(); deepSum = null;
        }

        string Top(int count, bool lastFrame, int frameCount)
        {
            var idx = new List<int>();
            for (int i = 0; i < deep.Count; i++) idx.Add(i);
            System.Func<int, double> val = i => lastFrame ? deep[i].LastValue : deepSum[i] / Mathf.Max(1, frameCount);
            idx.Sort((a, b) => val(b).CompareTo(val(a)));
            var s = new StringBuilder();
            for (int k = 0; k < count && k < idx.Count; k++)
            {
                double ms = val(idx[k]) * 1e-6;
                if (ms < 0.05) break;
                s.Append("\n      ").Append(ms.ToString("0.00")).Append(" ms  ").Append(deepNames[idx[k]]);
            }
            return s.ToString();
        }

        void OnEnable()
        {
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory", 1);
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count", 1);
            lastGcCount = System.GC.CollectionCount(0);
            lastHeap = System.GC.GetTotalMemory(false);
            windowStart = Time.realtimeSinceStartup;
            Debug.Log("[Perf] monitor on: " + SystemInfo.graphicsDeviceName + " | " + SystemInfo.processorType + " | " + Screen.width + "x" + Screen.height +
                      " | quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " | recorders main=" + mainThread.Valid + " gc=" + gcAlloc.Valid + " render=" + batches.Valid);
        }

        void OnDisable()
        {
            StopDeep();
            mainThread.Dispose(); gcAlloc.Dispose(); gcUsed.Dispose(); batches.Dispose(); setPass.Dispose(); tris.Dispose(); casters.Dispose();
        }

        static bool InMap()
        {
            var s = SceneManager.GetActiveScene().name;
            return s.StartsWith("Map_") || s.StartsWith("Lapso");
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime * 1000f;
            float cpu = mainThread.Valid ? mainThread.LastValue * 1e-6f : 0f;

            // garbage made last frame
            long heap = System.GC.GetTotalMemory(false);
            int gcCount = System.GC.CollectionCount(0);
            bool gcRan = gcCount != lastGcCount;
            float allocKb = gcAlloc.Valid ? gcAlloc.LastValue / 1024f : Mathf.Max(0f, heap - lastHeap) / 1024f;
            if (gcRan) gcRuns += gcCount - lastGcCount;
            lastGcCount = gcCount; lastHeap = heap;

            float gpu = 0f;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) { gpu = (float)ft[0].gpuFrameTime; gpuSum += gpu; gpuN++; }

            if (!InMap()) { Reset(); return; }
            if (NoGui && GameUI.I != null && GameUI.I.enabled && Time.timeSinceLevelLoad > 2f) GameUI.I.enabled = false; // leak hunt: HUD off
            if (DeepWanted && Debug.isDebugBuild && Time.timeSinceLevelLoad > 2f && deepScene != SceneManager.GetActiveScene().name) StartDeep();
            if (deepSum != null) for (int i = 0; i < deep.Count; i++) deepSum[i] += deep[i].LastValue;

            if (n < frames.Length) frames[n++] = dt;
            cpuSum += cpu; cpuMax = Mathf.Max(cpuMax, cpu);
            allocSum += allocKb; allocMax = Mathf.Max(allocMax, allocKb);

            // the first frames after a load are always slow: skip them
            if (dt > HitchMs && Time.timeSinceLevelLoad > 3f)
            {
                hitches++;
                if (hitches <= 40)
                    Debug.Log("[Perf] HITCH " + dt.ToString("0") + " ms | main " + cpu.ToString("0.0") + " ms | gpu " + gpu.ToString("0.0") + " ms | gc " + (gcRan ? "SIM" : "não") +
                              " | alloc " + allocKb.ToString("0") + " KB | heap " + (heap >> 20) + " MB | t=" + Time.timeSinceLevelLoad.ToString("0.0") + "s" + (deepSum != null ? Top(14, true, 1) : ""));
            }

            if (Time.realtimeSinceStartup - windowStart >= Window) Report();
        }

        void Report()
        {
            if (n > 0)
            {
                System.Array.Sort(frames, 0, n);
                float sum = 0f;
                for (int i = 0; i < n; i++) sum += frames[i];
                float avg = sum / n, p50 = frames[n / 2], p99 = frames[Mathf.Min(n - 1, (int)(n * 0.99f))], worst = frames[n - 1];
                int bots = BotBrain.All.Count, avatars = PlayerAvatar.All.Count;
                sb.Length = 0;
                sb.Append("[Perf] ").Append(SceneManager.GetActiveScene().name)
                  .Append(" | fps ").Append((1000f / avg).ToString("0"))
                  .Append(" | frame avg ").Append(avg.ToString("0.0")).Append(" p50 ").Append(p50.ToString("0.0")).Append(" p99 ").Append(p99.ToString("0.0")).Append(" max ").Append(worst.ToString("0")).Append(" ms")
                  .Append(" | main avg ").Append((cpuSum / n).ToString("0.0")).Append(" max ").Append(cpuMax.ToString("0.0"))
                  .Append(" | gpu ").Append(gpuN > 0 ? (gpuSum / gpuN).ToString("0.0") : "?")
                  .Append(" | alloc/frame ").Append((allocSum / n).ToString("0.0")).Append(" KB max ").Append(allocMax.ToString("0"))
                  .Append(" | gc runs ").Append(gcRuns)
                  .Append(" | heap ").Append(System.GC.GetTotalMemory(false) >> 20).Append(" MB");
                if (gcUsed.Valid) sb.Append(" used ").Append(gcUsed.LastValue >> 20).Append(" MB");
                if (batches.Valid) sb.Append(" | batches ").Append(batches.LastValue).Append(" setpass ").Append(setPass.LastValue).Append(" tris ").Append(tris.LastValue / 1000).Append("k casters ").Append(casters.LastValue);
                int bodies = 0;
                foreach (var c in Effects.Corpses) if (c != null) bodies++;
                sb.Append(" | avatars ").Append(avatars).Append(" bots ").Append(bots).Append(" bodies ").Append(bodies).Append(" hitches ").Append(hitches);
                if (ForceGc) { System.GC.Collect(); sb.Append(" | live after GC ").Append((System.GC.GetTotalMemory(true) / 1048576f).ToString("0.0")).Append(" MB"); lastHeap = System.GC.GetTotalMemory(false); lastGcCount = System.GC.CollectionCount(0); }
                if (deepSum != null) sb.Append("\n   média por frame:").Append(Top(22, false, n));
                Debug.Log(sb.ToString());
            }
            Reset();
        }

        void Reset()
        {
            if (deepSum != null) System.Array.Clear(deepSum, 0, deepSum.Length);
            n = 0; hitches = 0; gcRuns = 0; cpuSum = cpuMax = gpuSum = allocSum = allocMax = 0f; gpuN = 0;
            windowStart = Time.realtimeSinceStartup;
        }
    }
}
