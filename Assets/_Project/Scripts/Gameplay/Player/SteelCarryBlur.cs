using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Rubber.Gameplay.Player
{
    // Enqueue only for the player view, leaving overlay UI and other cameras sharp.
    internal sealed class SteelCarryBlur : ScriptableRenderPass, System.IDisposable
    {
        private static readonly int Grip = Shader.PropertyToID("_Grip");
        private readonly Camera view;
        private Material material;
        private bool active;

        internal SteelCarryBlur(Camera view)
        {
            this.view = view;
            requiresIntermediateTexture = true;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        internal void SetWeight(float weight, float fatigue)
        {
            if (weight <= 0f || !view)
            {
                if (active) RenderPipelineManager.beginCameraRendering -= Enqueue;
                active = false;
                return;
            }
            if (!material)
                material = CoreUtils.CreateEngineMaterial(Resources.Load<Shader>("SteelCarryBlur"));
            material.SetVector(Grip, new Vector4(weight, fatigue, 0f, 0f));
            if (active) return;
            RenderPipelineManager.beginCameraRendering += Enqueue;
            active = true;
        }

        private void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            var desc = renderGraph.GetTextureDesc(source);
            desc.name = "Steel Grip Blur";
            desc.clearBuffer = false;
            var destination = renderGraph.CreateTexture(desc);
            var blit = new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0);
            renderGraph.AddBlitPass(blit, "Steel Grip Blur");
            resources.cameraColor = destination;
        }

        public void Dispose()
        {
            SetWeight(0f, 0f);
            CoreUtils.Destroy(material);
        }
    }
}
