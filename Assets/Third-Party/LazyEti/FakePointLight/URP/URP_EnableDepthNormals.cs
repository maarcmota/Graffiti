namespace UnityEngine.Rendering.Universal
{
    internal class URP_EnableDepthNormals : ScriptableRendererFeature
    {

        private EnableDepthNormalsPass m_depthNormalsPass = null;

        public override void Create()
        {
            // Create the pass...
            if (m_depthNormalsPass == null) m_depthNormalsPass = new EnableDepthNormalsPass ();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool shouldAdd = m_depthNormalsPass.Setup (renderer);
            if (shouldAdd) renderer.EnqueuePass (m_depthNormalsPass);
        }

        private class EnableDepthNormalsPass : ScriptableRenderPass
        {
            internal bool Setup(ScriptableRenderer renderer)
            {
                ConfigureInput (ScriptableRenderPassInput.Normal);
                return true;
            }
#if UNITY_6000_0_OR_NEWER
            public override void RecordRenderGraph(RenderGraphModule.RenderGraph renderGraph, ContextContainer frameData) { }
#else
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) { }
#endif
        }
    }
}
