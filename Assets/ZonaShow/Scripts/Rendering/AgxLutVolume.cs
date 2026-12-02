using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[VolumeComponentMenu("Post-processing/AgX External LUT")]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class AgxLutVolume : VolumeComponent
{
    [Tooltip("HDRP-compatible 3D LUT encoded in LogC.")]
    public Texture3DParameter lut = new Texture3DParameter(null);

    [Tooltip("Blend between the original color and the LUT output.")]
    public ClampedFloatParameter contribution = new ClampedFloatParameter(0.689f, 0f, 1f);

    public bool IsActive()
    {
        var texture = lut.value as Texture3D;
        return active
            && texture != null
            && texture.width == texture.height
            && texture.height == texture.depth
            && contribution.value > 0f;
    }
}
