#if FG_PERF
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using FootballGame.Sim.Teams;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace FootballGame.Game.Perf
{
    /// <summary>
    /// The phone speed test. Only in builds made with FootballGame > Build iOS speed test (it defines FG_PERF); normal
    /// builds don't contain it. Plays the same silent CPU-vs-CPU game every time, records each frame for three minutes,
    /// writes Documents/perf/perf_report.json and quits.
    /// </summary>
    public sealed class PerfRun : MonoBehaviour
    {
        const float WarmUp = 12f, Measure = 180f, Window = 15f;
        const uint Seed = 4242;
        const int Home = 0, Away = 3;

        /// <summary>One stretch of the run, to show heat building up and the quality settings stepping down.</summary>
        [Serializable]
        public sealed class Stretch
        {
            public double FromSecond;
            public PerfSummary Frames;
            public int QualityLevel;
            /// <summary>0 normal, 1 fair, 2 serious, 3 critical, -1 unknown.</summary>
            public int Heat;
            public double MemoryMb;
        }

        [Serializable]
        public sealed class Report
        {
            public string Build, Device, System, Date, Teams, Quality;
            public int Width, Height, TargetFps;
            public bool DevelopmentBuild, Finished;
            public PerfSummary Frames, CpuMain, CpuRender, Gpu;
            public double PeakMemoryMb, AverageGarbageBytesPerFrame;
            public float BatteryStart, BatteryEnd;
            public List<Stretch> Stretches = new List<Stretch>();
        }

        readonly List<float> _frames = new List<float>(32768), _main = new List<float>(32768), _render = new List<float>(32768), _gpu = new List<float>(32768);
        readonly List<float> _stretch = new List<float>(4096);
        readonly FrameTiming[] _timing = new FrameTiming[1];
        readonly Report _report = new Report();
        ProfilerRecorder _garbage, _memory;
        double _garbageSum;
        int _garbageFrames;
        float _t, _stretchFrom;
        bool _done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            AudioListener.volume = 0f;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            GameSetup.Home = Home; GameSetup.Away = Away;
            MatchRunner.SeedOverride = Seed;
            MatchRunner.WeatherOverride = Weather.Clear;
            MatchRunner.Autoplay = true;
            var go = new GameObject("PerfRun");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfRun>();
        }

        void OnEnable()
        {
            _garbage = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        }

        void OnDisable() { _garbage.Dispose(); _memory.Dispose(); }

        void Update()
        {
            if (_done) return;
            AudioListener.volume = 0f;   // the game's own sound setting must not bring it back
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            FrameTimingManager.CaptureFrameTimings();
            if (_t < WarmUp) { _report.BatteryStart = SystemInfo.batteryLevel; return; }

            float ms = dt * 1000f;
            _frames.Add(ms); _stretch.Add(ms);
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
            {
                var f = _timing[0];
                if (f.cpuMainThreadFrameTime > 0) _main.Add((float)f.cpuMainThreadFrameTime);
                if (f.cpuRenderThreadFrameTime > 0) _render.Add((float)f.cpuRenderThreadFrameTime);
                if (f.gpuFrameTime > 0) _gpu.Add((float)f.gpuFrameTime);
            }
            if (_garbage.Valid) { _garbageSum += _garbage.LastValue; _garbageFrames++; }

            float at = _t - WarmUp;
            if (at - _stretchFrom >= Window) CloseStretch(at);
            if (at >= Measure) Finish(true);
        }

        void CloseStretch(float at)
        {
            double mb = (_memory.Valid && _memory.LastValue > 0 ? _memory.LastValue : Profiler.GetTotalReservedMemoryLong()) / 1048576.0;
            _report.PeakMemoryMb = Math.Max(_report.PeakMemoryMb, mb);
            _report.Stretches.Add(new Stretch
            {
                FromSecond = _stretchFrom, Frames = PerfSummary.Of(_stretch, Application.targetFrameRate),
                QualityLevel = RenderQuality.Level, Heat = Heat(), MemoryMb = mb
            });
            _stretch.Clear();
            _stretchFrom = at;
        }

        // leaving the app ends the run: a paused phone would look like one enormous frame
        void OnApplicationPause(bool paused) { if (paused && !_done && _frames.Count > 0) Finish(false); }

        void Finish(bool whole)
        {
            _done = true;
            int target = Application.targetFrameRate;
            var stamp = Resources.Load<TextAsset>("build_stamp");
            _report.Build = stamp != null ? stamp.text : "";
            _report.Device = SystemInfo.deviceModel;
            _report.System = SystemInfo.operatingSystem;
            _report.Date = DateTime.UtcNow.ToString("u");
            _report.Teams = $"home {Home}, away {Away}, seed {Seed}, clear weather";
            _report.Quality = RenderQuality.Report;
            _report.Width = Screen.width; _report.Height = Screen.height; _report.TargetFps = target;
            _report.DevelopmentBuild = Debug.isDebugBuild;
            _report.Finished = whole;
            _report.Frames = PerfSummary.Of(_frames, target);
            _report.CpuMain = PerfSummary.Of(_main, target);
            _report.CpuRender = PerfSummary.Of(_render, target);
            _report.Gpu = PerfSummary.Of(_gpu, target);
            _report.AverageGarbageBytesPerFrame = _garbageFrames > 0 ? _garbageSum / _garbageFrames : -1;
            _report.BatteryEnd = SystemInfo.batteryLevel;

            string dir = Path.Combine(Application.persistentDataPath, "perf");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "perf_report.json"), JsonUtility.ToJson(_report, true));
            Debug.Log($"[FootballGame] speed test {(whole ? "finished" : "cut short")}: {_report.Frames.AverageFps:0.0} fps, 95% within {_report.Frames.P95Ms:0.0} ms");
            if (whole) Application.Quit();
        }

#if UNITY_IOS && !UNITY_EDITOR
        // written into the Xcode project by IosPerfBuild
        [DllImport("__Internal")] static extern int FGPerfThermalState();
        static int Heat() => FGPerfThermalState();
#else
        static int Heat() => -1;
#endif
    }
}
#endif
