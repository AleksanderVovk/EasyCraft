#ifndef EASYCRAFT_WORLD_LIGHT
#define EASYCRAFT_WORLD_LIGHT
half3 _EasyCraftDarkening;
half3 EasyCraftWorldLight(half3 color)
{
    return color * (1 - _EasyCraftDarkening);
}
#endif
