#ifndef VRC_MINE_WORLD_VERTEX_DECODE
#define VRC_MINE_WORLD_VERTEX_DECODE

// Chunk mesh vertex: a single UInt32 in TEXCOORD0 (baked by ChunkMeshGenerator, "Bake Chunk Meshes").
//   bits  0-1  corner of the quad (0..3)
//   bits  2-3  axis of the quad (0 X, 1 Y, 2 Z)
//   bits  4-11 slice: X/Z slice 0..31, Y layer 0..128
//   bits 12-13 block row along Y (0..3), X/Z quads only
//   bits 14-31 free
// The decoder restores the old vertex position, color flags and uv, so the rest of the vertex code is unchanged.
struct WorldVertexIn { uint packed : TEXCOORD0; };

void DecodeWorldVertex(uint p, out float4 vertex, out float4 color, out float2 uv)
{
    uint k = p & 3u;
    uint axis = (p >> 2) & 3u;
    float i = (float)((p >> 4) & 255u);
    float j = (float)((p >> 12) & 3u);
    float top = (float)((k ^ (k >> 1)) & 1u); // corners 1 and 2
    float far = (float)(k >> 1);              // corners 2 and 3
    float a = k == 0u ? 0.0 : k == 1u ? 0.25 : k == 2u ? 0.75 : 1.0;
    if (axis == 0u)
    {
        vertex = float4(i, j * 32.0 + top * 32.0, far * 32.0, 1.0);
        color = float4(1.0, 0.0, 0.0, a);
        uv = float2(i, j);
    }
    else if (axis == 2u)
    {
        vertex = float4(far * 32.0, j * 32.0 + top * 32.0, i, 1.0);
        color = float4(0.0, 0.0, 1.0, a);
        uv = float2(i, j + 4.0);
    }
    else
    {
        vertex = float4(far * 32.0, i, top * 32.0, 1.0);
        color = float4(0.0, 1.0, 0.0, a);
        float n = i - 1.0;
        uv = i < 0.5 ? float2(31.0, 7.0) : float2(fmod(n, 32.0), floor(n / 32.0) + 8.0);
    }
}

#endif
