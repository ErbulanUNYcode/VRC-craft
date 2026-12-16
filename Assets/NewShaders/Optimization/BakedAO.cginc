// Baked ambient occlusion: layout shared by the bake shader, the world shader and the preview.
// One uint per AIR voxel, 18 bits, in TEXEL space (x, row, layer):
//   bits 0..5   : solid side neighbours  -x, +x, -row, +row, -layer, +layer
//   bits 6..9   : diagonal neighbours of the plane x/row,     index cu + 2*cv  (cu: +x, cv: +row)
//   bits 10..13 : diagonal neighbours of the plane row/layer, index cu + 2*cv  (cu: +row, cv: +layer)
//   bits 14..17 : diagonal neighbours of the plane x/layer,   index cu + 2*cv  (cu: +x, cv: +layer)
#ifndef BAKED_AO_INCLUDED
#define BAKED_AO_INCLUDED

// Every solid side darkens a gradient over the WHOLE block: 1 at that edge, 0 at the opposite edge.
// A diagonal neighbour is looked at only for a corner whose two sides are both empty:
// then that corner alone darkens, with a gradient over the whole block as well.
// axis: 0 = X faces, 1 = Y faces, 2 = Z faces. ft = fraction inside the voxel in texel space (x, row, layer).
float BakedAO(uint bits, uint axis, float3 ft)
{
    float2 f;
    uint su, sv, diagShift;
    if (axis == 1u)      { f = ft.xy; su = 0u; sv = 2u; diagShift = 6u; }
    else if (axis == 0u) { f = ft.yz; su = 2u; sv = 4u; diagShift = 10u; }
    else                 { f = ft.xz; su = 0u; sv = 4u; diagShift = 14u; }

    float2 g0 = 1 - f; // distance weights towards the - side
    float2 g1 = f;     // ... towards the + side
    float ao = 0;
    [unroll] for (uint k = 0u; k < 2u; k++)
    {
        float gu = k ? g1.x : g0.x;
        float gv = k ? g1.y : g0.y;
        ao += ((bits >> (su + k)) & 1u) * gu * gu;
        ao += ((bits >> (sv + k)) & 1u) * gv * gv;
    }
    [unroll] for (uint c = 0u; c < 4u; c++)
    {
        uint cu = c & 1u;
        uint cv = c >> 1u;
        bool sideU = ((bits >> (su + cu)) & 1u) != 0u;
        bool sideV = ((bits >> (sv + cv)) & 1u) != 0u;
        if (!sideU && !sideV && ((bits >> (diagShift + c)) & 1u) != 0u)
        {
            float w = (cu ? g1.x : g0.x) * (cv ? g1.y : g0.y);
            ao += w * w;
        }
    }
    return saturate(ao);
}
#endif
