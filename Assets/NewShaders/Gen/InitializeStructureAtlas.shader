Shader "VRC_MINE/Gen/InitializeStructureAtlas"
{
    Properties
    {
        _Source ("Structure Atlas", 2D) = "black" {}
    }

    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex InitCustomRenderTextureVertexShader
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCustomRenderTexture.cginc"

            Texture2D<float4> _Source;

            uint4 frag(float4 position : SV_POSITION) : SV_Target
            {
                return (uint4)round(_Source.Load(int3((int2)position.xy, 0)) * 255.0);
            }
            ENDHLSL
        }
    }
}
