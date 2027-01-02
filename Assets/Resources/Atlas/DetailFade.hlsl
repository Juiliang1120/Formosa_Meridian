#ifndef FORMOSA_DETAIL_FADE
#define FORMOSA_DETAIL_FADE
// Interleaved gradient noise stays fixed on the screen. Both passes use the
// same pixel and complementary comparisons, even where the surfaces overlap.
void ApplyDetailFade(float2 pixel, float cutoff)
{
    if (cutoff == 0. || cutoff <= -1.) return;
    float noise = frac(52.9829189 * frac(dot(floor(pixel), float2(.06711056, .00583715))));
    if (cutoff > 0. ? noise < cutoff : noise >= -cutoff) discard;
}
#endif
