Shader "VRC_MINE/Debug/VoxelAOLayer"
{
    // Black and white top-down view of the baked AO texture for ONE layer.
    // Shows the upward (+Y) faces that lie on the bottom of the voxels of this layer
    // (= the top of the floor below them): white = no occlusion, black = fully occluded.
    // Only the AO texture is read; nothing else.
    Properties
    {
        _AOTex ("Baked AO", 3D) = "black" {}
        [IntRange] _Layer ("Layer Y (air layer above the surface)", Range(0, 127)) = 0
    }
    SubShader
    {
        Cull Off
        Tags { "RenderType"="Opaque" "Queue"="Overlay" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "UnityCG.cginc"
            #include "../../Optimization/BakedAO.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            Texture3D<uint> _AOTex;
            int _Layer;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Same layout as VoxelWorldLayer: the quad is the whole 512x512 layer.
                float2 voxelUV = saturate(i.uv) * 512.0;
                uint x = min((uint)floor(voxelUV.x), 511u);
                uint row = 511u - min((uint)floor(voxelUV.y), 511u); // texel row
                float2 blockUV = frac(voxelUV);
                float2 ft = float2(blockUV.x, 1.0 - blockUV.y);      // texel-space fraction

                uint bits = _AOTex.Load(int4(x, row, clamp(_Layer, 0, 127), 0));
                float ao = BakedAO(bits, 1u, float3(ft, 0)); // Y faces: plane x/row
                return float4((1.0 - ao).xxx, 1.0);
            }
            ENDHLSL
        }
    }
}
