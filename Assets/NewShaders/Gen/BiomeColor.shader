Shader "Unlit/BiomeColor"
{
    Properties
    {
        _MainTex ("Terrain Data", 2D) = "black" {}
        _GrassColdDry ("Grass Cold Dry", Color) = (0.455,0.533,0.475,1)
        _GrassColdWet ("Grass Cold Wet", Color) = (0.247,0.549,0.333,1)
        _GrassHotDry ("Grass Hot Dry", Color) = (0.776,0.608,0.247,1)
        _GrassHotWet ("Grass Hot Wet", Color) = (0.310,0.682,0.286,1)
        _GrassForest ("Grass Forest Center", Color) = (0.235,0.565,0.255,1)
        _GrassSwamp ("Grass Swamp Center", Color) = (0.125,0.305,0.165,1)
        _GrassJungle ("Grass Jungle Center", Color) = (0.075,0.735,0.180,1)
        _ClimateNoise ("Climate Noise", Range(0, 0.5)) = 0.1
        [IntRange] _OffsetX ("Offset X", Range(0, 31)) = 1
        [IntRange] _OffsetY ("Offset Y", Range(0, 31)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "UnityCG.cginc"
            #include "UnityCustomRenderTexture.cginc"

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 localTexcoord : TEXCOORD0;
                float3 globalTexcoord : TEXCOORD1;
                nointerpolation uint primitiveID : TEXCOORD2;
            };

            Texture2D<uint4> _MainTex;
            float4 _GrassColdDry;
            float4 _GrassColdWet;
            float4 _GrassHotDry;
            float4 _GrassHotWet;
            float4 _GrassForest;
            float4 _GrassSwamp;
            float4 _GrassJungle;
            float _ClimateNoise;
            int _OffsetX;
            int _OffsetY;

            int WrapChunk(int value)
            {
                // 512 x 512 = 32 x 32 chunks, exactly like VoxelWorld.
                return value & 31;
            }

            v2f vert(appdata_customrendertexture v)
            {
                v2f_customrendertexture base = CustomRenderTextureVertexShader(v);
                v2f o;
                o.vertex = base.vertex;
                o.localTexcoord = base.localTexcoord;
                o.globalTexcoord = base.globalTexcoord;
                o.primitiveID = base.primitiveID;

                // The update zone is already a 16x16 chunk, exactly as in
                // VoxelWorld. Only translate its quad to the destination
                // chunk; do not rescale it a second time.
                float2 textureSize = float2(_CustomRenderTextureWidth, _CustomRenderTextureHeight);
                float2 pixelOffset = float2(WrapChunk(_OffsetX), WrapChunk(_OffsetY)) * 16.0;
                float2 clipOffset = pixelOffset * (2.0 / textureSize);
                #if !UNITY_UV_STARTS_AT_TOP
                    clipOffset.y = -clipOffset.y;
                #endif

                o.vertex.xy += clipOffset;

                o.globalTexcoord.xy = o.vertex.xy * 0.5 + 0.5;
                #if UNITY_UV_STARTS_AT_TOP
                    o.globalTexcoord.y = 1.0 - o.globalTexcoord.y;
                #endif

                return o;
            }

            float2 GrassHash(int2 p)
            {
                uint h = (uint)p.x * 0x9E3779B1u ^ (uint)p.y * 0x85EBCA77u;
                h ^= h >> 15u; h *= 0x846CA687u; h ^= h >> 16u;
                float a = h * 0.00000000023283064365386963 * 6.2831853; // 1 / 2^32
                return float2(cos(a), sin(a));
            }

            float Perlin(float2 p)
            {
                int2 i = (int2)floor(p);
                float2 f = frac(p);
                float2 t = f * f * (3.0 - 2.0 * f);
                float n00 = dot(GrassHash(i), f);
                float n10 = dot(GrassHash(i + int2(1, 0)), f - float2(1, 0));
                float n01 = dot(GrassHash(i + int2(0, 1)), f - float2(0, 1));
                float n11 = dot(GrassHash(i + int2(1, 1)), f - float2(1, 1));
                return lerp(lerp(n00, n10, t.x), lerp(n01, n11, t.x), t.y);
            }

            // Three equal-weight octaves (32 / 16 / 8 blocks).
            float ClimateNoise(float2 worldXZ)
            {
                float2 p = worldXZ * (1.0 / 32.0);
                return (Perlin(p)
                     + Perlin(p * 2.0 + 31.7)
                     + Perlin(p * 4.0 + 71.3)) * (1.0 / 3.0);
            }

            float4 frag(v2f i) : SV_Target
            {
                // Pixel inside this update zone. It covers one chunk, so the
                // x axis is local X and the y axis is local Z (flipped, see below).
                int2 pixel = (int2)floor(saturate(i.localTexcoord.xy) * 16.0);
                pixel = min(pixel, 15);

                // Same flip VoxelWorld applies when it reads the chunk:
                // its local Y maps to world Z in the opposite direction.
                int sourceZ = 15 - pixel.y;

                // Same packing order as ChunkGenerator: index = x + z * 16.
                int index = pixel.x + (sourceZ << 4);

                // Terrain generator renders the chunk with an 8 px margin.
                uint4 data = _MainTex.Load(int3((index & 15) + 8, (index >> 4) + 8, 0));

                // Blue contains the upper four bits of each climate value;
                // alpha contains two extra bits for each. Its upper nibble
                // remains reserved for future water turbidity.
                uint temperature6 = (((data.b >> 4) & 15u) << 2u) | (data.a & 3u);
                uint humidity6 = ((data.b & 15u) << 2u) | ((data.a >> 2) & 3u);
                float temperature = (float)temperature6 / 63.0;
                float humidity = (float)humidity6 / 63.0;

                // Soft per-block variation on top of the biome climate.
                float2 worldXZ = float2(_OffsetX * 16 + pixel.x, _OffsetY * 16 + sourceZ);
                temperature = saturate(temperature + ClimateNoise(worldXZ) * _ClimateNoise);
                humidity = saturate(humidity + ClimateNoise(worldXZ + 1000.0) * _ClimateNoise);

                // Four-corner colormap: temperature (cold/hot) x humidity (dry/wet).
                float3 color = lerp(
                    lerp(_GrassColdDry.rgb, _GrassColdWet.rgb, humidity),
                    lerp(_GrassHotDry.rgb, _GrassHotWet.rgb, humidity),
                    temperature);

                // Interior climate stages: keep the result driven only by
                // temperature and humidity, without requiring a biome ID.
                float forestWeight = smoothstep(0.38, 0.58, humidity) *
                    (1.0 - smoothstep(0.70, 0.92, humidity));
                float swampWeight = smoothstep(0.72, 0.94, humidity) *
                    (1.0 - smoothstep(0.38, 0.58, temperature));
                float jungleWeight = smoothstep(0.68, 0.86, temperature) *
                    smoothstep(0.76, 0.94, humidity);

                color = lerp(color, _GrassForest.rgb, forestWeight * 0.52);
                color = lerp(color, _GrassSwamp.rgb, swampWeight * 0.78);
                color = lerp(color, _GrassJungle.rgb, jungleWeight * 0.82);

                return float4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
