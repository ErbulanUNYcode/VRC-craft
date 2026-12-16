Shader "VRC_MINE/Gen/VoxelAO"
{
    // Bakes the solid side and diagonal neighbours of the AIR voxel in front of a face, 18 bits per voxel (R32_UInt).
    // The bit layout is documented in BakedAO.cginc.
    Properties
    {
        _AirLimit ("First Non-Air Block ID", Int) = 2
        _WorldTex ("Voxel World", 3D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }

        // The quad is rebuilt from local corner coordinates, which can mirror its winding: never cull it.
        Cull Off
        ZTest Always
        ZWrite Off

        Pass
        {
            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "UnityCustomRenderTexture.cginc"

            struct AOV2F
            {
                float4 vertex : SV_POSITION;
                float3 localTexcoord : TEXCOORD0;
                float3 globalTexcoord : TEXCOORD2;
                nointerpolation uint primitiveID : TEXCOORD1;
            };

            uint _AirLimit;
            int _AOZonesCount;
            // xy = first texel, zw = size in texels (already wrapped, never crosses the edge)
            float4 _AORects[128];
            // x = first layer of the zone, y = number of layers, z = side of the prepared zone in texels
            float4 _AOLayers[128];
            Texture3D<uint> _WorldTex;

            AOV2F vert(appdata_customrendertexture v)
            {
                v2f_customrendertexture base = CustomRenderTextureVertexShader(v);
                AOV2F o;
                o.vertex = base.vertex;
                o.localTexcoord = base.localTexcoord;
                o.globalTexcoord = base.globalTexcoord;
                o.primitiveID = base.primitiveID;

                if (o.primitiveID >= (uint)_AOZonesCount)
                {
                    o.vertex.xy = float2(0.0, 0.0);
                    return o;
                }

                // Same mechanics as VoxelWorld: the prepared zone starts at texel (0,0); it is scaled about
                // the texture origin to the wanted size and moved by whole texels.
                float4 rect = _AORects[o.primitiveID];
                float baseSize = _AOLayers[o.primitiveID].z;
                float2 pixelClip = 2.0 / float2(_CustomRenderTextureWidth, _CustomRenderTextureHeight);
                float2 origin = float2(-1.0, -1.0);
                #if !UNITY_UV_STARTS_AT_TOP
                    origin.y = 1.0;
                    pixelClip.y = -pixelClip.y;
                #endif
                o.vertex.xy = origin + (o.vertex.xy - origin) * (rect.zw / baseSize) + rect.xy * pixelClip;
                return o;
            }

            bool Solid(int3 t)
            {
                if (t.z < 0 || t.z >= 128) return false;
                return _WorldTex.Load(int4(t.x & 511, t.y & 511, t.z, 0)) >= _AirLimit + 19u;
            }

            uint frag(AOV2F i) : SV_Target
            {
                if (i.primitiveID >= (uint)_AOZonesCount) return 0u;
                // The texel being written is taken from the rasterised pixel itself, so it is always the
                // texel that Load() reads later, whatever direction the zone local coordinates run in.
                // The quad is placed exactly like VoxelWorld places its chunk zone.
                int2 xy = (int2)i.vertex.xy;
                float2 layers = _AOLayers[i.primitiveID].xy;
                // a one-layer zone (block edit) needs no texture coordinate at all
                int layer = (int)layers.x;
                if (layers.y > 1.5) layer += min((int)floor(saturate(i.localTexcoord.z) * layers.y), (int)layers.y - 1);
                // Layers 128 and 129 are CPU metadata of the world texture: no AO there.
                if (layer >= 128) return 0u;

                int3 t = int3(xy, layer);
                uint result = 0u;
                // sides: -x, +x, -row, +row, -layer, +layer
                [unroll] for (int n = 0; n < 6; n++)
                {
                    int d = (n & 1) ? 1 : -1;
                    int3 o = n < 2 ? int3(d, 0, 0) : n < 4 ? int3(0, d, 0) : int3(0, 0, d);
                    if (Solid(t + o)) result |= 1u << n;
                }
                // diagonals of the three planes
                [unroll] for (int k = 0; k < 4; k++)
                {
                    int a = (k & 1) ? 1 : -1;
                    int b = (k & 2) ? 1 : -1;
                    if (Solid(t + int3(a, b, 0))) result |= 1u << (6 + k);
                    if (Solid(t + int3(0, a, b))) result |= 1u << (10 + k);
                    if (Solid(t + int3(a, 0, b))) result |= 1u << (14 + k);
                }
                return result;
            }

            ENDHLSL
        }
    }
}
