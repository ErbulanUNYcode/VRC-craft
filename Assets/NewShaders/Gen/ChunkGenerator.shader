Shader "VRC_MINE/Gen/ChunkGenerator"
{
    Properties
    {
        _Data ("Data", 2D) = "black" {}
        _StructureAtlas ("Structure Atlas", 2D) = "black" {}
        _ChunkPosX ("ChunkPosX", Int) = 0
        _ChunkPosY ("ChunkPosY", Int) = 0
        _Seed ("Seed", Int) = 0
        _CavesOffset ("CavesOffset", Vector) = (0,0,0,0)
        _Ore1Offset ("Ore1Offset", Vector) = (0,0,0,0)
        _Ore2Offset ("Ore2Offset", Vector) = (0,0,0,0)
        _Ore3Offset ("Ore3Offset", Vector) = (0,0,0,0)
        _DirtOffset ("DirtOffset", Vector) = (0,0,0,0)
        _GravelOffset ("GravelOffset", Vector) = (0,0,0,0)
        _GraniteOffset ("GraniteOffset", Vector) = (0,0,0,0)
        _AndesiteOffset ("AndesiteOffset", Vector) = (0,0,0,0)
        _DioriteOffset ("DioriteOffset", Vector) = (0,0,0,0)
    }
    
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        
        Pass
        {
            HLSLPROGRAM
            
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            
            #include "UnityCG.cginc"
            #include "UnityCustomRenderTexture.cginc"


            struct StructureFragmentData
            {
                float4 vertex : SV_POSITION;
                float3 globalTexcoord : TEXCOORD0;
                nointerpolation uint primitiveID : TEXCOORD1;
                nointerpolation uint4 structureMetadata : TEXCOORD2;
                nointerpolation int4 structureRaster : TEXCOORD3;
                nointerpolation int3 structureInfo : TEXCOORD4;
                nointerpolation int2 structureRootWorld : TEXCOORD5;
                nointerpolation uint structureVariantHash : TEXCOORD6;
                nointerpolation uint structureGenerationFlags : TEXCOORD7;
            };

            Texture2D<uint4> _Data;
            Texture2D<uint4> _StructureAtlas;
            int _ChunkPosX;
            int _ChunkPosY;
            int _Seed;
            float4 _CavesOffset;
            float4 _Ore1Offset;
            float4 _Ore2Offset;
            float4 _Ore3Offset;
            float4 _DirtOffset;
            float4 _GravelOffset;
            float4 _GraniteOffset;
            float4 _AndesiteOffset;
            float4 _DioriteOffset;
            /*
                Ocean
                Tundra
                SnowForest
                SnowTaiga
                SnowPlain
                Taiga
                DarkForest
                Swamp
                DenseForest
                Plain
                Forest
                BrichForest
                SakuraForest
                Desert
                Savanna
                Jungle
                Wasteland
            */
            static const int _BiomeGeology[3][17][7] =
            {
                {
                    {198,198,191,190,190,190,190}, // Ocean
                    {198,198,191,190,190,190,190}, // Tundra

                    {192,191,191,190,190,190,190}, // SnowForest
                    {192,191,191,190,190,190,190}, // SnowTaiga
                    {192,191,191,190,190,190,190}, // SnowPlain
                    {192,191,191,190,190,190,190}, // Taiga
                    {192,191,191,190,190,190,190}, // DarkForest
                    {192,191,191,190,190,190,190}, // Swamp
                    {192,191,191,190,190,190,190}, // DenseForest
                    {192,191,191,190,190,190,190}, // Plain
                    {192,191,191,190,190,190,190}, // Forest
                    {192,191,191,190,190,190,190}, // BirchForest
                    {192,191,191,190,190,190,190}, // SakuraForest

                    {200,200,200,201,201,190,190}, // Desert

                    {192,191,191,190,190,190,190}, // Savanna
                    {192,191,191,190,190,190,190}, // Jungle

                    {202,202,203,203,190,190,190}  // Wasteland
                },

                {
                    {198,198,198,191,190,190,190}, // Ocean
                    {198,198,198,191,190,190,190}, // Tundra

                    {192,191,191,191,190,190,190}, // SnowForest
                    {192,191,191,191,190,190,190}, // SnowTaiga
                    {192,191,191,191,190,190,190}, // SnowPlain
                    {192,191,191,191,190,190,190}, // Taiga
                    {192,191,191,191,190,190,190}, // DarkForest
                    {192,191,191,191,190,190,190}, // Swamp
                    {192,191,191,191,190,190,190}, // DenseForest
                    {192,191,191,191,190,190,190}, // Plain
                    {192,191,191,191,190,190,190}, // Forest
                    {192,191,191,191,190,190,190}, // BirchForest
                    {192,191,191,191,190,190,190}, // SakuraForest

                    {200,200,200,200,201,201,190}, // Desert

                    {192,191,191,191,190,190,190}, // Savanna
                    {192,191,191,191,190,190,190}, // Jungle

                    {202,202,202,203,203,190,190}  // Wasteland
                },

                {
                    {198,198,198,198,190,190,190}, // Ocean
                    {198,198,198,198,190,190,190}, // Tundra

                    {192,191,191,191,191,190,190}, // SnowForest
                    {192,191,191,191,191,190,190}, // SnowTaiga
                    {192,191,191,191,191,190,190}, // SnowPlain
                    {192,191,191,191,191,190,190}, // Taiga
                    {192,191,191,191,191,190,190}, // DarkForest
                    {192,191,191,191,191,190,190}, // Swamp
                    {192,191,191,191,191,190,190}, // DenseForest
                    {192,191,191,191,191,190,190}, // Plain
                    {192,191,191,191,191,190,190}, // Forest
                    {192,191,191,191,191,190,190}, // BirchForest
                    {192,191,191,191,191,190,190}, // SakuraForest

                    {200,200,200,200,200,201,201}, // Desert

                    {192,191,191,191,191,190,190}, // Savanna
                    {192,191,191,191,191,190,190}, // Jungle

                    {202,202,202,202,203,203,190}  // Wasteland
                }
            };
            //3 depth
            //5 blocks
            static const int _ClayGeology[3][5] = 
            {
                {199,199,191,190,190},
                {199,199,199,190,190},
                {199,199,199,191,190}
            };
            //3 biome types
            //2 types
            //3 depth
            //5 blocks
            static const int _ShoreGeology[3][2][3][5] =//
            {
                {//Ocean
                    {//type 1
                        {191,191,190,190,190},
                        {191,191,191,190,190},
                        {191,191,191,191,190}
                    },
                    {//type 2
                        {200,200,201,201,190},
                        {200,200,200,201,190},
                        {200,200,200,201,201}
                    }
                },
                {//Snow
                    {//type 1
                        {192,191,191,190,190},
                        {192,191,191,191,190},
                        {192,191,191,191,191}
                    },
                    {//type 2
                        {192,200,200,201,190},
                        {192,200,200,201,201},
                        {192,200,200,200,201}
                    }
                },
                {//Simple
                    {//type 1
                        {192,191,191,190,190},
                        {192,191,191,191,190},
                        {192,191,191,191,191}
                    },
                    {//type 2
                        {200,200,201,201,190},
                        {200,200,200,201,190},
                        {200,200,200,201,201}
                    }
                }
            };

            float hash31(int3 p)
            {
                int n = p.x * 374761393 + p.y * 668265263 + p.z * 1446658333;
                n = (n ^ (n >> 13)) * 1274126177;
                return frac(n * 0.00000000023283064365386963); // 1/2^32
            }
            
            float lerp1(float a, float b, float t){return a + t * (b - a);}
            
            float fade(float t){return t * t * (3.0 - 2.0 * t);}
            
            float noise3D(float3 p)
            {
                int3 i = (int3)floor(p);
                float3 f = frac(p);

                float3 u = float3(fade(f.x), fade(f.y), fade(f.z));

                float4 h4 = lerp(
                    float4(
                        hash31(i),
                        hash31(i + int3(1, 0, 0)),
                        hash31(i + int3(0, 1, 0)),
                        hash31(i + int3(1, 1, 0))
                    ),
                    float4(
                        hash31(i + int3(0, 0, 1)),
                        hash31(i + int3(1, 0, 1)),
                        hash31(i + int3(0, 1, 1)),
                        hash31(i + int3(1, 1, 1))
                    ),
                    u.z
                );

                float2 h2 = lerp(h4.xy, h4.zw, u.y);

                return lerp(h2.x, h2.y, u.x);
            }
            
            float noise3D_opt(float3 p, float act)
            {
                act = act * 0.5 + 0.5;

                int3 i = (int3)floor(p);
                float3 f = frac(p);

                float4 h0 = float4(
                    hash31(i),
                    hash31(i + int3(1, 0, 0)),
                    hash31(i + int3(0, 1, 0)),
                    hash31(i + int3(1, 1, 0))
                );

                float4 h1 = float4(
                    hash31(i + int3(0, 0, 1)),
                    hash31(i + int3(1, 0, 1)),
                    hash31(i + int3(0, 1, 1)),
                    hash31(i + int3(1, 1, 1))
                );

                if (h0.x < act && h0.y < act && h0.z < act && h0.w < act &&
                    h1.x < act && h1.y < act && h1.z < act && h1.w < act)
                    return 0;

                float3 u = float3(fade(f.x), fade(f.y), fade(f.z));

                float4 h4 = lerp(h0, h1, u.z);
                float2 h2 = lerp(h4.xy, h4.zw, u.y);

                return lerp(h2.x, h2.y, u.x) * 0.5 + 0.5;
            }

            bool fbm3D(float3 p)
            {
                float value = noise3D_opt(p, 0.75);

                if (value == 0) return false;

                float v = noise3D_opt(p * 2, 2.5 - value * 2.0) * 0.5;

                if (v == 0) return false;
                value += v;

                value += noise3D_opt(p * 4, 6.0 - value * 4.0) * 0.25;

                return value > 1.5;
            }
            
            float fbmCave(float3 p)
            {
                float value = 0;
                
                value += noise3D(p) * 0.5;
                value += noise3D(p * 2.0) * 0.25;
                
                return value / 0.75;
            }
            
            uint hash2DSeeded(int2 p, uint seed)
            {
                uint h = asuint(p.x);
                h ^= asuint(p.y) * 0x9E3779B1u;
                h ^= seed * 0x85EBCA77u;

                h ^= h >> 16;
                h *= 0x7FEB355Bu;
                h ^= h >> 15;
                h *= 0x846CA687u;
                h ^= h >> 16;

                return h;
            }

            uint hash2D(int2 p)
            {
                return hash2DSeeded(p, asuint(_Seed));
            }

            static const uint ProtectedZoneStart = 457u;
            static const uint TerrainZone = 709u;
            static const uint LastProtectedZone = 708u;

            float hash21(int2 p)
            {
                uint h = hash2D(p);

                return h * 0.00000000023283064365386963;
            }

            uint hash1D(int p)
            {
                uint h = asuint(p) ^ asuint(_Seed);
                h *= 0x9E3779B9u;
                h ^= h >> 16;
                return h;
            }
            
            float noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                
                float2 u = float2(fade(f.x), fade(f.y));
                
                float x1 = lerp1(a, b, u.x);
                float x2 = lerp1(c, d, u.x);
                
                return lerp1(x1, x2, u.y);
            }

            float fbm2D(float2 p,int o)
            {
                float value = 0;
                for(int i = 0; i < o; i++)
                {
                    value+=noise2D((p+o*4096)*(1<<i))/(1<<(i+1));
                }

                return value/(1.0-1.0/(1<<o));
            }

            uint4 ReadStructureAtlas(int2 position)
            {
                return _StructureAtlas.Load(int3(position, 0));
            }

            // Возвращает сгенерированное байтовое значение в мировой точке.
            // Ноль означает воздух.
            int GenerateTerrainValue(int3 pos, bool surfaceOnly)
            {
                uint4 h = _Data.Load(int3(pos.xz - int2(_ChunkPosX, _ChunkPosY) + 8, 0));

                bool m = h.x>>7;
                h.x&=127;
                
                int b = h.y&31;
                if(!surfaceOnly && h.x<pos.y)
                {
                    if(pos.y==39&&b>0&&b<5) return 186;//ice
                    return 0;//air
                }

                float3 cavePos = pos+_CavesOffset;
                cavePos.y*=1.5;
                float cave1 = (fbmCave(cavePos/40)-0.5)*30;
                cavePos+=220;
                float cave2 = (fbmCave(cavePos/40)-0.5)*30;
                bool cave = cave1<1&&cave1>-1&&cave2<1&&cave2>-1;

                uint delay = h.x-pos.y;

                if(cave&&(h.x>42||(h.x<43&&delay>5))) return 0;

                int per = fbm2D(pos.xz*0.07,3)*3;
                int result=0;
                if(m)
                {
                    if(delay<per-1)
                        m=false;
                    else
                        result = 190;
                }
                if(m)
                {
                    if(b>15 && delay<7) result = (hash1D(pos.y)%7)+204;
                }
                else if(h.y>>7&&h.x<39)
                {
                    result = delay<5?_ClayGeology[per][delay]:190;
                }
                else if(h.y>>5&1)
                {
                    int Btype = b;
                    Btype = h.x<39?0:Btype<5?1:2;
                    result = delay<5?_ShoreGeology[Btype][h.y>>6&1][per][delay]:190;
                }
                else
                {
                    if(h.x<39&&delay==0)delay++;
                    result = delay<7?_BiomeGeology[per][min(h.y,16)][delay]:190;
                }

                if(result==190)
                {
                    float sp =hash31(pos+_Ore1Offset);
                    if(pos.y==h.x-1||sp>0.9)
                    if((hash31((pos>>2)+_Ore3Offset)>0.98||hash31(((pos+2)>>2)+_Ore2Offset)>0.99)&&sp>0.25) result=193;//coal ore
                    else if(h.x-3<pos.y||hash21(pos.xz>>1)>0.3)
                    {
                        float sp1 = hash31((pos>>1)+_Ore2Offset);
                        float sp2 = hash31(((pos+1)>>1)+_Ore3Offset);
                        if((sp1>0.995||sp2>0.995)&&sp>0.2) result=194;//iron ore
                        else if(pos.y<15&&(sp1>0.993||sp2>0.993)&&sp>0.5) result=195;//gold ore
                        else if(pos.y<15&&(sp1>0.98||sp2>0.98)&&sp>0.5) result=196;//diamond ore
                    }
                }

                if(result==190)
                {
                    float3 pp = 0.1*float3(pos);
                    if(fbm3D(pp+_DirtOffset)) result=191;//dirt
                    else if(fbm3D(pp+_GravelOffset)) result=198;//gravel
                    else if(fbm3D(pp+_GraniteOffset)) result=232;//granite
                    else if(fbm3D(pp+_DioriteOffset)) result=233;//diorite
                    else if(fbm3D(pp+_AndesiteOffset)) result=234;//andesite
                }

                if (delay == 0 && b > 1 &&
                    (result == 191 || (m && result == 190 && hash21(pos.xz + int2(137, 293)) < 0.10)))
                    result = 192;

                return result;
            }

            uint GenerateStructure(StructureFragmentData i, int2 outputPixel, uint zoneIndex)
            {
                int localX = i.structureRaster.z + outputPixel.x - i.structureRaster.x;
                int grownY = i.structureRaster.w + outputPixel.y - i.structureRaster.y;
                int atlasY = grownY;
                int stretchStart = (i.structureGenerationFlags & 4u) != 0u ? 2 : 1;
                if (i.structureInfo.z > 0 && grownY > stretchStart)
                    atlasY = grownY <= i.structureInfo.z + stretchStart
                        ? stretchStart
                        : grownY - i.structureInfo.z;

                int structureWidth = abs(i.structureInfo.y);
                int sourceX = i.structureInfo.y < 0 ? structureWidth - 1 - localX : localX;
                bool mirrorZ = i.structureInfo.x < 0;
                int sourceLayer = mirrorZ ? ~i.structureInfo.x : i.structureInfo.x;
                int atlasX = (int)i.structureMetadata.r + sourceLayer * structureWidth + sourceX;
                uint4 structurePixel = ReadStructureAtlas(int2(
                    atlasX,
                    (int)i.structureMetadata.g + atlasY
                ));

                if ((structurePixel.r | structurePixel.g | structurePixel.b | structurePixel.a) == 0u)
                    discard;

                uint settings = structurePixel.a;
                bool protectedPixel = (settings & 16u) != 0u;
                bool mandatoryPixel = (settings & 32u) != 0u;
                bool optionalPass = zoneIndex < ProtectedZoneStart;
                bool protectedPass = zoneIndex >= ProtectedZoneStart && zoneIndex <= LastProtectedZone;
                bool mandatoryPass = zoneIndex > LastProtectedZone;
                if ((optionalPass && (protectedPixel || mandatoryPixel)) ||
                    (protectedPass && (!protectedPixel || mandatoryPixel)) ||
                    (mandatoryPass && !mandatoryPixel))
                    discard;

                int3 worldPosition = int3(
                    _ChunkPosX + (outputPixel.x & 15),
                    outputPixel.y,
                    _ChunkPosY + (outputPixel.x >> 4)
                );
                uint appearanceHash = (settings & 4u) != 0u
                    ? hash2D(worldPosition.xz + int2(atlasX * 131, atlasY * 197)) ^
                        (asuint(worldPosition.y) * 0x9E3779B9u)
                    : hash2DSeeded(int2(worldPosition.y, 0), i.structureVariantHash ^ 0x9E3779B9u);
                if ((appearanceHash & 3u) > (settings & 3u))
                    discard;

                uint variantSeed = asuint(_Seed);
                if ((settings & 64u) != 0u) variantSeed ^= 0x5BD1E995u;
                uint mode = ((settings >> 3u) & 1u) | ((settings >> 6u) & 2u);
                if (mode == 1u || mode == 2u)
                    variantSeed ^= asuint(worldPosition.y) * 0x85EBCA6Bu;
                int2 variantPosition = mode < 2u
                    ? worldPosition.xz + int2(atlasX * 269, 0)
                    : i.structureRootWorld;
                uint variantHash = mode == 3u
                    ? i.structureVariantHash >> ((settings & 64u) != 0u ? 2u : 0u)
                    : hash2DSeeded(variantPosition, variantSeed);
                uint variantCount = structurePixel.b == 255u ? 2u : 3u;
                uint variant = variantHash % variantCount;
                uint block = variant == 0u ? structurePixel.r :
                    (variant == 1u ? structurePixel.g : structurePixel.b);
                if (block == 0u) discard;
                if ((block >= 245u && block <= 246u && i.structureInfo.y < 0) ||
                    (block >= 247u && block <= 248u && mirrorZ))
                    block = 245u + ((block - 245u) ^ 1u);

                return block;
            }

            uint GenerateTerrain(int2 uv)
            {
                int3 pos = int3((uv.x&15)+(_ChunkPosX), uv.y, (uv.x>>4)+(_ChunkPosY));
                if (uv.y >= 128)
                {
                    uint4 terrainData = _Data.Load(int3(int2(uv.x & 15, uv.x >> 4) + 8, 0));
                    return uv.y == 128 ? (terrainData.r & 127u) : (terrainData.g & 31u);
                }
                if(pos.y<3&&pos.y<hash21(pos.xz)*3) return 189;//bedrock

                int result = GenerateTerrainValue(pos, false);
                if(result==0) discard;
                return (uint)result;
            }

            float DistributionGradient(int2 cell, float2 offset, uint seed)
            {
                uint hash = hash2DSeeded(cell, seed);
                return dot(offset, float2((hash & 1u) != 0u ? 1.0 : -1.0,
                                          (hash & 2u) != 0u ? 1.0 : -1.0));
            }

            float DistributionPerlin(float2 p, uint seed)
            {
                int2 cell = (int2)floor(p);
                float2 f = frac(p);
                float2 t = f * f * (3.0 - 2.0 * f);
                float bottom = lerp(DistributionGradient(cell, f, seed),
                    DistributionGradient(cell + int2(1, 0), f - float2(1, 0), seed), t.x);
                float top = lerp(DistributionGradient(cell + int2(0, 1), f - float2(0, 1), seed),
                    DistributionGradient(cell + int2(1, 1), f - 1.0, seed), t.x);
                return lerp(bottom, top, t.y);
            }

            bool PassesStructureDistribution(int2 rootWorld, uint4 metadata, uint4 distribution)
            {
                uint seed = asuint(_Seed) + (metadata.r | (metadata.g << 8u));
                float2 p = rootWorld / lerp(32.0, 64.0, distribution.g / 255.0); // twice as wide as before (16..32)
                float value = saturate(0.5 + (4.0 * DistributionPerlin(p, seed)
                    + 2.0 * DistributionPerlin(p * 2.0, seed)
                    + DistributionPerlin(p * 4.0, seed)) / 14.0);
                float lower = (distribution.r & 15u) / 15.0;
                float upper = (distribution.r >> 4u) / 15.0;
                float chance = lower < upper ? smoothstep(lower, upper, value) : step(lower, value);
                uint roll = hash2DSeeded(rootWorld, seed ^ 0xA511E9B3u) & 0xFFFFFFu;
                return roll / 16777216.0 < chance;
            }

            StructureFragmentData vert(appdata_customrendertexture v)
            {
                v2f_customrendertexture baseZone = CustomRenderTextureVertexShader(v);
                StructureFragmentData zone = (StructureFragmentData)0;
                zone.vertex = baseZone.vertex;
                zone.globalTexcoord = baseZone.globalTexcoord;
                zone.primitiveID = baseZone.primitiveID;
                if (zone.primitiveID == 0u || zone.primitiveID == TerrainZone)
                    return zone;

                uint batchZoneIndex = (v.vertexID / 6u) % kCustomTextureBatchSize;
                int3 zoneData = (int3)CustomRenderTextureCenters[batchZoneIndex].xyz;
                int2 zoneWorldPosition = int2(_ChunkPosX, _ChunkPosY) + zoneData.xy;
                uint zoneHash = hash2D(zoneWorldPosition);
                zoneData.xy += int2(zoneHash & 3u, (zoneHash >> 2u) & 3u);
                if (zoneData.y + zoneData.z < 0 || zoneData.y + zoneData.z > 15)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                uint4 terrainData = _Data.Load(int3(zoneData.xy + 8, 0));
                uint biome = terrainData.g & 31u;
                uint4 structureMetadata = ReadStructureAtlas(int2((zoneHash >> 4u) & 255u, biome));
                if (structureMetadata.y == 0u)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }
                bool allowMirroring = (structureMetadata.b & 64u) != 0u;
                bool mirrorX = allowMirroring && (zoneHash & (1u << 24)) != 0u;
                bool mirrorZ = allowMirroring && (zoneHash & (1u << 25)) != 0u;
                int2 positive = (int2)(structureMetadata.ba & 7u) + 1;
                int2 negative = (int2)((structureMetadata.ba >> 3u) & 7u) + 1;
                int sourceLayer = mirrorZ ? -zoneData.z : zoneData.z;
                if (sourceLayer < -negative.y || sourceLayer > positive.y ||
                    zoneData.x + (mirrorX ? negative.x : positive.x) < 0 ||
                    zoneData.x - (mirrorX ? positive.x : negative.x) > 15)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                uint height = terrainData.r & 127u;
                uint atlasWidth, atlasHeight;
                _StructureAtlas.GetDimensions(atlasWidth, atlasHeight);
                uint4 footer = ReadStructureAtlas(int2(0, (int)atlasHeight - 1));
                if (footer.b != 5u || biome >= footer.a)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                uint4 distribution = ReadStructureAtlas(int2(
                    (zoneHash >> 4u) & 255u, atlasHeight - 1u - footer.a + biome));
                int waterDepth = 39 - (int)height;
                bool growsInWater = (distribution.b & 2u) != 0u ||
                    (waterDepth == 1 && (distribution.b & 1u) != 0u);
                int2 rootWorld = int2(_ChunkPosX, _ChunkPosY) + zoneData.xy;
                if (height == 0u || (waterDepth > 0 && !growsInWater) ||
                    !PassesStructureDistribution(rootWorld, structureMetadata, distribution))
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                int bottom = (int)height - ((distribution.b & 4u) != 0u ? 1 : 0);
                int rootBlock = GenerateTerrainValue(int3(rootWorld.x, (int)height, rootWorld.y), true);
                bool validGround = waterDepth == 1 ? rootBlock == 191
                    : waterDepth > 1 ? rootBlock != 0
                    : rootBlock == 191 || rootBlock == 192;
                if (!validGround)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                uint variableHeight = (distribution.a >> 5u) | ((structureMetadata.b & 128u) >> 4u);
                int growth = (int)((zoneHash >> 20u) % (variableHeight + 1u));
                int top = min(bottom + (int)(distribution.a & 31u) + 3 + growth, 128);
                int clippedBottom = max(bottom, 0);
                if (top <= clippedBottom)
                {
                    zone.vertex.xy = float2(1000.0, 1000.0);
                    return zone;
                }

                int left = zoneData.x - (mirrorX ? positive.x : negative.x);
                int width = negative.x + 1 + positive.x;
                int clippedLeft = max(left, 0);
                int clippedRight = min(left + width, 16);
                int outputLeft = (zoneData.y + zoneData.z) * 16 + clippedLeft;
                zone.structureMetadata = structureMetadata;
                zone.structureRootWorld = rootWorld;
                zone.structureVariantHash = hash2D(rootWorld);
                zone.structureGenerationFlags = distribution.b;
                zone.structureRaster = int4(outputLeft, clippedBottom, clippedLeft - left, clippedBottom - bottom);
                int atlasLayer = sourceLayer + negative.y;
                zone.structureInfo = int3(mirrorZ ? ~atlasLayer : atlasLayer, mirrorX ? -width : width, growth);

                float2 rectSize = float2(clippedRight - clippedLeft, top - clippedBottom);
                float2 pixelCenter = float2(outputLeft, clippedBottom) + rectSize * 0.5;
                float2 textureSize = float2(_CustomRenderTextureWidth, _CustomRenderTextureHeight);
                pixelCenter.y = textureSize.y - pixelCenter.y;
                float2 originalCenter = CustomRenderTextureCenters[batchZoneIndex].xy * (2.0 / textureSize) - 1.0;
                float2 targetCenter = pixelCenter * (2.0 / textureSize) - 1.0;
                #if !UNITY_UV_STARTS_AT_TOP
                    originalCenter.y = -originalCenter.y;
                    targetCenter.y = -targetCenter.y;
                #endif
                zone.vertex.xy = targetCenter + (zone.vertex.xy - originalCenter) *
                    (rectSize / CustomRenderTextureSizesAndRotations[batchZoneIndex].xy);
                zone.globalTexcoord.xy = zone.vertex.xy * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    zone.globalTexcoord.y = 1.0 - zone.globalTexcoord.y;
                #endif
                return zone;
            }

            uint frag(StructureFragmentData i) : SV_Target
            {
                if (i.primitiveID == 0u) return 0u;
                int2 pixel = (int2)(i.globalTexcoord.xy *
                    float2(_CustomRenderTextureWidth, _CustomRenderTextureHeight));
                if (i.primitiveID == TerrainZone) return GenerateTerrain(pixel);
                return GenerateStructure(i, pixel, i.primitiveID);
            }

            ENDHLSL
        }
    }
}
