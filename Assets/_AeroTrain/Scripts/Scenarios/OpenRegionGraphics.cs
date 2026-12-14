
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
            settings.shadowDistance = quality switch { 0 => 20, 1 => 42, 3 => 152, 4 => 41, _ => 105 };
            settings.msaaSampleCount = quality switch { 0 => 1, 3 or 4 => 4, _ => 2 };
            settings.mainLightShadowmapResolution = quality is 2 or 3 ? 4096 : 2048;
            if (quality is 2 or 3)
            {
                settings.supportsCameraOpaqueTexture = true;
                settings.shadowCascadeCount = 3;
                settings.cascade3Split = new Vector2(.115f, .38f);
                settings.cascadeBorder = .16f;
                settings.shadowDepthBias = .67f;
                settings.shadowNormalBias = .42f;
            }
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
