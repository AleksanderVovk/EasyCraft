Shader "EasyCraft/Mob"
{
    Properties { _MainTex("Texture",2D)="white"{} _Flash("Hit flash",Range(0,1))=0 _Fade("Visibility",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; UNITY_FOG_COORDS(1) };
            sampler2D _MainTex; float _Flash,_Fade;
            v2f vert(appdata v) { v2f o; o.position=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;UNITY_TRANSFER_FOG(o,o.position);return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float2 pixel=floor(i.uv*float2(32,16));
                float threshold=frac(dot(pixel,float2(.75487766,.56984029)));
                clip(_Fade-threshold-.0001);
                fixed4 c=tex2D(_MainTex,i.uv)*i.color;
                c.rgb=lerp(c.rgb,float3(1,.55,.36),_Flash*.7);
                UNITY_APPLY_FOG(i.fogCoord,c);return c;
            }
            ENDCG
        }
    }
}
