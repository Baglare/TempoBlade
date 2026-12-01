using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dilim sahne renderer'inin ekran gecisleri (yalniz Render Graph):
///   1) Tutulma (T4): saydamlardan ONCE renk derecesi, hemen ardindan kahraman silueti (AstralVoid). 2D uyari katmani
///      saydam oldugu icin sonra ve tam renkte cizilir.
///   2) Glitch: post-islemden once, yalniz AstralGlitch.Strength > 0 iken. Bosta hic gecis eklenmez.
/// Siluet, malzeme degistirmeden cizilir: kahraman renderer'lari HeroRenderingLayer bitini tasir (AstralTempoDriver
/// T4'te ekler, bitince geri alir). Bu yuzden ModelHitFlash ve TempoEmissionDriver etkilenmez.
/// </summary>
public class AstralScreenFeature : ScriptableRendererFeature
{
    /// <summary>Tutulma silueti icin rendering layer biti (isik katmanlarinda kullanilmayan yuksek bir bit).</summary>
    public const uint HeroRenderingLayer = 1u << 20;

    /// <summary>Kahramanin anahtar isigi ve arka kenari (AstralSurface okur; isik katmani degildir).</summary>
    public const uint HeroKeyLayer = 1u << 21;

    [Tooltip("Hidden/TempoBlade/AstralGlitch")]
    public Shader screenShader;
    [Tooltip("T4 silueti (TempoBlade/AstralVoid malzemesi).")]
    public Material eclipseMaterial;

    private Material screenMaterial;
    private Material lightShadowMaterial; // isik golge ilk gerektiginde kurulur
    private GlitchPass glitchPass;
    private BreakPass breakPass;
    private EclipsePass eclipsePass;

    public override void Create()
    {
        CoreUtils.Destroy(screenMaterial);
        screenMaterial = screenShader != null ? CoreUtils.CreateEngineMaterial(screenShader) : null;
        breakPass = new BreakPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        glitchPass = new GlitchPass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        eclipsePass = new EclipsePass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        Camera cam = renderingData.cameraData.camera;
        if (screenMaterial == null || !AstralGlitch.AppliesTo(cam)) return;

        if (AstralGlitch.Eclipse > 0.002f)
        {
            if (SliceState.lightShadow && lightShadowMaterial == null)
            {
                Shader shadow = Resources.Load<Shader>("Shaders/AstralLightShadow");
                if (shadow != null && shadow.isSupported) lightShadowMaterial = CoreUtils.CreateEngineMaterial(shadow);
            }
            eclipsePass.Setup(screenMaterial, eclipseMaterial, SliceState.lightShadow ? lightShadowMaterial : null);
            renderer.EnqueuePass(eclipsePass);
        }
        if (AstralBreakWave.Active)
        {
            breakPass.Setup(screenMaterial);
            renderer.EnqueuePass(breakPass);
        }
        if (AstralGlitch.Strength > 0.002f && !AstralGlitch.Muted)
        {
            glitchPass.Setup(screenMaterial);
            renderer.EnqueuePass(glitchPass);
        }
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(screenMaterial);
        CoreUtils.Destroy(lightShadowMaterial);
        screenMaterial = null;
        lightShadowMaterial = null;
    }

    private static TextureHandle CreateTarget(RenderGraph graph, TextureHandle source, string name)
    {
        TextureDesc desc = graph.GetTextureDesc(source);
        desc.name = name;
        desc.clearBuffer = false;
        desc.msaaSamples = MSAASamples.None;
        desc.bindTextureMS = false;
        desc.depthBufferBits = DepthBits.None;
        return graph.CreateTexture(desc);
    }

    // ------------------------------------------------------------------ glitch

    private class GlitchPass : ScriptableRenderPass
    {
        private static readonly int CenterId = Shader.PropertyToID("_GlitchCenter");
        private static readonly int ParamsId = Shader.PropertyToID("_GlitchParams");
        private Material material;

        public GlitchPass()
        {
            profilingSampler = new ProfilingSampler("Astral Glitch");
            requiresIntermediateTexture = true;
        }

        public void Setup(Material m) => material = m;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()) return;

            AstralGlitch.Evaluate(cameraData.camera, out Vector4 center, out Vector4 parameters);
            material.SetVector(CenterId, center);
            material.SetVector(ParamsId, parameters);
            AstralScreenGuard.Apply(material, cameraData.camera);

            TextureHandle source = resources.activeColorTexture;
            TextureHandle target = CreateTarget(renderGraph, source, "_AstralGlitch");
            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, material, 0), "Astral Glitch");
            resources.cameraColor = target;
        }
    }

    // ------------------------------------------------------------------ T3 kirilma dalgasi

    private class BreakPass : ScriptableRenderPass
    {
        private static readonly int CenterId = Shader.PropertyToID("_BreakCenter");
        private static readonly int WaveId = Shader.PropertyToID("_BreakWave");
        private Material material;

        public BreakPass()
        {
            profilingSampler = new ProfilingSampler("Astral Kirilma Dalgasi");
            requiresIntermediateTexture = true;
        }

        public void Setup(Material m) => material = m;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()) return;

            AstralBreakWave.Evaluate(cameraData.camera, out Vector4 center, out Vector4 wave);
            material.SetVector(CenterId, center);
            material.SetVector(WaveId, wave);
            AstralScreenGuard.Apply(material, cameraData.camera);

            TextureHandle source = resources.activeColorTexture;
            TextureHandle target = CreateTarget(renderGraph, source, "_AstralBreakWave");
            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, material, 2), "Astral Kirilma Dalgasi");
            resources.cameraColor = target;
        }
    }

    // ------------------------------------------------------------------ tutulma (T4)

    private class EclipsePass : ScriptableRenderPass
    {
        private static readonly int ParamsId = Shader.PropertyToID("_EclipseParams");
        private static readonly int FadeId = Shader.PropertyToID("_AstralVoidFade");
        private static readonly List<ShaderTagId> Tags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"), new ShaderTagId("SRPDefaultUnlit")
        };

        private Material screen;
        private static readonly int ShadowId = Shader.PropertyToID("_AstralLightShadow");
        private static readonly int ShadowFootId = Shader.PropertyToID("_AstralLightShadowFoot");
        private Material silhouette;
        private Material lightShadow;

        private class DrawData
        {
            public RendererListHandle list;
            public float fade;
        }

        private class ShadowData
        {
            public RendererListHandle list;
            public Vector4 slope, foot;
        }

        public EclipsePass()
        {
            profilingSampler = new ProfilingSampler("Astral Tutulma");
            requiresIntermediateTexture = true;
        }

        public void Setup(Material screenMaterial, Material silhouetteMaterial, Material lightShadowMaterial)
        {
            screen = screenMaterial;
            silhouette = silhouetteMaterial;
            lightShadow = lightShadowMaterial;
        }

        /// <summary>
        /// Golgenin zeminde metre basina kaymasi: ay isiginin yonu, boyu sinirli (uzun golge saldiri alani sanilmasin).
        /// </summary>
        private static Vector4 ShadowSlope(float strength)
        {
            Vector3 up = Iso3DSettings.Tilt * Vector3.up;
            Vector3 light = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : -up;
            float down = Mathf.Max(0.05f, -Vector3.Dot(light, up));
            Vector3 slope = (light + up * Vector3.Dot(light, -up)) / down;
            float length = slope.magnitude;
            slope = length > 1e-3f ? slope / length * Mathf.Clamp(length, 0.95f, 1.1f) : Iso3DSettings.Tilt * new Vector3(0.95f, 0f, 0f);
            return new Vector4(slope.x, slope.y, slope.z, strength);
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
            UniversalLightData lightData = frameData.Get<UniversalLightData>();
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid()) return;

            Vector3 vp = cameraData.camera.WorldToViewportPoint(AstralGlitch.EclipseCenter);
            screen.SetVector(ParamsId, new Vector4(AstralGlitch.Eclipse, vp.x, vp.y, 0f));

            // Renk derecesi: kopya -> kaynaga geri. Kaynak MSAA'li olabilir, derinligiyle eslesmesi icin ayni hedefe yazilir.
            TextureHandle color = resources.activeColorTexture;
            TextureHandle copy = CreateTarget(renderGraph, color, "_AstralEclipseCopy");
            renderGraph.AddBlitPass(color, copy, Vector2.one, Vector2.zero, passName: "Astral Tutulma Kopya");
            renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(copy, color, screen, 1), "Astral Tutulma Derece");

            Transform hero = AstralTempoDriver.Instance != null ? AstralTempoDriver.Instance.Hero : null;
            if (lightShadow != null && hero != null)
            {
                // Derece UYGULANDIKTAN sonra ve saydamlardan (saldiri uyarilari) ONCE: uyari her zaman ustte kalir.
                DrawingSettings cast = RenderingUtils.CreateDrawingSettings(
                    Tags, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
                cast.overrideMaterial = lightShadow;
                cast.overrideMaterialPassIndex = 0;
                var castFilter = new FilteringSettings(RenderQueueRange.all, ~0, HeroRenderingLayer);
                var castParams = new RendererListParams(renderingData.cullResults, cast, castFilter);
                using (var builder = renderGraph.AddRasterRenderPass<ShadowData>("Astral Isik Golge", out ShadowData data, profilingSampler))
                {
                    data.list = renderGraph.CreateRendererList(castParams);
                    data.slope = ShadowSlope(Mathf.SmoothStep(0f, 1f, AstralGlitch.Eclipse));
                    Vector3 foot = hero.position;
                    data.foot = new Vector4(foot.x, foot.y, foot.z, 0f);
                    builder.AllowGlobalStateModification(true);
                    builder.UseRendererList(data.list);
                    builder.SetRenderAttachment(color, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (ShadowData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(ShadowId, d.slope);
                        ctx.cmd.SetGlobalVector(ShadowFootId, d.foot);
                        ctx.cmd.DrawRendererList(d.list);
                        ctx.cmd.SetGlobalVector(ShadowId, Vector4.zero);
                    });
                }
            }

            if (silhouette == null) return;
            DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(
                Tags, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
            drawing.overrideMaterial = silhouette;
            drawing.overrideMaterialPassIndex = 0;
            var filtering = new FilteringSettings(RenderQueueRange.all, ~0, HeroRenderingLayer);
            var listParams = new RendererListParams(renderingData.cullResults, drawing, filtering);

            using (var builder = renderGraph.AddRasterRenderPass<DrawData>("Astral Tutulma Silueti", out DrawData data, profilingSampler))
            {
                data.list = renderGraph.CreateRendererList(listParams);
                // Siluet malzemesi bir varliktir: Play'de ona yazilirsa editor dosyaya kaydedebilir. Kaplama yalniz bu
                // cizim icin global olarak kurulur ve hemen sifirlanir; kopya malzeme yoktur, sizacak nesne de yoktur.
                data.fade = 1f - Mathf.SmoothStep(0f, 1f, AstralGlitch.Eclipse);
                builder.AllowGlobalStateModification(true);
                builder.UseRendererList(data.list);
                builder.SetRenderAttachment(color, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
                {
                    ctx.cmd.SetGlobalFloat(FadeId, d.fade);
                    ctx.cmd.DrawRendererList(d.list);
                    ctx.cmd.SetGlobalFloat(FadeId, 0f);
                });
            }
        }
    }
}
