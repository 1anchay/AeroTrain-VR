
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AeroTrain
{
    internal sealed class OpenRegionGraphics : IDisposable
    {
        readonly RenderPipelineAsset previous;
        readonly UniversalRenderPipelineAsset settings;

        public OpenRegionGraphics(int quality)
        {
            previous = QualitySettings.renderPipeline;
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset original) return;
            settings = Object.Instantiate(original);
            settings.name = "AeroTrain Open Region Graphics";
            settings.supportsCameraDepthTexture = true;
            settings.renderScale = quality switch { 0 => .78f, 1 => .9f, 4 => .95f, _ => 1 };
            settings.shadowDistance = quality switch { 0 => 20, 1 => 42, 3 => 112, 4 => 41, _ => 69 };
            settings.msaaSampleCount = quality switch { 0 => 1, 3 or 4 => 4, _ => 2 };
            settings.mainLightShadowmapResolution = quality == 3 ? 4096 : 2048;
            QualitySettings.renderPipeline = settings;
        }

        public void Dispose()
        {
            if (settings == null) return;
            if (QualitySettings.renderPipeline == settings) QualitySettings.renderPipeline = previous;
            Object.Destroy(settings);
        }
    }
}
