using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Rubber.World
{
    [DisallowMultipleComponent]
    public sealed partial class VillaRenderPerformancePreview : MonoBehaviour
    {
        private enum RenderingMode { Original, Instancing, InstancingAndOcclusion }

        private RenderPipelineAsset originalOverride;
        private UniversalRenderPipelineAsset instancing;
        private UniversalRenderPipelineAsset occlusion;
        private RenderingMode mode;
        private string modeLabel = "Original";
        private readonly List<Canvas> hiddenCanvases = new();
        public static bool PreviewUiHidden { get; private set; }

        private void OnEnable()
        {
            if (SceneManager.GetActiveScene() != gameObject.scene ||
                GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset source ||
                !SystemInfo.supportsComputeShaders ||
                BatchRendererGroup.BufferTarget != BatchBufferTarget.RawBuffer ||
                !source.IsGPUResidentDrawerSupportedBySRP(out _, out _))
            {
                modeLabel = "GPU instancing unavailable";
                return;
            }

            originalOverride = QualitySettings.renderPipeline;
            instancing = CreatePipeline(source, false);
            occlusion = CreatePipeline(source, true);
            SetMode(RenderingMode.Original);
        }

        private static UniversalRenderPipelineAsset CreatePipeline(UniversalRenderPipelineAsset source, bool cull)
        {
            var pipeline = Instantiate(source);
            pipeline.hideFlags = HideFlags.DontSave;
            pipeline.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing;
            pipeline.gpuResidentDrawerEnableOcclusionCullingInCameras = cull;
            return pipeline;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (SceneManager.GetActiveScene() == gameObject.scene && keyboard?.f10Key.wasPressedThisFrame == true)
                SetPreviewUiHidden(!PreviewUiHidden);

            if (!instancing || benchmarkRunning || keyboard == null)
                return;

            if (keyboard.f8Key.wasPressedThisFrame)
                SetMode((RenderingMode)(((int)mode + 1) % 3));
            else if (keyboard.f9Key.wasPressedThisFrame && Camera.main && Time.timeScale > 0f)
                StartCoroutine(MeasureRendering(Camera.main));
        }

        private void SetMode(RenderingMode next)
        {
            mode = next;
            QualitySettings.renderPipeline = mode switch
            {
                RenderingMode.Instancing => instancing,
                RenderingMode.InstancingAndOcclusion => occlusion,
                _ => originalOverride
            };

            modeLabel = mode switch
            {
                RenderingMode.Instancing => "GPU instancing",
                RenderingMode.InstancingAndOcclusion => "GPU instancing + occlusion",
                _ => "Original"
            };
        }

        private void OnDisable()
        {
            if (PreviewUiHidden)
                SetPreviewUiHidden(false);

            if (benchmarkRunning) StopAllCoroutines();
            RestoreBenchmark();

            if (instancing && (QualitySettings.renderPipeline == instancing || QualitySettings.renderPipeline == occlusion))
                QualitySettings.renderPipeline = originalOverride;

            if (instancing) Destroy(instancing);
            if (occlusion) Destroy(occlusion);
            instancing = null;
            occlusion = null;
        }

        private void OnGUI()
        {
            if (PreviewUiHidden)
                return;

            string description = benchmarkRunning ? "Measuring: " + modeLabel : "F8: " + modeLabel;
            GUI.Box(new Rect(12f, 40f, 480f, 26f), description + "   |   F9: benchmark   |   F10: hide UI");
        }

        private void SetPreviewUiHidden(bool hidden)
        {
            PreviewUiHidden = hidden;
            if (hidden)
            {
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                {
                    if (!canvas.enabled)
                        continue;

                    hiddenCanvases.Add(canvas);
                    canvas.enabled = false;
                }
                return;
            }

            foreach (var canvas in hiddenCanvases)
                if (canvas)
                    canvas.enabled = true;
            hiddenCanvases.Clear();
        }
    }
}
