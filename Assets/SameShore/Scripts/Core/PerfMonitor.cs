using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// QA: measures instead of guessing. Logs a line every <see cref="interval"/> seconds to the Player.log (and the
    /// Editor log): frame time average / worst, the share of frames over the refresh budget (11.1 ms at 90 Hz),
    /// hitches (frames over twice the budget) with the moment they happened, managed allocations per frame and garbage
    /// collections, and, when the counters are available (development builds), draw calls, SetPass calls and triangles.
    /// The stats of the last window are exposed for the automated tests. Costs a few counters per frame, no allocation.
    /// </summary>
    public class PerfMonitor : MonoBehaviour
    {
        public float interval = 10f;
        public float budgetMs = 11.1f;
        public static PerfMonitor Instance { get; private set; }

        ProfilerRecorder _gcAlloc, _drawCalls, _setPass, _tris, _mainThread;
        float _windowStart;
        int _frames, _over, _hitches, _gc0;
        double _sumMs, _maxMs, _sumAlloc;
        long _maxAlloc;

        public struct Window { public float avgMs, maxMs, overPct, allocKBPerFrame; public int hitches, gcs, drawCalls, setPass; public long tris; }
        public Window Last { get; private set; }
        public Window Total => _total;
        Window _total;
        int _totalWindows;

        void Awake() { Instance = this; }

        void OnEnable()
        {
            _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            ResetWindow();
            if (XRSettingsRefreshRate() > 1f) budgetMs = 1000f / XRSettingsRefreshRate();
        }

        void OnDisable()
        {
            _gcAlloc.Dispose(); _drawCalls.Dispose(); _setPass.Dispose(); _tris.Dispose(); _mainThread.Dispose();
        }

        static float XRSettingsRefreshRate()
        {
            try { return OVRManager.display != null ? OVRManager.display.displayFrequency : 0f; } catch { return 0f; }
        }

        void ResetWindow()
        {
            _windowStart = Time.unscaledTime;
            _frames = _over = _hitches = 0;
            _sumMs = _maxMs = _sumAlloc = 0;
            _maxAlloc = 0;
            _gc0 = System.GC.CollectionCount(0);
        }

        void Update()
        {
            float ms = Time.unscaledDeltaTime * 1000f;
            if (Time.frameCount < 10) return;
            _frames++;
            _sumMs += ms;
            if (ms > _maxMs) _maxMs = ms;
            if (ms > budgetMs * 1.05f) _over++;
            if (ms > budgetMs * 2f)
            {
                _hitches++;
                if (_hitches <= 3)
                {
                    var gm = GameManager.Instance;
                    Debug.Log($"[SameShore][Perf] hitch {ms:F1} ms at t={Time.time:F1}s state={(gm != null ? gm.Current.ToString() : "-")} gc0={System.GC.CollectionCount(0) - _gc0}");
                }
            }
            if (_gcAlloc.Valid) { long a = _gcAlloc.LastValue; _sumAlloc += a; if (a > _maxAlloc) _maxAlloc = a; }
            if (Time.unscaledTime - _windowStart >= interval) Flush();
        }

        void Flush()
        {
            if (_frames == 0) { ResetWindow(); return; }
            var w = new Window
            {
                avgMs = (float)(_sumMs / _frames), maxMs = (float)_maxMs, overPct = 100f * _over / _frames, hitches = _hitches,
                allocKBPerFrame = (float)(_sumAlloc / _frames / 1024.0), gcs = System.GC.CollectionCount(0) - _gc0,
                drawCalls = _drawCalls.Valid ? (int)_drawCalls.LastValue : -1, setPass = _setPass.Valid ? (int)_setPass.LastValue : -1,
                tris = _tris.Valid ? _tris.LastValue : -1
            };
            Last = w;
            _totalWindows++;
            _total.avgMs += (w.avgMs - _total.avgMs) / _totalWindows;
            _total.maxMs = Mathf.Max(_total.maxMs, w.maxMs);
            _total.hitches += w.hitches;
            _total.gcs += w.gcs;
            _total.allocKBPerFrame += (w.allocKBPerFrame - _total.allocKBPerFrame) / _totalWindows;
            var gm = GameManager.Instance;
            var sb = new StringBuilder(160);
            sb.Append("[SameShore][Perf] ").Append(gm != null ? gm.Current.ToString() : "-")
              .Append(" avg ").Append(w.avgMs.ToString("F1")).Append(" ms, worst ").Append(w.maxMs.ToString("F1"))
              .Append(" ms, over budget ").Append(w.overPct.ToString("F0")).Append("%, hitches ").Append(w.hitches)
              .Append(", alloc ").Append(w.allocKBPerFrame.ToString("F2")).Append(" KB/frame, GC ").Append(w.gcs);
            if (w.drawCalls >= 0) sb.Append(", draws ").Append(w.drawCalls).Append(", setpass ").Append(w.setPass).Append(", tris ").Append(w.tris);
            sb.Append(", stereo ").Append(StereoWorldScale.Status);
            Debug.Log(sb.ToString());
            ResetWindow();
        }
    }
}
