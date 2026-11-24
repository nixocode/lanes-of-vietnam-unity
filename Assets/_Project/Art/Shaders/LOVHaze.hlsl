// The air between the camera and what it sees (PLAN §12.83): a haze in the horizon's colour, none over the lanes, and
// thickening beyond them with distance, a little thinner higher up, as TARGET.jpg's treeline and hills stand in it.
// Unity's own fog (exponential squared, from the camera) cannot begin at a distance; this can. Set by SkyLighting:
//   _LovHaze: x where it begins (m from the camera), y how fast it thickens (per m), z the most it reaches (0..1),
//             w how much thinner it is 30 m up (0..1);
//   _LovHazeColor: its colour, linear.
// The mountains have their own aerial perspective and define LOV_NO_HAZE before including LOVLit.hlsl.
#ifndef LOV_HAZE_INCLUDED
#define LOV_HAZE_INCLUDED

float4 _LovHaze;
half3 _LovHazeColor;

half LOV_HazeAt(float3 positionWS)
{
    float d = length(positionWS - _WorldSpaceCameraPos);
    half a = 1.0 - exp(-max(0.0, d - _LovHaze.x) * _LovHaze.y);
    a *= 1.0 - _LovHaze.w * saturate(positionWS.y / 30.0);
    return a * _LovHaze.z;
}

half3 LOV_Haze(half3 c, float3 positionWS)
{
    return lerp(c, _LovHazeColor, LOV_HazeAt(positionWS));
}

#endif
