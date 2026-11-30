Shader "EasyCraft/DayNightSky"
{
    Properties
    {
        _Stars ("Stars", 2D) = "black" {}
        _Moon ("Moon", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Stars, _Moon;
            half3 _Zenith, _Horizon;
            float3 _SunDir;
            half _Night, _Twilight, _Cloudiness;
            struct SkyVertex { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };

            SkyVertex vert(float4 vertex : POSITION)
            {
                SkyVertex o;
                o.position = UnityObjectToClipPos(vertex);
                o.direction = vertex.xyz;
                return o;
            }

            half4 frag(SkyVertex i) : SV_Target
            {
                float3 ray = normalize(i.direction);
                half gradient = smoothstep(0, .65, ray.y);
                half3 color = lerp(_Horizon, _Zenith, gradient);
                half horizonFade = smoothstep(-.06, .14, ray.y) * (1 - _Cloudiness);
                half cloud = sin(ray.x * 16 + ray.z * 11 + _Time.y * .13) * sin(ray.z * 23 - ray.x * 8);
                color *= 1 + cloud * _Cloudiness * smoothstep(-.05,.45,ray.y) * .065;
                float sunward = dot(ray, _SunDir);
                half glow = smoothstep(.45, .99, sunward) * _Twilight * (1 - gradient) * (1 - _Cloudiness);
                color += half3(.28, .085, .016) * glow;

                float2 starUV = ray.xz / (1 + abs(ray.y)) * .5 + .5;
                half star = tex2D(_Stars, starUV).r;
                color = lerp(color, half3(.80,.89,1), star * _Night * horizonFade);

                if (abs(sunward) > .995)
                {
                    float3 body = sunward >= 0 ? _SunDir : -_SunDir;
                    float3 orbitNormal = float3(0,-.34202,.93969);
                    float2 stamp = float2(dot(ray,cross(orbitNormal,body)),dot(ray,orbitNormal));
                    if (sunward >= 0)
                    {
                        half disk = step(max(abs(stamp.x),abs(stamp.y)),.027);
                        half halo = smoothstep(.996,1,sunward) * .3;
                        color = lerp(color,half3(1,.83,.43),max(disk,halo)*horizonFade);
                    }
                    else
                    {
                        float2 uv = stamp / .075 + .5;
                        if (all(uv >= 0) && all(uv <= 1))
                        {
                            half4 moon = tex2D(_Moon,uv);
                            color = lerp(color,moon.rgb,moon.a*horizonFade);
                        }
                    }
                }
                return half4(color,1);
            }
            ENDCG
        }
    }
}
