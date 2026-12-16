
Shader "Custom/CRT_LightPropagation"
{
    Properties
    {
        _MainTex ("Input", 2D) = "black" {}
    }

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

            Texture2D<uint> _MainTex;

            uint frag(v2f_customrendertexture IN) : SV_Target
            {
                int2 pixel = int2(IN.globalTexcoord.xy * 25.0);

                uint current = _MainTex.Load(int3(pixel, 0));

                if (current > 0)
                    return current;

                uint brightest = 0;

                brightest = max(brightest, _MainTex.Load(int3(pixel + int2( 1,  0), 0)));
                brightest = max(brightest, _MainTex.Load(int3(pixel + int2(-1,  0), 0)));
                brightest = max(brightest, _MainTex.Load(int3(pixel + int2( 0,  1), 0)));
                brightest = max(brightest, _MainTex.Load(int3(pixel + int2( 0, -1), 0)));

                return brightest > 0 ? brightest - 1 : 0;
            }

            ENDHLSL
        }
    }
}
