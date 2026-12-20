using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Rubber.World
{
    public sealed partial class VillaRenderPerformancePreview
    {
        private const int Repetitions = 3;
        private const int FramesPerMode = 120;
        private const string ResultsDirectory = "Docs/VillaRenderBenchmarks";
        private static readonly string[] MetricNames =
        {
            "Draw calls", "Batches", "SetPass calls", "Vertices", "Triangles", "BRG/GRD draw calls",
            "Frame (ms)", "CPU main thread (ms)", "GPU (ms)"
        };

        internal bool BenchmarkRunning => benchmarkRunning;
        private bool benchmarkRunning;
        private Camera benchmarkCamera;
        private Pose originalCameraPose;
        private Pose samplePose;
        private RenderingMode previousRenderMode;
        private float previousTimeScale;
        private int previousVSync;
        private int previousFrameRate;

        private IEnumerator MeasureRendering(Camera camera)
        {
#if UNITY_EDITOR
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
            using var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);

            benchmarkCamera = camera;
            originalCameraPose = new Pose(camera.transform.localPosition, camera.transform.localRotation);
            previousRenderMode = mode;
            previousTimeScale = Time.timeScale;
            previousVSync = QualitySettings.vSyncCount;
            previousFrameRate = Application.targetFrameRate;
            samplePose = new Pose(camera.transform.position, camera.transform.rotation);
            benchmarkRunning = true;
            Time.timeScale = 0f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            int width = camera.pixelWidth;
            int height = camera.pixelHeight;
            bool collectGpu = FrameTimingManager.IsFeatureEnabled();
            var timings = new FrameTiming[1];
            var report = new StringBuilder("# Modern Villa 렌더링 벤치마크\n\n");
            report.AppendLine("빌라에서 보고된 프레임당 7천 이상 드로우콜과 400만 이상 지오메트리 처리량을 조사한다.");
            report.AppendLine("Forward+에서 원본, GPU Resident Drawer, GPU Resident Drawer와 GPU 오클루전 컬링을 비교한다.");
            report.AppendLine();
            report.AppendLine($"- 측정 시각 {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
            report.AppendLine($"- Unity {Application.unityVersion} Editor Play Mode, {width}×{height}, {SystemInfo.graphicsDeviceType}");
            report.AppendLine($"- CPU {SystemInfo.processorType}, GPU {SystemInfo.graphicsDeviceName}");
            report.AppendLine($"- VSync 끔, 프레임 제한 해제, 정지된 게임 상태에서 구도별 모드당 {FramesPerMode}프레임씩 {Repetitions}회");
            bool graded = TryGetComponent(out VillaShadingMaterialPreview preview) && preview.ShowGraded;
            report.AppendLine(graded ? "- 빌라 셰이딩 미리보기 재질 적용" : "- 재질 원본");
            report.AppendLine("- 지오메트리와 드로우콜은 Game 뷰 Stats의 UnityStats에서 읽는다. BRG/GRD 드로우콜로 인스턴싱 경로가 사용됐는지 확인한다.");
            report.AppendLine("- Frame은 실시간 프레임 간격이다. CPU main thread는 프로파일러 메인 스레드 프레임 시간이다.");
            report.AppendLine("- GPU 타이밍이나 카운터를 제공하지 않는 환경은 미수집으로 표시한다.");
            report.AppendLine("- 표는 중앙값, p95, 표본 수와 원본 중앙값 대비 감소량을 표시한다. 음수는 비용 증가다.");

            var views = new[]
            {
                (name: "측정 시작 위치", pose: samplePose),
                (name: "수영장 외부", pose: new Pose(new Vector3(-1.2f, 1.65f, 27.5f),
                    Quaternion.LookRotation(new Vector3(-3.9f, -1.53f, -1f))))
            };

            try
            {
                foreach (var view in views)
                {
                    samplePose = view.pose;
                    var samples = new List<double>[3, MetricNames.Length];
                    for (int variant = 0; variant < 3; variant++)
                        for (int metric = 0; metric < MetricNames.Length; metric++)
                            samples[variant, metric] = new List<double>(FramesPerMode * Repetitions);

                    for (int round = 0; round < Repetitions; round++)
                    {
                        for (int step = 0; step < 3; step++)
                        {
                            int variant = (round + step) % 3;
                            SetMode((RenderingMode)variant);
                            for (int warmup = 0; warmup < 60; warmup++)
                            {
                                if (collectGpu)
                                    FrameTimingManager.CaptureFrameTimings();
                                yield return null;
                            }

                            if (GPUResidentDrawer.IsInstanceOcclusionCullingEnabled() != (variant == 2))
                            {
                                Debug.LogWarning("Villa benchmark stopped: GPU occlusion state does not match the requested mode.", this);
                                yield break;
                            }

                            ulong lastGpuFrame = 0;
                            for (int frame = 0; frame < FramesPerMode; frame++)
                            {
                                yield return null;
                                int drawCalls = UnityStats.drawCalls;
                                int vertices = UnityStats.vertices;
                                int triangles = UnityStats.triangles;
                                if (!benchmarkCamera || camera.pixelWidth != width || camera.pixelHeight != height ||
                                    drawCalls <= 0 || vertices <= 0 || triangles <= 0)
                                {
                                    Debug.LogWarning("Villa benchmark stopped: rendering counters or the Game View size changed.", this);
                                    yield break;
                                }

                                samples[variant, 0].Add(drawCalls);
                                if (batches.Valid && batches.Count > 0) samples[variant, 1].Add(batches.LastValue);
                                samples[variant, 2].Add(UnityStats.setPassCalls);
                                samples[variant, 3].Add(vertices);
                                samples[variant, 4].Add(triangles);
                                samples[variant, 5].Add(UnityStats.hybridBatcherDrawCalls);
                                samples[variant, 6].Add(Time.unscaledDeltaTime * 1000d);
                                if (mainThread.Valid && mainThread.LastValue > 0)
                                    samples[variant, 7].Add(mainThread.LastValue / 1_000_000d);

                                if (!collectGpu)
                                    continue;

                                FrameTimingManager.CaptureFrameTimings();
                                if (FrameTimingManager.GetLatestTimings(1, timings) > 0 &&
                                    timings[0].gpuFrameTime > 0d && timings[0].frameStartTimestamp != lastGpuFrame)
                                {
                                    lastGpuFrame = timings[0].frameStartTimestamp;
                                    samples[variant, 8].Add(timings[0].gpuFrameTime);
                                }
                            }
                        }
                    }

                    AppendSummary(report, view.name, view.pose, samples);
                }

                Directory.CreateDirectory(ResultsDirectory);
                string path = Path.Combine(ResultsDirectory, $"VillaRenderBenchmark-{DateTime.Now:yyyyMMdd-HHmmss-fff}.md");
                File.WriteAllText(path, report.ToString());
                Debug.Log($"Villa benchmark saved to {Path.GetFullPath(path)}", this);
            }
            finally
            {
                RestoreBenchmark();
            }
#else
            yield break;
#endif
        }

        private void LateUpdate()
        {
            if (benchmarkRunning && benchmarkCamera)
                benchmarkCamera.transform.SetPositionAndRotation(samplePose.position, samplePose.rotation);
        }

        private void RestoreBenchmark()
        {
            if (!benchmarkRunning)
                return;

            benchmarkRunning = false;
            Time.timeScale = previousTimeScale;
            QualitySettings.vSyncCount = previousVSync;
            Application.targetFrameRate = previousFrameRate;
            if (benchmarkCamera)
                benchmarkCamera.transform.SetLocalPositionAndRotation(originalCameraPose.position, originalCameraPose.rotation);
            benchmarkCamera = null;
            SetMode(previousRenderMode);
        }

        private static void AppendSummary(StringBuilder report, string view, Pose pose, List<double>[,] samples)
        {
            report.AppendLine();
            report.AppendLine("## " + view);
            report.AppendLine();
            report.AppendLine(FormattableString.Invariant(
                $"카메라 위치 {pose.position:F3}, 회전 {pose.rotation.eulerAngles:F2}"));
            report.AppendLine();
            report.AppendLine("| 지표 | 원본 중앙값 / p95 (n) | 인스턴싱 중앙값 / p95 (n) | 인스턴싱 + 컬링 중앙값 / p95 (n) | 인스턴싱 감소 | 인스턴싱 + 컬링 감소 |");
            report.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");

            for (int metric = 0; metric < MetricNames.Length; metric++)
            {
                var original = samples[0, metric];
                var instanced = samples[1, metric];
                var culled = samples[2, metric];
                original.Sort();
                instanced.Sort();
                culled.Sort();
                report.AppendLine($"| {MetricNames[metric]} | {Statistics(original)} | {Statistics(instanced)} | " +
                    $"{Statistics(culled)} | {Reduction(original, instanced)} | {Reduction(original, culled)} |");
            }
        }

        private static double Median(List<double> values) =>
            (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2d;

        private static string Statistics(List<double> values) => values.Count == 0
            ? "미수집"
            : FormattableString.Invariant($"{Median(values):0.###} / {values[(int)Math.Ceiling(values.Count * 0.95) - 1]:0.###} ({values.Count})");

        private static string Reduction(List<double> original, List<double> candidate)
        {
            if (original.Count == 0 || candidate.Count == 0)
                return "비교 불가";

            double baseline = Median(original);
            double difference = baseline - Median(candidate);
            return baseline > 0d
                ? FormattableString.Invariant($"{difference:+0.###;-0.###;0} ({100d * difference / baseline:+0.##;-0.##;0}%)")
                : FormattableString.Invariant($"{difference:+0.###;-0.###;0}");
        }
    }
}
