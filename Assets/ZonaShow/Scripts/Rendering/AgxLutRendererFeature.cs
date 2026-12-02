using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

public sealed class AgxLutRendererFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader m_Shader;

    private Material m_Material;
    private AgxLutPass m_Pass;

    public override void Create()
    {
        CoreUtils.Destroy(m_Material);

        if (m_Shader == null)
            m_Shader = Shader.Find("Hidden/Graffiti/AgxLutTonemapping");

        if (m_Shader == null)
        {
            m_Material = null;
            Debug.LogError("AgX LUT shader was not found.", this);
            return;
        }

        m_Material = CoreUtils.CreateEngineMaterial(m_Shader);
        m_Pass = new AgxLutPass
        {
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing
        };
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (m_Material == null || m_Pass == null)
            return;

        var volume = VolumeManager.instance.stack.GetComponent<AgxLutVolume>();
        if (volume == null || !volume.IsActive())
            return;

        m_Pass.Setup(m_Material, (Texture3D)volume.lut.value, volume.contribution.value);
        renderer.EnqueuePass(m_Pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(m_Material);
        m_Material = null;
    }

    private sealed class AgxLutPass : ScriptableRenderPass
    {
        private static readonly int LutId = Shader.PropertyToID("_AgxLut");
        private static readonly int LutParamsId = Shader.PropertyToID("_AgxLut_Params");

        private Material m_Material;
        private Texture3D m_Lut;
        private float m_Contribution;

        public AgxLutPass()
        {
            requiresIntermediateTexture = true;
        }

        public void Setup(Material material, Texture3D lut, float contribution)
        {
            m_Material = material;
            m_Lut = lut;
            m_Contribution = contribution;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (m_Material == null || m_Lut == null)
                return;

            var resources = frameData.Get<UniversalResourceData>();
            var source = resources.activeColorTexture;
            var destinationDescriptor = renderGraph.GetTextureDesc(source);
            destinationDescriptor.name = "AgX LUT";
            destinationDescriptor.clearBuffer = false;
            var destination = renderGraph.CreateTexture(destinationDescriptor);

            m_Material.SetTexture(LutId, m_Lut);
            m_Material.SetVector(
                LutParamsId,
                new Vector4(1f / m_Lut.width, m_Lut.width - 1f, m_Contribution, 0f));

            var blitParameters = new RenderGraphUtils.BlitMaterialParameters(
                source,
                destination,
                m_Material,
                0);
            renderGraph.AddBlitPass(blitParameters, "Apply AgX LUT");
            renderGraph.AddCopyPass(destination, source, "Write AgX LUT to Camera");
        }
    }
}
