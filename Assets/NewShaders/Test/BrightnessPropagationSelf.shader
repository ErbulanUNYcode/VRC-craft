Shader "Custom/CRT_LightPropagationSelf"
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
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment frag

            #include "UnityCustomRenderTexture.cginc"

            uint ReadLight(int2 pixel)
            {
                pixel = clamp(pixel, int2(0, 0), int2(24, 24));
                float2 uv = (float2(pixel) + 0.5) / 25.0;
                return (uint)round(tex2D(_SelfTexture2D, uv).r * 255.0);
            }

            uint frag(v2f_customrendertexture IN) : SV_Target
            {
                int2 pixel = int2(IN.globalTexcoord.xy * 25.0);

                uint current = ReadLight(pixel);
                if (current > 0)
                    return current;

                uint brightest = 0;
                brightest = max(brightest, ReadLight(pixel + int2( 1,  0)));
                brightest = max(brightest, ReadLight(pixel + int2(-1,  0)));
                brightest = max(brightest, ReadLight(pixel + int2( 0,  1)));
                brightest = max(brightest, ReadLight(pixel + int2( 0, -1)));

                return brightest > 0 ? brightest - 1 : 0;
            }
            ENDHLSL
        }
    }
}
