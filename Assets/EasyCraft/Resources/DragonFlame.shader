Shader "EasyCraft/Dragon Flame Particles"
{
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            struct v2f {float4 position:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.position=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float2 p=(floor(i.uv*12)+.5)/12-.5;
                float edge=length(p*float2(1,1.15));
                float noise=frac(sin(dot(floor(i.uv*12),float2(12.9898,78.233)))*43758.5453);
                fixed4 c=i.color;c.a*=saturate((.48-edge+(noise-.5)*.09)*14);
                c.rgb=lerp(c.rgb,c.rgb*1.17,saturate(1-edge*3));return c;
            }
            ENDCG
        }
    }
}
