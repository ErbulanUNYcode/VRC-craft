Shader "VRC_MINE/WorldShowAO"
{
    Properties
    {
        _AirLimit ("First Non-Air Block ID", Int) = 1
        _MainTex ("Texture", 3D) = "white" {}
        _InitChunks ("InitChunks", 2D) = "white" {}
        _Optimizer ("Optimizer", 2D) = "white" {}
        _Atlas ("Atlas", 2DArray) = "" {}
        _AtlasFlipMap ("AtlasFlipMap", 2DArray) = "" {}
        _BiomeColor ("Biome Color", 2D) = "white" {}
        _FogColorFront ("Fog Color towards the sun", Color) = (1,1,1,1)
        _FogColorBack ("Fog Color away from the sun", Color) = (1,1,1,1)
        _UpLightColor ("UpLightColor", Color) = (1,1,1,1)
        _DownLightColor ("DownLightColor", Color) = (1,1,1,1)
        _RightLightColor ("RightLightColor", Color) = (1,1,1,1)
        _LeftLightColor ("LeftLightColor", Color) = (1,1,1,1)
        _FrontLightColor ("FrontLightColor", Color) = (1,1,1,1)
        _BackLightColor ("BackLightColor", Color) = (1,1,1,1)
        _ShadowMap ("ShadowMap", 2D) = "white" {}
        _ShadowMap1 ("ShadowMap", 2D) = "white" {}
        _Special ("Special", Float) = 0
        _AOTex ("Baked AO (VoxelAO)", 3D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="WorldChunk" }

        Cull Off
        Blend One Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "../Optimization/SurfaceVisibility.cginc"
            #include "../Optimization/WorldVertexDecode.cginc"
            #include "../Optimization/BakedAO.cginc"
            
            Texture3D<uint> _MainTex;
            Texture3D<uint> _AOTex;
            // Fixed settings, compiled in (were material values).
            #define AO_STRENGTH 0.5h
            #define WORLD_BRIGHTNESS 1.5h
            Texture2D<fixed2> _LightTex;
            Texture2D<fixed4> _InitChunks;
            Texture2D<uint4> _Optimizer;
            UNITY_DECLARE_TEX2DARRAY(_Atlas);
            Texture2DArray<float4> _AtlasFlipMap;
            sampler2D _BiomeColor;
            fixed4 _FogColorFront;
            fixed4 _FogColorBack;
            float4 _FogSunDirection; // xz: horizontal direction to the sun, normalized (set by GradientGenerator)
            fixed4 _UpLightColor;
            fixed4 _DownLightColor;
            fixed4 _RightLightColor;
            fixed4 _LeftLightColor;
            fixed4 _FrontLightColor;
            fixed4 _BackLightColor;
            float4x4 _ShadowMatrix;
            float4 _ShadowLodOffset;
            Texture2D<float4> _ShadowMap;
            SamplerState shadow_point_clamp_sampler;
            float4 _ShadowMap_TexelSize;
            sampler2D _ShadowMap1;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 inter : TEXCOORD0;
                float3 shadow : TEXCOORD1;
                half4 fog : TEXCOORD2; // rgb: fog color for this direction, a: fog amount
                nointerpolation fixed faceData : TEXCOORD3;
                nointerpolation fixed4 light : TEXCOORD6;
                // depth slope of the face in shadow-map texels, constant per face axis
                nointerpolation float2 shadowSlope : TEXCOORD4;
            };

            v2f vert(WorldVertexIn vin)
            {
                appdata v;
                DecodeWorldVertex(vin.packed, v.vertex, v.color, v.uv);
                v2f o = (v2f)0;
                bool face;

                if(v.color.y!=1||v.vertex.y>0)
                {
                    int2 ch = unity_ObjectToWorld._m03_m23;
                    ch>>=5;
                    ch&=15;
                    ch*=int2(32,12);
                    if(v.color.x)
                    {
                        face =_WorldSpaceCameraPos.x<unity_ObjectToWorld._m03+v.vertex.x;
                        ch.y+=face?192:0;
                        uint4 t = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        o.light=face?_LeftLightColor:_RightLightColor;
                        v.vertex.y-=(v.color.a%1)==0?0:32;
                        v.vertex.y+=v.color.a%1==0?t.x:t.y;
                        v.vertex.z=v.color.a>0.5?t.z:t.w;
                    }
                    else if(v.color.z)
                    {
                        face =_WorldSpaceCameraPos.z<unity_ObjectToWorld._m23+v.vertex.z;
                        ch.y+=face?192:0;
                        uint4 t = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        o.light=face?_BackLightColor:_FrontLightColor;
                        v.vertex.y-=v.color.a%1==0?0:32;
                        v.vertex.y+=v.color.a%1==0?t.x:t.y;
                        v.vertex.x=v.color.a>0.5?t.z:t.w;
                    }
                    else if(v.color.y)
                    {
                        face =_WorldSpaceCameraPos.y<unity_ObjectToWorld._m13+v.vertex.y;
                        ch.y+=face?192:0;
                        uint4 t = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        o.light=face?_DownLightColor:_UpLightColor;
                        v.vertex.z=v.color.a%1==0?t.x:t.y;
                        v.vertex.x=v.color.a>0.5?t.z:t.w;
                    }
                }
                else
                {
                    face =_WorldSpaceCameraPos.y<unity_ObjectToWorld._m13+v.vertex.y;
                    o.light=face?_DownLightColor:_UpLightColor;
                }
                o.inter.xz = v.vertex.xz + unity_ObjectToWorld._m03_m23;
                o.inter.y = v.vertex.y;
                if(o.light.a>0)
                o.shadow= mul(_ShadowMatrix, float4(o.inter, 1)).xyz/2+0.5;
                else
                o.shadow.xy= mul(_ShadowMatrix, float4(o.inter, 1)).xy/2+0.5;
                float3 camOffset = (_WorldSpaceCameraPos - o.inter)/270; // fog is full at 270 m
                o.fog.a = dot(camOffset.xz, camOffset.xz);
                // -1 = away from the sun (moon side), +1 = towards the sun. The alpha of each fog color sets how far
                // its own color holds from its side towards the middle: 0 = linear over the whole half circle, 1 = up to the middle.
                float sunSide = dot(normalize(-camOffset).xz, _FogSunDirection.xz); // planar gradient along the moon-sun axis
                float fogEdgeBack = _FogColorBack.a - 1.0, fogEdgeFront = 1.0 - _FogColorFront.a;
                float towardsSun = saturate((sunSide - fogEdgeBack) / max(fogEdgeFront - fogEdgeBack, 1e-4));
                o.fog.rgb = lerp(_FogColorBack.rgb, _FogColorFront.rgb, towardsSun);

                float3 objectPos = round(unity_ObjectToWorld._m03_m13_m23);
                float3 relativePos = v.vertex.xyz + objectPos - _WorldSpaceCameraPos;
                float3 viewPos = mul((float3x3)UNITY_MATRIX_V, relativePos);
                o.vertex = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                
                o.inter.xz = v.vertex.xz + (int2(unity_ObjectToWorld._m03_m23)&511);
                uint axis = v.color.x ? 0u : v.color.y ? 1u : 2u;
                o.faceData = (axis | (face ? 4u : 0u)) * 0.125;
                // The shadow coordinate is linear in the world position, so the face plane in shadow space is
                // spanned by two columns of _ShadowMatrix (the face tangents). Same result as cross(ddx, ddy).
                float3 mx = _ShadowMatrix._m00_m10_m20, my = _ShadowMatrix._m01_m11_m21, mz = _ShadowMatrix._m02_m12_m22;
                float3 plane = axis == 0u ? cross(my, mz) : axis == 1u ? cross(mx, mz) : cross(mx, my);
                float2 slope = abs(plane.z) > 1e-12 ? -plane.xy / plane.z : 0.0;
                o.shadowSlope = clamp(slope * _ShadowMap_TexelSize.xy, -0.002, 0.002);

                return o;
            }

            uint block(int3 pos)
            {
                if (pos.y < 0 || pos.y >= 128) return 0;
                return _MainTex.Load(int4(pos.x & 511, 511 - (pos.z & 511), pos.y, 0));
            }

            bool isVine(uint id)
            {
                return (id >= 245u && id <= 248u) ||
                       (id > _AirLimit && id < _AirLimit + 5u);
            }

            uint normalizeVine(uint id)
            {
                if (id >= 245u && id <= 248u)
                    return _AirLimit + 1u + (id - 245u);
                return id;
            }

            // The visualizer sees the outside voxel first and the inside voxel second.
            // Own side is foliage; opposite side is air for the first voxel and foliage
            // for the second voxel. All other vine directions are air.
            uint convertVine(uint id, uint side, bool first)
            {
                if (!isVine(id)) return id;

                uint normalized = normalizeVine(id);
                uint own = side == 0u ? _AirLimit + 2u :
                           side == 1u ? _AirLimit + 1u :
                           side == 4u ? _AirLimit + 4u : _AirLimit + 3u;
                uint opposite = side == 0u ? _AirLimit + 1u :
                                side == 1u ? _AirLimit + 2u :
                                side == 4u ? _AirLimit + 3u : _AirLimit + 4u;

                if (normalized == own)
                    return first ? id : (((side & 1u) != 0u) ? 0u : id);
                if (normalized == opposite)
                    return first ? 0u : id;
                return 0u;
            }

            float3 BiomeTint(float3 worldPos)
            {
                // Same layout as block(): x & 511, 511 - (z & 511), 512 x 512 texture.
                // Continuous coordinates, so the sampler's bilinear filter blends
                // between neighbouring blocks instead of snapping per voxel.
                float2 uv = float2(worldPos.x + 0.5, 511.5 - worldPos.z) / 512.0;
                return tex2Dlod(_BiomeColor, float4(uv, 0, 0)).rgb;
            }

            int Hash3(int x, int y, int z, int v)
            {
                int h = x * 73856093
                      ^ y * 19349663
                      ^ z * 83492791
                      ^ v * 2654435761;

                h ^= (h >> 13);
                h *= 1274126177;
                h ^= (h >> 16);

                return h & 7;
            }

            bool DebugGrid(float3 p, int3 offset)
            {
                if (offset.x && (abs(frac(p.y) - 0.5) > 0.494 || abs(frac(p.z) - 0.5) > 0.494)) return true;
                if (offset.y && (abs(frac(p.x) - 0.5) > 0.494 || abs(frac(p.z) - 0.5) > 0.494)) return true;
                if (offset.z && (abs(frac(p.x) - 0.5) > 0.494 || abs(frac(p.y) - 0.5) > 0.494)) return true;
                return false;
            }

            fixed4 DebugGridColor(int3 offset)
            {
                if (offset.x) return fixed4(1, 0, 0, 1);
                if (offset.y) return fixed4(0, 1, 0, 1);
                return fixed4(0, 0, 1, 1);
            }

            fixed4 SampleSurface(uint id, int3 voxel, float2 uv, uint atlasFace, float mipLevel)
            {
                uint2 tile = uint2(id & 15u, id >> 4);
                if (id > 9u && (id < _AirLimit + 12u || id >= _AirLimit + 19u))
                {
                    fixed4 flip = _AtlasFlipMap.Load(int4(tile, atlasFace, 0));
                    int bits = Hash3(voxel.x, voxel.y, voxel.z, round(flip.w * 255));
                    if (flip.x && (bits & 1)) uv = uv.yx;
                    if (flip.y && (bits & 2)) uv.x = 1 - uv.x;
                    if (flip.z && (bits & 4)) uv.y = 1 - uv.y;
                }
                return UNITY_SAMPLE_TEX2DARRAY_LOD(_Atlas, float3((uv + tile) / 16.0, atlasFace), mipLevel);
            }

            float SampleNearShadow(float3 coord, float2 slope)
            {
                int2 size = (int2)_ShadowMap_TexelSize.zw;
                float2 pixel = coord.xy * size - 0.5;
                int2 basePixel = (int2)floor(pixel);
                float2 weight = frac(pixel);
                // One Gather instead of 4 Loads. Gather order: x (0,1), y (1,1), z (1,0), w (0,0); taps are (0,0) (1,0) (0,1) (1,1).
                float4 depths = _ShadowMap.GatherRed(shadow_point_clamp_sampler, (float2(basePixel) + 1.0) / float2(size)).wzxy;
                float4 gaps;
                [unroll] for (int tap = 0; tap < 4; tap++)
                {
                    float2 texel = float2(basePixel + int2(tap & 1, tap >> 1));
                    gaps[tap] = coord.z + dot(slope, texel - pixel) - depths[tap];
                }
                float4 visibility = 1.0 - 0.9 * smoothstep(0.0, 0.0003, gaps);
                int nearestTap = (weight.x >= 0.5 ? 1 : 0) + (weight.y >= 0.5 ? 2 : 0);
                float4 tapWeights = float4((1.0 - weight.x) * (1.0 - weight.y),
                                           weight.x * (1.0 - weight.y),
                                           (1.0 - weight.x) * weight.y,
                                           weight.x * weight.y);
                float4 blockers = step(0.0004, gaps) * tapWeights;
                float neighborGap = dot(gaps, blockers) / max(dot(blockers, float4(1, 1, 1, 1)), 0.0001);
                float gap = gaps[nearestTap] > 0.0004 ? gaps[nearestTap] : neighborGap;
                float width = lerp(0.12, 1.0, smoothstep(0.0004, 0.006, gap));
                weight = smoothstep(0.5 - 0.5 * width, 0.5 + 0.5 * width, weight);
                return lerp(lerp(visibility.x, visibility.y, weight.x),
                            lerp(visibility.z, visibility.w, weight.x), weight.y);
            }

            float4 frag(v2f i) : SV_Target
            {
                uint data = (uint)round(i.faceData * 8.0);
                uint axis = data & 3u;
                bool face = (data & 4u) != 0u;
                int3 offset = axis == 0u ? int3(1,0,0) : axis == 1u ? int3(0,1,0) : int3(0,0,1);
                float3 p = i.inter;
                int3 pos = (int3)floor(p);
                if (axis == 0u) pos.x = (int)round(p.x);
                else if (axis == 1u) pos.y = (int)round(p.y);
                else pos.z = (int)round(p.z);
                int3 outsideVoxel = face ? pos - offset : pos;
                int3 insideVoxel = face ? pos : pos - offset;
                // faceData's face bit is opposite to the optimizer's side order.
                uint side = axis * 2u + (face ? 1u : 0u);
                // 1) Camera side: any full block hides the face.
                uint outsideBlock = convertVine(block(outsideVoxel), side, true);
                [branch] if (outsideBlock >= _AirLimit + 19u) discard;
                // 2) Other side. Nothing to draw: air in front and air behind, or the same transparent block
                //    (id _AirLimit) on both sides. Discarded before any texture coordinate work.
                uint insideBlock = convertVine(block(insideVoxel), side, false);
                bool outsideAir = outsideBlock < _AirLimit;
                [branch] if (outsideAir ? insideBlock < _AirLimit : (outsideBlock == _AirLimit && insideBlock == _AirLimit)) discard;

                float2 faceUV = offset.x ? p.zy : offset.y ? p.xz : p.xy;
                float2 faceDx = ddx(faceUV);
                float2 faceDy = ddy(faceUV);
                float2 uv = frac(faceUV);
                uint atlasFace = axis == 0u ? (face ? 0u : 1u) : axis == 1u ? (face ? 2u : 3u) : (face ? 4u : 5u);
                // log2 of the footprint without the two square roots: 0.5 * log2(squared length * 32^2)
                float footprint2 = max(dot(faceDx, faceDx), dot(faceDy, faceDy)) * 1024.0;
                float mipLevel = clamp(0.5 * log2(max(footprint2, 1.0)), 0.0, 5.0);
                // 3) One surface: the camera-side block when it is not air (glass, leaves, vines), else the other side.
                //    Inputs are selected first, so there is a single SampleSurface (HLSL ?: would evaluate both calls).
                fixed4 c = SampleSurface(outsideAir ? insideBlock : outsideBlock,
                                         outsideAir ? insideVoxel : outsideVoxel,
                                         uv, outsideAir ? atlasFace : atlasFace ^ 1u, mipLevel);
                // 4) A transparent texel of the camera-side block shows the block behind it.
                [branch] if (!outsideAir && c.a < 0.25)
                {
                    if (insideBlock < _AirLimit) discard;
                    c = SampleSurface(insideBlock, insideVoxel, uv, atlasFace, mipLevel);
                }
                clip(c.a - 0.25);
                // Baked AO: one read of the voxel on the open side of the face, then a bilinear blend of
                // the 4 side bits of this face axis (texel space: x, row = 511 - z, layer = y).
                half ao = 0;
                if (outsideVoxel.y >= 0 && outsideVoxel.y < 128)
                {
                    float3 fw = axis == 0u ? float3(face ? 1 : 0, uv.y, uv.x)
                              : axis == 1u ? float3(uv.x, face ? 1 : 0, uv.y)
                              : float3(uv.x, uv.y, face ? 1 : 0);
                    float3 ft = float3(fw.x, 1 - fw.z, fw.y);
                    uint bits = _AOTex.Load(int4(outsideVoxel.x & 511, 511 - (outsideVoxel.z & 511), outsideVoxel.y, 0));
                    ao = BakedAO(bits, axis, ft);
                }

                if (abs(c.a - 0.5) < 0.01) c.rgb = saturate(BiomeTint(i.inter) * c.g + float3(c.r, 0, c.b));
                c *= i.light;
                // Lighting math in half precision (FP16 on Quest); shadow map depths stay float.
                half shadow;
                if(i.light.a==0) shadow = 0.1;
                else
                {
                    shadow = i.shadow.x<0||i.shadow.x>1||i.shadow.y<0||i.shadow.y>1||i.shadow.z<0.05||i.shadow.z>0.95;
                    if(!shadow) shadow = SampleNearShadow(i.shadow, i.shadowSlope);
                    else
                    {
                        i.shadow-=_ShadowLodOffset.xyz;
                        i.shadow.z-=0.0004;
                        i.shadow.xy=(i.shadow.xy-0.5)/10+0.5;
                        shadow = i.shadow.x<0||i.shadow.x>1||i.shadow.y<0||i.shadow.y>1||i.shadow.z<0.05||i.shadow.z>0.95;
                        if(!shadow) shadow = 1-clamp(i.shadow.z-tex2Dlod(_ShadowMap1, float4(i.shadow.xy, 0, 0)).r,0,0.002)*450;
                    }
                }
                shadow = lerp(0.1,shadow,i.light.a);
                shadow *= 1 - sqrt(saturate(ao)) * AO_STRENGTH;

                half3 litColor = c.rgb * (shadow * WORLD_BRIGHTNESS);
                // fog = (distance / 270)^4: the interpolated value is the square, squared once more here
                half fogAmount = saturate(i.fog.a);
                return half4(lerp(litColor, i.fog.rgb, fogAmount * fogAmount), 1.0);
            }

            ENDCG
        }
    }
}
