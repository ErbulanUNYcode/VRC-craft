Shader "Custom/CRT_LightPropagationInitNormalized"
{
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One Zero

        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex InitCustomRenderTextureVertexShader
            #pragma fragment frag
            #include "UnityCustomRenderTexture.cginc"

            float4 frag(v2f_init_customrendertexture IN) : SV_Target
            {
                int2 pixel = int2(IN.texcoord.xy * 25.0);
                return all(pixel == int2(12, 12))
                    ? float4(15.0 / 255.0, 0, 0, 1)
                    : float4(0, 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
