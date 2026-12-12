using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;

namespace UnityAgentKit
{
    /// <summary>
    /// フレーム時間と GC を測る。シナリオからは <c>yield return AgentPerf.Measure(秒, r =&gt; ...)</c>、
    /// 再生中のフックからは <c>hook PerfStart</c> → 待つ → <c>hook PerfStop</c>。
    /// フレーム時間は Time.unscaledDeltaTime（バッチモードでは上限なしで回るので、ほぼ CPU の時間）。
    /// GC は「1 フレームに確保したメモリ」（ProfilerRecorder の GC Allocated In Frame）と、GC が走った回数。
    /// </summary>
    [BridgeHooks]
    public static class AgentPerf
    {
        public struct Result
        {
            public int Frames;
            public float AvgMs, P95Ms, MaxMs;
            /// <summary>1 フレームに確保したメモリの平均と最大（バイト。測れない環境では -1）。</summary>
            public long GcAvgBytes, GcMaxBytes;
            /// <summary>測っている間に GC（世代 0）が走った回数。</summary>
            public int GcCollections;

            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "frames {0} avg {1:0.00}ms p95 {2:0.00}ms max {3:0.00}ms gc/frame avg {4} max {5} collections {6}",
                Frames, AvgMs, P95Ms, MaxMs, Bytes(GcAvgBytes), Bytes(GcMaxBytes), GcCollections);

            static string Bytes(long b) => b < 0 ? "n/a" : b < 1024 ? $"{b}B" : $"{b / 1024f:0.0}KB";
        }

        sealed class Sampler
        {
            readonly List<float> _ms = new List<float>(4096);
            readonly List<long> _gc = new List<long>(4096);
            ProfilerRecorder _rec;
            int _gc0;
            public bool Running { get; private set; }

            public void Start()
            {
                _ms.Clear(); _gc.Clear();
                _rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                _gc0 = GC.CollectionCount(0);
                Running = true;
            }

            public void Sample()
            {
                if (!Running) return;
                _ms.Add(Time.unscaledDeltaTime * 1000f);
                _gc.Add(_rec.Valid ? _rec.LastValue : -1);
            }

            public Result Stop()
            {
                Running = false;
                var r = new Result { Frames = _ms.Count, GcCollections = GC.CollectionCount(0) - _gc0, GcAvgBytes = -1, GcMaxBytes = -1 };
                if (_rec.Valid) _rec.Dispose();
                // 最初のフレームは測り始めの前の時間を含むので外す
                if (_ms.Count > 1) { _ms.RemoveAt(0); _gc.RemoveAt(0); }
                if (_ms.Count == 0) return r;
                var sorted = new List<float>(_ms); sorted.Sort();
                float sum = 0; foreach (var m in _ms) sum += m;
                r.Frames = _ms.Count;
                r.AvgMs = sum / _ms.Count;
                r.P95Ms = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))];
                r.MaxMs = sorted[sorted.Count - 1];
                if (_gc.Count > 0 && _gc[0] >= 0)
                {
                    long s = 0, mx = 0; foreach (var g in _gc) { s += g; mx = Math.Max(mx, g); }
                    r.GcAvgBytes = s / _gc.Count; r.GcMaxBytes = mx;
                }
                return r;
            }
        }

        /// <summary>seconds 秒（実時間）のあいだ毎フレーム測り、終わったら done を呼ぶ。</summary>
        public static IEnumerator Measure(float seconds, Action<Result> done)
        {
            var s = new Sampler();
            s.Start();
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) { yield return null; s.Sample(); }
            done?.Invoke(s.Stop());
        }

        // ---- フック（再生中） ----

        static Sampler s_hookSampler;

        sealed class Host : MonoBehaviour
        {
            void Update() => s_hookSampler?.Sample();
        }

        static Host s_host;

        /// <summary>PerfStart — 毎フレームの計測を始める（PerfStop で結果）。</summary>
        public static string PerfStart(string[] args)
        {
            if (s_host == null)
            {
                var go = new GameObject("AgentPerf") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(go);
                s_host = go.AddComponent<Host>();
            }
            s_hookSampler = new Sampler();
            s_hookSampler.Start();
            return "measuring";
        }

        /// <summary>PerfStop — PerfStart からの結果（フレーム数・平均・95%・最大の時間、1 フレームの GC、GC の回数）。</summary>
        public static string PerfStop(string[] args)
        {
            if (s_hookSampler == null || !s_hookSampler.Running) return "ERROR: PerfStart first";
            var r = s_hookSampler.Stop();
            s_hookSampler = null;
            return r.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPlayStatics() { s_hookSampler = null; s_host = null; }
    }
}
