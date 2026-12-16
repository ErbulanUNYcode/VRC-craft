Shader "VRC_MINE/WorldOptimizator"
{
    Properties
    {
        _AirLimit ("First Non-Air Block ID", Int) = 1
        _WorldTex ("World Texture", 3D) = "black" {}
        _CtrlTex ("Ctrl Texture", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5

            #include "UnityCG.cginc"
            #include "UnityCustomRenderTexture.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                noperspective float2 uv : TEXCOORD0;
            };
            
            Texture3D<uint> _WorldTex;
            texture2D<fixed> _CtrlTex;
            uint _AirLimit;
            v2f vert(appdata_customrendertexture v)
            {
                v2f_customrendertexture base = CustomRenderTextureVertexShader(v);
                v2f o;
                o.pos = base.vertex;
                o.uv = base.globalTexcoord.xy * float2(512,384);

                return o;
            }

            
            int block(int3 pos)
            {
                if (pos.y < 0 || pos.y >= 128) return 0;
                return _WorldTex.Load(int4(pos.x & 511, 511 - (pos.z & 511), pos.y, 0));
            }

            bool vine(uint id)
            {
                return (id > _AirLimit && id < _AirLimit + 5u) ||
                       (id >= 245u && id <= 248u);
            }
            bool baseFace(uint a, uint b)
            {
                if (a < _AirLimit) return b >= _AirLimit;
                if (a == _AirLimit) return b != _AirLimit;
                return a < _AirLimit + 19u;
            }
            bool faceXMinus(uint a, uint b)
            {
                if (vine(b))
                {
                    return (b == _AirLimit + 2u || b == 246u) && a < _AirLimit + 19u;
                }
                if (vine(a)) return a == _AirLimit + 2u || a == 246u;
                return baseFace(a, b);
            }
            bool faceXPlus(uint a, uint b)
            {
                if (vine(b))
                {
                    return (b == _AirLimit + 1u || b == 245u) && a < _AirLimit + 19u;
                }
                if (vine(a)) return a == _AirLimit + 1u || a == 245u;
                return baseFace(a, b);
            }
            bool faceYMinus(uint a, uint b)
            {
                if (vine(b))
                {
                    return false;
                }
                if (vine(a)) return false;
                return baseFace(a, b);
            }
            bool faceYPlus(uint a, uint b)
            {
                if (vine(b))
                {
                    return false;
                }
                if (vine(a)) return false;
                return baseFace(a, b);
            }
            bool faceZMinus(uint a, uint b)
            {
                if (vine(b))
                {
                    return (b == _AirLimit + 4u || b == 248u) && a < _AirLimit + 19u;
                }
                if (vine(a)) return a == _AirLimit + 4u || a == 248u;
                return baseFace(a, b);
            }
            bool faceZPlus(uint a, uint b)
            {
                if (vine(b))
                {
                    return (b == _AirLimit + 3u || b == 247u) && a < _AirLimit + 19u;
                }
                if (vine(a)) return a == _AirLimit + 3u || a == 247u;
                return baseFace(a, b);
            }

            uint typeOf(uint id);
            uint vineSurface(uint id, uint own, uint opposite);
            bool visibleType(uint a, uint b);

            uint firstSurface(uint id, uint side);
            uint secondSurface(uint id, uint side);
            bool showXMinus(int3 a, int3 b) { uint f=firstSurface(block(b),0u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),0u)); }
            bool showXPlus(int3 a, int3 b) { uint f=firstSurface(block(b),1u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),1u)); }
            bool showYMinus(int3 a, int3 b) { uint f=firstSurface(block(b),2u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),2u)); }
            bool showYPlus(int3 a, int3 b) { uint f=firstSurface(block(b),3u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),3u)); }
            bool showZMinus(int3 a, int3 b) { uint f=firstSurface(block(b),4u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),4u)); }
            bool showZPlus(int3 a, int3 b) { uint f=firstSurface(block(b),5u); [branch] if(f==3u)return false; return visibleType(f,secondSurface(block(a),5u)); }

            uint typeOf(uint id)
            {
                if (id < _AirLimit) return 0u;
                if (id == _AirLimit) return 1u;
                if (id < _AirLimit + 19u) return 2u;
                return 3u;
            }
            uint vineSurface(uint id, uint own, uint opposite)
            {
                if (!vine(id)) return typeOf(id);
                if (id == own || id == opposite) return id == own ? 2u : 3u;
                return 0u;
            }
            bool visibleType(uint a, uint b)
            {
                if (a == 0u) return b != 0u;
                if (a == 1u) return b != 1u;
                if (a == 3u) return false;
                return true;
            }

            uint firstSurface(uint id, uint side)
            {
                if (!vine(id)) return typeOf(id);
                uint normalized = id;
                if (id >= 245u && id <= 248u) normalized = _AirLimit + 1u + (id - 245u);
                uint own = side == 0u ? _AirLimit + 2u : side == 1u ? _AirLimit + 1u : side == 4u ? _AirLimit + 4u : _AirLimit + 3u;
                uint opposite = side == 0u ? _AirLimit + 1u : side == 1u ? _AirLimit + 2u : side == 4u ? _AirLimit + 3u : _AirLimit + 4u;
                if (normalized == own) return 2u;
                if (normalized == opposite) return 0u;
                return 0u;
            }
            uint secondSurface(uint id, uint side)
            {
                if (!vine(id)) return typeOf(id);
                uint normalized = id;
                if (id >= 245u && id <= 248u) normalized = _AirLimit + 1u + (id - 245u);
                uint own = side == 0u ? _AirLimit + 2u : side == 1u ? _AirLimit + 1u : side == 4u ? _AirLimit + 4u : _AirLimit + 3u;
                uint opposite = side == 0u ? _AirLimit + 1u : side == 1u ? _AirLimit + 2u : side == 4u ? _AirLimit + 3u : _AirLimit + 4u;
                if (normalized == opposite) return 2u;
                if (normalized == own) return ((side & 1u) != 0u) ? 0u : 3u;
                return 0u;
            }

            uint4 frag(v2f i) : SV_Target
            {
                uint2 uv = floor(i.uv);
                fixed ctrl = _CtrlTex.Load(int3(uv.x,uv.y%192,0));

                if (ctrl == 0) return 0;
                if (ctrl == 1) discard;
                
                uint sourceY = uv.y;
                uint4 mm = uint4(32,0,32,0);
                if(uv.y>191)
                {
                    sourceY-=192;
                    uv.y=(sourceY>>2)%3;
                    if(uv.y==0)
                    {
                        uint3 pos = uint3(uv.x,(sourceY%12&3)<<5,(sourceY/12)<<5);
                        for(int y=0;y<32;y++)
                        {
                            for(int z=0;z<32;z++)
                            {
                                int3 p1=pos+int3(0,y,z);
                                int3 p2=p1-int3(1,0,0);
                                if(showXPlus(p1, p2))
                                {
                                    mm.xz = min(mm.xz,int2(y,z));
                                    mm.yw = max(mm.yw,int2(y,z)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                    else if(uv.y==1)
                    {
                        uint3 pos = uint3((uv.x>>5)<<5,(sourceY%12&3)<<5,(uv.x&31)+((sourceY/12)<<5));
                        for(int y=0;y<32;y++)
                        {
                            for(int x=0;x<32;x++)
                            {
                                int3 p1=pos+int3(x,y,0);
                                int3 p2=p1-int3(0,0,1);
                                if(showZPlus(p1, p2))
                                {
                                    mm.xz = min(mm.xz,int2(y,x));
                                    mm.yw = max(mm.yw,int2(y,x)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                    else
                    {
                        uint3 pos = uint3((uv.x>>5)<<5,(uv.x&31)+((sourceY%12&3)<<5)+1,(sourceY/12)<<5);
                        for(int z=0;z<32;z++)
                        {
                            for(int x=0;x<32;x++)
                            {
                                int3 p1=pos+int3(x,0,z);
                                int3 p2=p1-int3(0,1,0);
                                if(showYPlus(p1, p2))
                                {
                                    mm.xz = min(mm.xz,int2(z,x));
                                    mm.yw = max(mm.yw,int2(z,x)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                }
                else
                {
                    uv.y=(uv.y>>2)%3;
                    if(uv.y==0)
                    {
                        uint3 pos = uint3(uv.x,(sourceY%12&3)<<5,(sourceY/12)<<5);
                        for(int y=0;y<32;y++)
                        {
                            for(int z=0;z<32;z++)
                            {
                                int3 p1=pos+int3(0,y,z);
                                int3 p2=p1-int3(1,0,0);
                                if(showXMinus(p2, p1))
                                {
                                    mm.xz = min(mm.xz,int2(y,z));
                                    mm.yw = max(mm.yw,int2(y,z)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                    else if(uv.y==1)
                    {
                        uint3 pos = uint3((uv.x>>5)<<5,(sourceY%12&3)<<5,(uv.x&31)+((sourceY/12)<<5));
                        for(int y=0;y<32;y++)
                        {
                            for(int x=0;x<32;x++)
                            {
                                int3 p1=pos+int3(x,y,0);
                                int3 p2=p1-int3(0,0,1);
                                if(showZMinus(p2, p1))
                                {
                                    mm.xz = min(mm.xz,int2(y,x));
                                    mm.yw = max(mm.yw,int2(y,x)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                    else
                    {
                        uint3 pos = uint3((uv.x>>5)<<5,(uv.x&31)+((sourceY%12&3)<<5)+1,(sourceY/12)<<5);
                        for(int z=0;z<32;z++)
                        {
                            for(int x=0;x<32;x++)
                            {
                                int3 p1=pos+int3(x,0,z);
                                int3 p2=p1-int3(0,1,0);
                                if(showYMinus(p2, p1))
                                {
                                    mm.xz = min(mm.xz,int2(z,x));
                                    mm.yw = max(mm.yw,int2(z,x)+1);
                                }
                            }
                        }
                        mm.xz=min(mm.xz,mm.yw);
                        return mm;
                    }
                }
            }

            ENDHLSL
        }
    }
}
