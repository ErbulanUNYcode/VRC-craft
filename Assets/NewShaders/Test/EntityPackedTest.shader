// Test shader for the packed entity vertex.
// Vertex attributes (POSITION is not used):
//   TEXCOORD0 (uint): bits 0-13 = X + 17*(Y + 33*Z) in 1/16 block steps (Y up to 32 = 2 blocks), bits 14-22 = U + 17*V in 2-pixel steps,
//                     bit 23 = random object offset (not used by this test shader), bit 24 = wind sway (X/Z),
//                     bits 28-29 = box type (0 none, 1 wall post, 2 neighbour checks, 3 reserved for stairs), bit 31 = "complex vertex" (extra logic skipped when 0).
//   TEXCOORD1 (uint): bits 0-9 = Texture2DArray slice, 10-12 = face (-X,+X,-Y,+Y,-Z,+Z),
//                     13-21 = box rule payload: Y, X, Z axis states (3 bits each: check on, side, mode).
// _Nb* properties: simulated neighbour block ids and the id of the current block itself (later they come from the voxel texture).
Shader "VRC_MINE/Test/EntityPackedTest"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas (Texture2DArray)", 2DArray) = "" {}
        _AtlasSize ("Atlas size (px)", Float) = 32
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
        _AirLimit ("First Non-Air Block ID", Int) = 1
        // Simulated surroundings (a stand-in for the voxel texture): ids of the six neighbours and of the current block. Written by EntityMaker.
        _NbMinX ("Neighbour -X", Int) = 0
        _NbPlusX ("Neighbour +X", Int) = 0
        _NbMinY ("Neighbour -Y", Int) = 0
        _NbPlusY ("Neighbour +Y", Int) = 0
        _NbMinZ ("Neighbour -Z", Int) = 0
        _NbPlusZ ("Neighbour +Z", Int) = 0
        _NbSelf ("Current block", Int) = 0
        _WindStrength ("Wind strength (blocks)", Range(0, 0.3)) = 0.06
        _WindSpeed ("Wind speed", Float) = 1.2
        _WindScale ("Wind scale", Float) = 0.8
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Back // flat boxes get a second, reversed triangle pair from the mesh builder (same vertices)

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma require 2darray
            #include "UnityCG.cginc"

            UNITY_DECLARE_TEX2DARRAY(_Atlas);
            float _AtlasSize;
            float _Cutoff;
            uint _AirLimit; // set automatically by MineAtlas
            float _EntityTime; // set by the editor while wind is animated; 0 elsewhere (falls back to _Time.y)
            float _WindStrength;
            float _WindSpeed;
            float _WindScale;
            float _NbMinX, _NbPlusX, _NbMinY, _NbPlusY, _NbMinZ, _NbPlusZ, _NbSelf;
            #define _NeighborsA float4(_NbMinX, _NbPlusX, _NbMinY, _NbPlusY) // -X, +X, -Y, +Y
            #define _NeighborsB float4(_NbMinZ, _NbPlusZ, _NbSelf, 0.0)      // -Z, +Z, current block id

            struct appdata
            {
                uint packed : TEXCOORD0;
                uint slice : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float slice : TEXCOORD1;
            };

            float2 Hash22(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash22(i).x, Hash22(i + float2(1, 0)).x, f.x),
                            lerp(Hash22(i + float2(0, 1)).x, Hash22(i + float2(1, 1)).x, f.x), f.y);
            }

            // A neighbour is closed when it is solid (id >= air limit) or the same block as this one.
            bool Closed(float id, float air, float self)
            {
                return id >= air || (self > 0.5 && id == self);
            }

            // One axis of the box rule. state bits: 0 = check on, 1 = side (0 minus, 1 plus), 2 = mode (0 hide when closed, 1 show when closed).
            bool AxisHidden(uint state, float idMinus, float idPlus, float air, float self)
            {
                if ((state & 1u) == 0u) return false;
                bool closed = Closed((state & 2u) != 0u ? idPlus : idMinus, air, self);
                return closed != ((state & 4u) != 0u);
            }

            v2f vert(appdata v)
            {
                // Mixed-radix unpack (constant divisors compile to multiply-shift).
                uint pos = v.packed & 16383u;
                uint x = pos % 17u;
                uint yz = pos / 17u;
                uint y = yz % 33u;
                uint z = yz / 33u;
                uint uvq = (v.packed >> 14u) & 511u;
                uint u = (uvq % 17u) * 2u; // atlas pixels
                uint w = (uvq / 17u) * 2u;
                float3 p = float3(x, y, z) / 16.0;
                bool hide = false;

                // Bit 31: only complex vertices pay for the extra work.
                if (v.packed >> 31u)
                {
                    uint extra = (v.packed >> 23u) & 3u; // bit 0 random offset, bit 1 wind
                    uint vtype = (v.packed >> 28u) & 3u; // 0 = none, 1 = wall post, 2 = neighbour checks, 3 = stairs (reserved)
                    float2 origin = float2(unity_ObjectToWorld._m03, unity_ObjectToWorld._m23);
                    if (extra & 2u)
                    {
                        float2 wp = (origin + p.xz) * _WindScale;
                        float t = (_EntityTime != 0.0 ? _EntityTime : _Time.y) * _WindSpeed;
                        p.xz += (float2(Noise(wp + t), Noise(wp.yx - t + 37.0)) - 0.5) * 2.0 * _WindStrength;
                    }
                    if (vtype == 2u)
                    {
                        // Box rule payload (TEXCOORD1 bits 13-21): Y, X, Z axis states, 3 bits each. _NeighborsB.z is the id of the current block.
                        uint rule = (v.slice >> 13u) & 511u;
                        float air = (float)_AirLimit;
                        float self = _NeighborsB.z;
                        // Any axis that wants the vertex hidden wins: disappearing has priority over showing.
                        hide = AxisHidden(rule & 7u, _NeighborsA.z, _NeighborsA.w, air, self)
                            || AxisHidden((rule >> 3u) & 7u, _NeighborsA.x, _NeighborsA.y, air, self)
                            || AxisHidden((rule >> 6u) & 7u, _NeighborsB.x, _NeighborsB.y, air, self);
                    }
                    else if (vtype == 1u)
                    {
                        // Wall post: reads all four sides and Up; hidden when the wall runs straight and nothing is above.
                        float air = (float)_AirLimit;
                        float self = _NeighborsB.z;
                        bool xm = Closed(_NeighborsA.x, air, self), xp = Closed(_NeighborsA.y, air, self);
                        bool zm = Closed(_NeighborsB.x, air, self), zp = Closed(_NeighborsB.y, air, self);
                        bool up = Closed(_NeighborsA.w, air, self);
                        bool straight = (zm && zp && !xm && !xp) || (xm && xp && !zm && !zp);
                        hide = straight && !up;
                    }
                }

                v2f o;
                o.pos = UnityObjectToClipPos(float4(p, 1.0));
                o.uv = float2(u, w) / _AtlasSize;
                o.slice = v.slice & 1023u;
                if (hide) o.pos = float4(2.0, 2.0, 2.0, 1.0); // collapse the vertex off screen
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = UNITY_SAMPLE_TEX2DARRAY(_Atlas, float3(i.uv, i.slice));
                clip(col.a - _Cutoff);
                return fixed4(col.rgb, 1.0);
            }
            ENDCG
        }
    }
}
