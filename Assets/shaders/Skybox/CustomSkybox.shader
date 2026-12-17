Shader "Unlit/CustomSkybox"
{
    Properties
    {
        _Clouds ("Clouds Texture", 2D) = "white" {}
        _StarsCube ("Stars Cubemap", Cube) = "" {}
        _Sun ("Sun Texture", 2D) = "white" {}
        _Moon ("Moon Phases", 2DArray) = "" {}
        _TopCol ("Top Color", Color) = (0.0, 0.5, 1.0, 1.0)
        _FogColorFront ("Fog Color towards the sun", Color) = (1,1,1,1)
        _FogColorBack ("Fog Color away from the sun", Color) = (1,1,1,1)
        [HideInInspector] _FogSunDirection ("Horizontal sun direction", Vector) = (0,0,1,0)
        _HorizonCol ("Horizon Color", Color) = (0.788, 0.992, 1.0, 1.0)
        _ReleCol ("Relief Color", Color) = (1.0, 0.0, 0.0, 1.0)
        _SunLightCol ("Sun Light Color", Color) = (1.0, 1.0, 0.0, 1.0)
        _Angle ("Angle", Range(-180, 180)) = 50
        _TimePower ("Time Power", Range(0, 8)) = 0
        [IntRange] _MoonDay ("Moon Day", Range(0, 7)) = 0
        [HideInInspector] _MoonRaysDirection ("Moon Rays Direction", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma require 2darray
            #pragma target 4.5

            #include "UnityCG.cginc"
            
            Texture2D<float> _Clouds; // single channel
            SamplerState sampler_Clouds;
            float4 _Clouds_TexelSize;
            samplerCUBE _StarsCube;
            sampler2D _Sun;
            UNITY_DECLARE_TEX2DARRAY(_Moon);
            fixed4 _TopCol;
            fixed4 _FogColorFront;
            fixed4 _FogColorBack;
            float4 _FogSunDirection;
            fixed4 _HorizonCol;
            fixed4 _ReleCol;
            fixed4 _SunLightCol;
            float _Angle;
            float _TimePower;
            float _MoonDay;
            float3 _MoonRaysDirection;
            float2 rotate(float2 p, float angle)
            {
                float s;
                float c;
                sincos(angle, s, c);
                return float2(
                    c * p.x - s * p.y,
                    s * p.x + c * p.y
                );
            }
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 viewDir : TEXCOORD0;
                float3 viewDirRot : TEXCOORD1;
                nointerpolation float time : TEXCOORD2;
                nointerpolation float r : TEXCOORD3;
            };
            
            

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);

                float4 worldPos = mul(unity_ObjectToWorld, vertex);
                float3 viewDirection = normalize(worldPos.xyz - _WorldSpaceCameraPos.xyz);
                o.viewDir = viewDirection;
                o.viewDirRot = viewDirection;
                o.viewDirRot.xy = rotate(o.viewDirRot.xy,radians(_Angle));
                o.r = radians(_TimePower*360);
                o.viewDirRot.yz = rotate(o.viewDirRot.yz,o.r);
                o.time = sin(o.r)*cos(radians(_Angle));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 dir = i.viewDirRot;
                float r = i.r;
                float time = i.time;

                //top
                float alphaGradient = smoothstep(1-smoothstep(-0.3,0.5,time)*5, 5, dir.z);
                float3 col = _TopCol * alphaGradient * 1.2;
                
                if (time < 0.3)
                {
                    float3 stars = max(0.0, texCUBE(_StarsCube, dir).rgb - 0.008);
                    col += stars * max(0, 1 - alphaGradient * 8);
                }

                // + sun + moon
                col = max(col, 0);
                float2 uv = dir.xy / abs(dir.z);
                
                float lightChanel=1;
                if (abs(uv.x)<0.2 && abs(uv.y)<0.2)
                {
                    if (dir.z>0)
                    {
                        float2 sunUV = uv * 2.5 + 0.5;
                        col += tex2D(_Sun, sunUV);
                        lightChanel=length(sunUV-0.5)*2.3;
                    }
                    else
                    {
                        // Unity imports the top row first, but phase zero is on the bottom row.
                        float layer = fmod(round(_MoonDay) + 4.0, 8.0);
                        float2 moonUV = uv * float2(-2.5, 2.5) + 0.5;
                        float4 mo = UNITY_SAMPLE_TEX2DARRAY(_Moon, float3(moonUV, layer));
                        col *= mo.a;
                        col += mo.rgb * (1.0 - mo.a);
                        lightChanel = length(uv * 2.5) * 2.3;
                    }
                }

                if (dir.z < 0 && dot(_MoonRaysDirection, _MoonRaysDirection) > 0.5)
                {
                    float3 viewDirection = normalize(i.viewDir);
                    float forward = dot(viewDirection, _MoonRaysDirection);
                    float distanceFromCenter = length(cross(viewDirection, _MoonRaysDirection));
                    lightChanel = forward > 0 ? saturate(5.75 * distanceFromCenter / max(forward, 0.0001)) : 1.0;
                }

                // + sun
                col += _SunLightCol * smoothstep(1-smoothstep(-0.2,1,time)*0.45,1.2,dir.z);
                
                dir = i.viewDir;

                // + reflection
                col += max(0,pow(alphaGradient,2) * smoothstep(0.3,-0.05,time) * _ReleCol * 3 - dir.y/3);

                // + horizon
                alphaGradient = smoothstep(0.15,-0.15,dir.y) * alphaGradient;
                col += alphaGradient * _HorizonCol;// + (1-alphaGradient) * col;
                
                // + reflection
                col += alphaGradient * smoothstep(0.1,-0.1,time) * 5 * _ReleCol;
                
                // - bottom
                alphaGradient = smoothstep(-0.03,0.07,dir.y); // twice as wide as before (-0.05..0) and raised above the horizon
                lightChanel+=1-alphaGradient;
                // the same two fog colors as the world shader, so the landscape blends into the sky
                // -1 = away from the sun (moon side), +1 = towards the sun. The alpha of each fog color sets how far
                // its own color holds from its side towards the middle: 0 = linear over the whole half circle, 1 = up to the middle.
                float sunSide = dot(dir.xz, _FogSunDirection.xz); // planar gradient along the moon-sun axis: no singular point straight down
                float fogEdgeBack = _FogColorBack.a - 1.0, fogEdgeFront = 1.0 - _FogColorFront.a;
                float towardsSun = saturate((sunSide - fogEdgeBack) / max(fogEdgeFront - fogEdgeBack, 1e-4));
                col = alphaGradient * col + (1-alphaGradient) * lerp(_FogColorBack.rgb, _FogColorFront.rgb, towardsSun);
                
                // + clouds
                dir.y += pow(length(dir.xz), 2) /8;
                // The 20 layers move the lookup by a small fraction of a texel per step, so one Gather of
                // the 2x2 texel cell serves many steps; the cell is read again only when a step leaves it.
                // Manual bilinear from the gathered corners = the same result as the old tex2D.
                float2 cloudOffset = float2(_TimePower/2,_TimePower/3);
                float2 cloudCell = float2(-1e9, -1e9);
                float4 cloudCorners = 0;
                for(float j = 0; j < 20; j ++)
                {
                    dir.y+=0.004*dir.y;
                    if(dir.y<0.1) continue;
                    float2 texel = ((dir.xz/dir.y/64)-0.5+cloudOffset) * _Clouds_TexelSize.zw - 0.5;
                    float2 cell = floor(texel);
                    if (any(cell != cloudCell))
                    {
                        cloudCell = cell;
                        // Gather order: x (0,1), y (1,1), z (1,0), w (0,0)
                        cloudCorners = _Clouds.GatherRed(sampler_Clouds, (cell + 1.0) * _Clouds_TexelSize.xy);
                    }
                    float2 f = texel - cell;
                    float c = lerp(lerp(cloudCorners.w, cloudCorners.z, f.x), lerp(cloudCorners.x, cloudCorners.y, f.x), f.y);
                    if(c<0.01) continue;
                    c = smoothstep(c,0.01,0.02)*(dir.y-0.1);
                    col *= 1-c;
                    col += c * (1-j/32) * (0.02+smoothstep(-0.1,0.4,time));
                    lightChanel+=c;
                }
                lightChanel=min(lightChanel,1);
                return fixed4(col.rgb, lightChanel);
            }
            ENDCG
        }
    }
    FallBack Off
}
