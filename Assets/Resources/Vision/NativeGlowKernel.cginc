// Adapted from the supplied game's shader_optimized_glow ("Disk Glow" by Xor).
// Kept independent of Unity declarations so the production kernel can also be
// executed against the archived GLSL in the offscreen GPU regression check.
#ifndef VISION_NATIVE_GLOW_KERNEL
#define VISION_NATIVE_GLOW_KERNEL
float4 VisionDiskGlow(float2 uv,float2 texel,float glowRadius)
{
    float4 total=float4(0,0,0,0);
    float weightTotal=0.0;
    float radius=1.0;
    float2 sampleOffset=float2(0.1666667,0)*glowRadius;
    for(int i=0;i<36;i++)
    {
        radius+=0.48184812891336154/radius;
        sampleOffset=float2(-0.7373688*sampleOffset.x-0.6754904*sampleOffset.y,
                      0.6754904*sampleOffset.x-0.7373688*sampleOffset.y);
        float weight=1.0/radius;
        total+=VISION_GLOW_SAMPLE(uv+sampleOffset*(radius-1.0)*texel)*weight;
        weightTotal+=weight;
    }
    return total/weightTotal;
}
#endif
