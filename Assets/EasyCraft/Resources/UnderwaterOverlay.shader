Shader "EasyCraft/UnderwaterOverlay"
{
    Properties { _Lava ("Lava immersion", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Lava;

            struct Input
            {
                float4 vertex:POSITION;
                float2 uv:TEXCOORD0;
                fixed4 color:COLOR;
            };
            struct Fragment
            {
                float4 position:SV_POSITION;
                float2 uv:TEXCOORD0;
                half opacity:TEXCOORD1;
            };

            Fragment vert(Input v)
            {
                Fragment o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                o.opacity=v.color.a;
                return o;
            }

            fixed4 frag(Fragment i):SV_Target
            {
                float2 p=i.uv-.5;
                half edge=smoothstep(.12,.62,length(p));
                float phase=_Time.y;
                float drift=sin(i.uv.x*13.0+i.uv.y*7.0+phase*.9);
                half ripple=.5+.5*sin(i.uv.y*27.0+drift*2.0-phase*1.35);
                half light=ripple*ripple*(1-edge);
                half3 color=lerp(half3(.035,.21,.34),half3(.25,.64,.71),light*.42);
                half3 hot=lerp(half3(.38,.018,.008),half3(1,.22,.015),light*.65);
                color=lerp(color,hot,_Lava);
                half alpha=lerp(.075+edge*.20+light*.025,.44+edge*.34+light*.08,_Lava);
                return half4(color,alpha*i.opacity);
            }
            ENDCG
        }
    }
}
