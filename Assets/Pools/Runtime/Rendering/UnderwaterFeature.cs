using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Pools
{
    /// <summary>
    /// Absorption and in-scattering between the eye and the scene while the near plane touches water.
    /// The decision is made per camera from <see cref="WaterBody"/>, so no state leaks between cameras, and the pass
    /// is not recorded at all for a dry camera. Water surfaces seen from the air handle their own path.
    /// </summary>
    public sealed class UnderwaterFeature : ScriptableRendererFeature
    {
        public Shader shader;
        Material m_Material; UnderwaterPass m_Pass;

        public override void Create()
        {
            m_Pass = new UnderwaterPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;
            var cam = renderingData.cameraData.camera;
            WaterBody body = WaterBody.Find(cam.transform.position, 0.25f);
            if (body == null) return;
            if (m_Material == null) { if (shader == null) return; m_Material = CoreUtils.CreateEngineMaterial(shader); }
            m_Pass.Setup(m_Material, body.Index);
            m_Pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(m_Material); m_Material = null; }

        sealed class UnderwaterPass : ScriptableRenderPass
        {
            static readonly int k_Body = Shader.PropertyToID("_PoolsCameraBody");
            Material m_Material; int m_Body;
            class PassData { public Material material; public int body; }

            public void Setup(Material material, int body) { m_Material = material; m_Body = body; }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeColorTexture.IsValid() || !resources.cameraDepthTexture.IsValid()) return;
                using var builder = renderGraph.AddRasterRenderPass<PassData>("Pools Underwater", out var data);
                data.material = m_Material; data.body = m_Body;
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc<PassData>(static (d, ctx) =>
                {
                    d.material.SetInteger(k_Body, d.body);
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3);
                    ctx.cmd.DrawProcedural(Matrix4x4.identity, d.material, 1, MeshTopology.Triangles, 3);
                });
            }
        }
    }
}
