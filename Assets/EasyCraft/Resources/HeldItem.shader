Shader "EasyCraft/HeldItem"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} _PreviewLighting ("Preview Lighting", Float) = 0 _SrcBlend("Source Blend",Float)=1 _DstBlend("Destination Blend",Float)=0 _ZWrite("Depth Write",Float)=1 _Cutoff("Alpha Cutoff",Float)=0.3 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            sampler2D _MainTex; half _PreviewLighting, _Cutoff;
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target { fixed4 c=tex2D(_MainTex,i.uv)*i.color; clip(c.a-_Cutoff); c.rgb = lerp(EasyCraftWorldLight(c.rgb),c.rgb,_PreviewLighting); return c; }
            ENDCG
        }
    }
}
