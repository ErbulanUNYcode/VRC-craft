Shader "VRC_MINE/Gen/VoxelWorld"
{
    Properties
    {
        [IntRange] _OffsetX ("Offset X", Range(0, 31)) = 1
        [IntRange] _OffsetY ("Offset Y", Range(0, 31)) = 1
        [Toggle] _GenChunk ("Generate Chunk", Float) = 1
        _AirLimit ("First Non-Air Block ID", Int) = 1
        _WorldGeneratorTexture ("World Generator Texture", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Pass
        {
            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "UnityCustomRenderTexture.cginc"

            struct VoxelWorldV2F
            {
                float4 vertex : SV_POSITION;
                float3 localTexcoord : TEXCOORD0;
                float3 globalTexcoord : TEXCOORD1;
                nointerpolation uint primitiveID : TEXCOORD2;
            };

            int _OffsetX;
            int _OffsetY;
            int _GenChunk;
            uint _AirLimit;
            int _ZonesCount;
            float4 _ClearChunks[4];
            int _ClearChunksCount;
            float _BlockX[64];
            float _BlockZ[64];
            float _BlockId[64];
            Texture2D<uint> _WorldGeneratorTexture;

            int2 VineFront(uint direction)
            {
                return direction < 2u
                    ? int2(direction == 0u ? -1 : 1, 0)
                    : int2(0, direction == 2u ? -1 : 1);
            }

            bool VineFrontIsOpen(int2 column, int height, uint direction)
            {
                column += VineFront(direction);
                if (any(column < 0) || any(column > 15)) return true;
                return _WorldGeneratorTexture.Load(int3(column.x + column.y * 16, height, 0)) < _AirLimit;
            }

            int WrapChunk(int value)
            {
                return value & 31;
            }

            VoxelWorldV2F vert(appdata_customrendertexture v)
            {
                v2f_customrendertexture base = CustomRenderTextureVertexShader(v);
                VoxelWorldV2F o;
                o.vertex = base.vertex;
                o.localTexcoord = base.localTexcoord;
                o.globalTexcoord = base.globalTexcoord;
                o.primitiveID = base.primitiveID;

                if (o.primitiveID >= (uint)_ZonesCount)
                {
                    o.vertex.xy = float2(0.0, 0.0);
                    return o;
                }

                // The horizontal chunk plane is represented by texture X/Y.
                uint clearCount = (uint)_ClearChunksCount;
                if (o.primitiveID < clearCount)
                {
                    float4 region = _ClearChunks[o.primitiveID];
                    float2 chunkClipSize = 32.0 / float2(
                        _CustomRenderTextureWidth, _CustomRenderTextureHeight);
                    float2 origin = float2(-1.0, -1.0);
                    #if !UNITY_UV_STARTS_AT_TOP
                        origin.y = 1.0;
                        chunkClipSize.y = -chunkClipSize.y;
                    #endif
                    o.vertex.xy = origin + (o.vertex.xy - origin) * region.zw
                        + region.xy * chunkClipSize;
                }
                else if (o.primitiveID == clearCount && _GenChunk != 0)
                {
                    float2 textureSize = float2(
                        _CustomRenderTextureWidth,
                        _CustomRenderTextureHeight
                    );
                    float2 pixelOffset = float2(WrapChunk(_OffsetX), WrapChunk(_OffsetY)) * 16.0;
                    float2 clipOffset = pixelOffset * (2.0 / textureSize);
                    #if !UNITY_UV_STARTS_AT_TOP
                        clipOffset.y = -clipOffset.y;
                    #endif
                    o.vertex.xy += clipOffset;

                    // Rebuild UV from the final vertex position, as in the working
                    // world-generator shader. This keeps UV synchronized with the
                    // actually moved update zone.
                    o.globalTexcoord.xy = o.vertex.xy * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                        o.globalTexcoord.y = 1.0 - o.globalTexcoord.y;
                    #endif
                }
				else if (o.primitiveID < (uint)_ZonesCount)
				{
					uint blockIndex = o.primitiveID;
					if (blockIndex < 64u)
					{
						int blockX = (int)round(_BlockX[blockIndex]);
						int blockZ = (int)round(_BlockZ[blockIndex]);
						float2 pixelOffset = float2(blockX & 511, blockZ & 511);
						float2 clipOffset = pixelOffset * (2.0 / float2(
							_CustomRenderTextureWidth,
							_CustomRenderTextureHeight
						));
						#if !UNITY_UV_STARTS_AT_TOP
							clipOffset.y = -clipOffset.y;
						#endif
						o.vertex.xy += clipOffset;
					}
				}

                return o;
            }

            uint frag(VoxelWorldV2F i) : SV_Target
            {
				if (i.primitiveID >= (uint)_ZonesCount)
					return 0u;

				uint clearCount = (uint)_ClearChunksCount;
				if (i.primitiveID < clearCount)
					return 0u;

				if (_GenChunk == 0 || i.primitiveID != clearCount)
				{
					uint blockIndex = i.primitiveID;
					return (uint)round(_BlockId[blockIndex]);
				}

				// The update zone represents one chunk: 16 x 16 x 130.
				int3 local = (int3)floor(saturate(i.localTexcoord) * float3(16.0, 16.0, 130.0));
				local = min(local, int3(15, 15, 129));

				// ChunkGenerator packs voxel and metadata rows into a 256 x 130 texture.
				// The zone Y axis maps to world Z in the opposite direction.
				int sourceColumnZ = 15 - local.y;

				int sourceX = local.x + (sourceColumnZ << 4);
				int sourceY = local.z;
				uint block = _WorldGeneratorTexture.Load(int3(sourceX, sourceY, 0));
				if (sourceY < 128)
				{
					if (block >= _AirLimit + 5u && block < _AirLimit + 12u)
					{
						uint biome = _WorldGeneratorTexture.Load(int3(sourceX, 129, 0));
						if (biome < 2u || biome > 4u) return block;

						for (int y = sourceY + 1; y <= min(sourceY + 10, 127); y++)
							if (_WorldGeneratorTexture.Load(int3(sourceX, y, 0)) >= _AirLimit) return block;

						return block + 7u;
					}

					if (block >= 245u && block <= 248u)
					{
						int2 column = int2(local.x, sourceColumnZ);
						uint direction = block - 245u;
						if (VineFrontIsOpen(column, sourceY, direction))
							return _AirLimit + 1u + direction;

						int2 front = VineFront(direction);
						int2 right = int2(front.y, -front.x);
						for (int side = 1; side >= -1; side -= 2)
						{
							int2 neighbor = column + right * side;
							if (any(neighbor < 0) || any(neighbor > 15)) continue;
							uint other = _WorldGeneratorTexture.Load(int3(neighbor.x + neighbor.y * 16, sourceY, 0));
							if (other >= _AirLimit && (other < 245u || other > 248u)) return other;
						}
						return 0u;
					}

					if (block < _AirLimit && sourceY >= 39)
					{
						for (int y = sourceY + 1; y <= min(sourceY + 5, 127); y++)
						{
							uint above = _WorldGeneratorTexture.Load(int3(sourceX, y, 0));
							if (above < _AirLimit) continue;
							if (above < 245u || above > 248u) break;

							int2 column = int2(local.x, sourceColumnZ);
							int2 worldColumn = int2(_OffsetX, _OffsetY) * 16 + column;
							uint hash = (uint)worldColumn.x * 0x9E3779B1u ^
								(uint)worldColumn.y * 0x85EBCA77u ^ (uint)y * 0xC2B2AE3Du;
							hash ^= hash >> 16u;
							int length = 2 + (int)(hash & 3u);
							uint direction = above - 245u;
							if (y - sourceY <= length && VineFrontIsOpen(column, y, direction))
								return _AirLimit + 1u + direction;
							break;
						}
						return block;
					}
				}
				if (block == 192u && sourceY < 128)
				{
					uint biome = _WorldGeneratorTexture.Load(int3(sourceX, 129, 0));
					if (biome >= 2u && biome <= 4u)
					{
						for (int y = sourceY + 1; y <= min(sourceY + 5, 127); y++)
							if (_WorldGeneratorTexture.Load(int3(sourceX, y, 0)) != 0u) return block;

						return 188u;
					}
				}

				if (block == 191u && sourceY < 128)
				{
					int surfaceY = (int)_WorldGeneratorTexture.Load(int3(sourceX, 128, 0));
					int depth = surfaceY - sourceY;
					if (depth >= 1 && depth <= 4)
					{
						if (_WorldGeneratorTexture.Load(int3(sourceX, sourceY + 1, 0)) != 0u) return block;
						uint biome = _WorldGeneratorTexture.Load(int3(sourceX, 129, 0));
						if (biome >= 2u && biome <= 4u)
						{
							for (int y = sourceY + 2; y <= min(sourceY + 5, 127); y++)
								if (_WorldGeneratorTexture.Load(int3(sourceX, y, 0)) != 0u) return 192u;

							return 188u;
						}

						for (int y = sourceY + 2; y <= surfaceY; y++)
						{
							uint above = _WorldGeneratorTexture.Load(int3(sourceX, y, 0));
							if (above != 0u && above != 192u) return block;
						}

						return 192u;
					}
				}
				return block;
            }

            ENDHLSL
        }
    }
}
