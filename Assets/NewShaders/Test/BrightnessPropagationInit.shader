Shader "Custom/CRT_LightPropagationInit"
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

            uint frag(v2f_init_customrendertexture IN) : SV_Target
            {
                int2 pixel = int2(IN.texcoord.xy * 25.0);
                return all(pixel == int2(12, 12)) ? 15u : 0u;
            }
            ENDHLSL
        }
    }
}
