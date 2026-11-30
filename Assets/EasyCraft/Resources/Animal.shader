Shader "EasyCraft/Animal"
{
    Properties { [PerRendererData] _HitFlash ("Hit Flash", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            half _HitFlash;
            struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;fixed4 color:COLOR;};
            struct v2f {float4 position:SV_POSITION;fixed4 color:COLOR;UNITY_FOG_COORDS(0)};
            v2f vert(appdata v){v2f o;o.position=UnityObjectToClipPos(v.vertex);float3 normal=UnityObjectToWorldNormal(v.normal);float light=.62+.38*saturate(dot(normal,normalize(float3(-.4,1,-.6))));o.color=v.color*fixed4(light,light,light,1);UNITY_TRANSFER_FOG(o,o.position);return o;}
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 c=i.color;
                fixed shade=.55+.45*max(c.r,max(c.g,c.b));
                c.rgb=lerp(c.rgb,fixed3(1,.14,.095)*shade,.88*_HitFlash);
                c.rgb = EasyCraftWorldLight(c.rgb); UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
}
