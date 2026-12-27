// Zones d'une arme, dans son repère (z vers la bouche) : 0 corps, 1 avant, 2 crosse, 3 chargeur, 4 poignée (PaintZone).
#ifndef VRFPS_WEAPON_ZONES
#define VRFPS_WEAPON_ZONES

// Poignée : la même place sur toutes les armes, l'origine de l'arme est dans la paume (tools/blender/armes.py, pistol_grip).
bool onGrip(float3 at) { return at.y < 0.024 && at.z > -0.060 && at.z < 0.0150 + at.y * 0.25; }

float weaponZone(float3 at, float2 cuts, float whole)
{
    return whole >= 0.0 ? whole : onGrip(at) ? 4.0 : at.z < cuts.x ? 2.0 : at.z > cuts.y ? 1.0 : 0.0;
}
#endif
