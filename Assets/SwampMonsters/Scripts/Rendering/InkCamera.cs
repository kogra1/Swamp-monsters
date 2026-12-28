using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace SwampMonsters
{
    /// <summary>Adds the ink pass to this camera only. Injected from here so the project's renderer asset stays untouched.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class InkCamera : MonoBehaviour
    {
        static readonly int InkId = Shader.PropertyToID("_SwampInk"), InkColorId = Shader.PropertyToID("_SwampInkColor"), HurtColorId = Shader.PropertyToID("_SwampHurtColor");

        [Range(0, 3)] public float LineWidth = 1.15f;
        [Range(0, 1)] public float Strength = .9f;
        [HideInInspector] public float Hurt, Focus;

        Camera view;
        Pass pass;
        Material ink;

        void OnEnable()
        {
            view = GetComponent<Camera>();
            ink = Look.Make("Ink");
            pass = new Pass { Ink = ink };
            var data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            RenderPipelineManager.beginCameraRendering += Inject;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Inject;
            Destroy(ink);
        }

        void Inject(ScriptableRenderContext context, Camera cam)
        {
            if (cam != view) return;
            Shader.SetGlobalVector(InkId, new Vector4(Mathf.Max(1f, LineWidth * cam.pixelHeight / 1000f), Strength, Hurt, Focus));
            Shader.SetGlobalVector(InkColorId, new Color(.02f, .006f, .035f));
            Shader.SetGlobalVector(HurtColorId, Paint.Lin(0xC4163A));
            cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material Ink;
            sealed class Data { public Material Ink; public TextureHandle From; }

            public Pass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid() || !res.cameraNormalsTexture.IsValid()) return;
                var from = res.activeColorTexture;
                var desc = graph.GetTextureDesc(from);
                desc.name = "_SwampInked";
                desc.clearBuffer = false;
                var to = graph.CreateTexture(desc);
                using (var b = graph.AddRasterRenderPass<Data>("Swamp Ink", out var data))
                {
                    data.Ink = Ink;
                    data.From = from;
                    b.UseTexture(from);
                    b.UseTexture(res.cameraDepthTexture);
                    b.UseTexture(res.cameraNormalsTexture);
                    b.SetRenderAttachment(to, 0);
                    b.SetRenderFunc(static (Data d, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, d.From, new Vector4(1, 1, 0, 0), d.Ink, 0));
                }
                res.cameraColor = to;
            }
        }
    }
}
