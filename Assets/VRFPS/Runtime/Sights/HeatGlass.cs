using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Sights
{
    /// <summary>
    /// Traces de chaleur (<see cref="HeatTraces"/>), puis vitres de l'image thermique : opaques à la chaleur, elles se dessinent par-dessus le reste. Elles se reconnaissent à leur rang dans la file de
    /// rendu, juste avant les autres transparents : fumées, halos et pluie, eux, se traversent et ne sont donc jamais dessinés.
    /// </summary>
    public sealed class HeatGlass : ScriptableRendererFeature
    {
        public Shader Heat;
        Pass _pass;

        public override void Create() => _pass = new Pass { renderPassEvent = RenderPassEvent.AfterRenderingOpaques + 1 };

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!Heat) return;
            _pass.Heat = Heat;
            renderer.EnqueuePass(_pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            static readonly System.Collections.Generic.List<ShaderTagId> Tags = new System.Collections.Generic.List<ShaderTagId> { new ShaderTagId("UniversalForward") };
            public Shader Heat;
            class Data { public RendererListHandle List; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var rendering = frame.Get<UniversalRenderingData>();
                var target = frame.Get<UniversalResourceData>();
                var how = RenderingUtils.CreateDrawingSettings(Tags, rendering, frame.Get<UniversalCameraData>(), frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
                how.overrideShader = Heat;
                using var builder = graph.AddRasterRenderPass<Data>("Heat Glass", out var data, "HeatGlass", 0); // nom écrit : sinon le chemin du dossier de travail part dans l'appli
                data.List = graph.CreateRendererList(new RendererListParams(rendering.cullResults, how, new FilteringSettings(new RenderQueueRange(HeatModel.GlassQueue, HeatModel.GlassQueue))));
                builder.UseRendererList(data.List);
                builder.SetRenderAttachment(target.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(target.activeDepthTexture, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    HeatTraces.Draw(context.cmd); // sur le décor, sous les vitres
                    context.cmd.DrawRendererList(d.List);
                });
            }
        }
    }
}
