// Shared helper of Ripple.fx: the offset of a ripple centred on the middle of the view.
// Editing this file alone makes the editor compile Ripple.fx again (it is listed as a dependency of its cache file).

float2 RippleOffset(float2 uv, float2 viewSize, float strength, float frequency)
{
    float2 centred = (uv - 0.5f) * viewSize;
    float distanceToCentre = length(centred);
    float wave = sin(distanceToCentre * frequency);
    float2 direction = distanceToCentre > 0.0f ? centred / distanceToCentre : float2(0.0f, 0.0f);
    return direction * wave * strength / viewSize;
}
