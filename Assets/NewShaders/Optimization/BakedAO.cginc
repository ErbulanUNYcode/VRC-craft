// Baked ambient occlusion: layout shared by the bake shader, the world shader and the preview.
// One byte per AIR voxel, one bit per corner of the voxel, in TEXEL space (x, row, layer):
//   bit = cx + 2*crow + 4*clayer. A bit means "darken this corner" and is decided by the bake:
//   of the 3 side neighbours around the corner, 2 or 3 solid -> dark;
//   exactly 1 solid -> dark when the edge neighbour formed by the other two directions is solid.
// A face of the voxel only touches corners where its own neighbour is solid, so one bit serves all 3 faces.
#ifndef BAKED_AO_INCLUDED
#define BAKED_AO_INCLUDED

// Display: two dark corners on one edge of the face = a solid side -> gradient over the WHOLE block from
// that edge; a dark corner that is not on such an edge -> corner gradient over the whole block.
// axis: 0 = X faces, 1 = Y faces, 2 = Z faces. ft = fraction inside the voxel in texel space (x, row, layer);
// its component along the axis is 0 or 1 and selects the side of the voxel the face lies on.
half BakedAO(uint bits, uint axis, float3 ft)
{
    half2 f;
    uint su, sv, base;
    if (axis == 1u)      { f = ft.xy; su = 1u; sv = 2u; base = ft.z > 0.5 ? 4u : 0u; }
    else if (axis == 0u) { f = ft.yz; su = 2u; sv = 4u; base = ft.x > 0.5 ? 1u : 0u; }
    else                 { f = ft.xz; su = 1u; sv = 4u; base = ft.y > 0.5 ? 2u : 0u; }

    bool c00 = ((bits >> base) & 1u) != 0u;
    bool c10 = ((bits >> (base + su)) & 1u) != 0u;
    bool c01 = ((bits >> (base + sv)) & 1u) != 0u;
    bool c11 = ((bits >> (base + su + sv)) & 1u) != 0u;
    bool uMinus = c00 && c01, uPlus = c10 && c11, vMinus = c00 && c10, vPlus = c01 && c11;

    half2 g0 = 1 - f;
    half ao = 0;
    if (uMinus) ao += g0.x * g0.x;
    if (uPlus)  ao += f.x * f.x;
    if (vMinus) ao += g0.y * g0.y;
    if (vPlus)  ao += f.y * f.y;
    half w;
    w = g0.x * g0.y; if (c00 && !uMinus && !vMinus) ao += w * w;
    w = f.x * g0.y;  if (c10 && !uPlus && !vMinus)  ao += w * w;
    w = g0.x * f.y;  if (c01 && !uMinus && !vPlus)  ao += w * w;
    w = f.x * f.y;   if (c11 && !uPlus && !vPlus)   ao += w * w;
    return saturate(ao);
}
#endif
