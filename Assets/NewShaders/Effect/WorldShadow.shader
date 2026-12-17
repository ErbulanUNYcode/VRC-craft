Shader "VRC_MINE/WorldShadow"
{
    Properties
    {
        _AirLimit ("First Non-Air Block ID", Int) = 1
        _MainTex ("Texture", 3D) = "white" {}
        _Optimizer ("Optimizer", 2D) = "white" {}
        _Atlas ("Block Atlas", 2DArray) = "" {}
    }

    // Everything that is not a voxel chunk: ordinary meshes, drawn by their own vertex positions.
    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Cull Off
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                noperspective float depth : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.depth = -mul(UNITY_MATRIX_MV, v.vertex).z/_ProjectionParams.z;
                return o;
            }

            float frag(v2f i) : SV_Target { return i.depth; }
            ENDCG
        }
    }

    // Alpha-tested meshes (RenderType TransparentCutout), for example avatars on lilToon cutout: the original
    // material's _MainTex and _Cutoff are visible to the replacement shader, so the cut-out holes stay holes.
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" }
        Cull Off
        ZWrite On
        ZTest LEqual
        Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Cutoff;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD1;
                noperspective float depth : TEXCOORD0;
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.depth = -mul(UNITY_MATRIX_MV, v.vertex).z/_ProjectionParams.z;
                return o;
            }
            float frag(v2f i) : SV_Target
            {
                // _Color is not used: a material without it would read 0 and lose its whole shadow
                clip(tex2D(_MainTex, i.uv).a - _Cutoff);
                return i.depth;
            }
            ENDCG
        }
    }
    // Voxel world chunks (RenderType WorldChunk): vertices are moved by the _Optimizer texture and faces are checked against the block texture.
    SubShader
    {
        Tags { "RenderType"="WorldChunk" }

        Cull Off
        ZWrite On
        ZTest LEqual
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            #include "../Optimization/SurfaceVisibility.cginc"
            #include "../Optimization/WorldVertexDecode.cginc"
            Texture3D<uint> _MainTex;
            UNITY_DECLARE_TEX2DARRAY(_Atlas);
            Texture2D<uint4> _Optimizer;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                noperspective float3 inter : TEXCOORD0;
                noperspective float depth : TEXCOORD1;
                nointerpolation fixed faceData : TEXCOORD2;
            };

            v2f vert(WorldVertexIn vin)
            {
                appdata v;
                DecodeWorldVertex(vin.packed, v.vertex, v.color, v.uv);
                v2f o = (v2f)0;
                if(v.color.y!=1||v.vertex.y>0)
                {
                    int2 ch = unity_ObjectToWorld._m03_m23;
                    ch>>=5;
                    ch&=15;
                    ch*=int2(32,12);
                    if(v.color.x==1)
                    {
                        uint4 t1 = _Optimizer.Load(int3(v.uv+ch,0));
                        ch.y+=192;
                        uint4 t2 = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t1.y==0&&t2.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        v.vertex.y-=(v.color.a%1)==0?0:32;
                        v.vertex.y+=v.color.a%1==0?min(t1.x,t2.x):max(t1.y,t2.y);
                        v.vertex.z=v.color.a>0.5?min(t1.z,t2.z):max(t1.w,t2.w);
                    }
                    else if(v.color.z==1)
                    {
                        uint4 t1 = _Optimizer.Load(int3(v.uv+ch,0));
                        ch.y+=192;
                        uint4 t2 = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t1.y==0&&t2.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        v.vertex.y-=v.color.a%1==0?0:32;
                        v.vertex.y+=v.color.a%1==0?min(t1.x,t2.x):max(t1.y,t2.y);
                        v.vertex.x=v.color.a>0.5?min(t1.z,t2.z):max(t1.w,t2.w);
                    }
                    else if(v.color.y==1)
                    {
                        uint4 t1 = _Optimizer.Load(int3(v.uv+ch,0));
                        ch.y+=192;
                        uint4 t2 = _Optimizer.Load(int3(v.uv+ch,0));
                        if(t1.y==0&&t2.y==0)
                        {
                            o.vertex = float4(0,0,-1,0);
                            return o;
                        }
                        v.vertex.z=v.color.a%1==0?min(t1.x,t2.x):max(t1.y,t2.y);
                        v.vertex.x=v.color.a>0.5?min(t1.z,t2.z):max(t1.w,t2.w);
                    }
                }
                o.inter = unity_ObjectToWorld._m03_m13_m23+v.vertex.xyz;
                float3 objectPos = round(unity_ObjectToWorld._m03_m13_m23);
                float3 relativePos = v.vertex.xyz + objectPos - _WorldSpaceCameraPos;
                float3 viewPos = mul((float3x3)UNITY_MATRIX_V, relativePos);
                o.vertex = mul(UNITY_MATRIX_P, float4(viewPos, 1.0));
                uint axis = v.color.x ? 0u : v.color.y ? 1u : 2u;
                o.faceData = axis * 0.125;
                o.depth = -mul(UNITY_MATRIX_MV, v.vertex).z/_ProjectionParams.z;
                return o;
            }

            uint block(int3 pos)
            {
                if(pos.y>127||pos.y<0) return 0;
                return _MainTex.Load(int4(pos.x & 511, 511 - (pos.z & 511), pos.y, 0));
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

            float frag(v2f i) : SV_Target
            {
                float3 p = i.inter;
                uint axis = (uint)round(i.faceData * 8.0);
                int3 offset = axis == 0u ? int3(1,0,0) : axis == 1u ? int3(0,1,0) : int3(0,0,1);
                int3 pos = (int3)floor(p);
                if (axis == 0u) pos.x = (int)round(p.x);
                else if (axis == 1u) pos.y = (int)round(p.y);
                else pos.z = (int)round(p.z);
                uint b1 = block(pos);
                uint b2 = block(pos-offset);
                uint solidStart = _AirLimit + 19u;
                bool firstVisible = b1 >= _AirLimit;
                if ((b1 >= solidStart && b2 >= solidStart) ||
                    (!firstVisible && b2 < _AirLimit) ||
                    (b1 == _AirLimit && b2 == _AirLimit)) discard;
                uint id = firstVisible ? b1 : b2;
                if (id >= solidStart) return i.depth;
                float2 faceUV = axis == 0u ? p.zy : axis == 1u ? p.xz : p.xy;
                uint face = axis * 2u + (firstVisible ? 0u : 1u);
                float2 atlasUV = (float2(id & 15u, id >> 4) + frac(faceUV)) / 16.0;
                float footprint = max(length(ddx(faceUV)), length(ddy(faceUV))) * 32.0;
                float mip = clamp(log2(max(footprint, 1.0)), 0.0, 5.0);
                clip(UNITY_SAMPLE_TEX2DARRAY_LOD(_Atlas, float3(atlasUV, face), mip).a - 0.25);
                return i.depth;
            }

            ENDCG
        }
    }
}
