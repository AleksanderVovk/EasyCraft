Shader "EasyCraft/Avatar"
{
 Properties{_MainTex("Palette",2D)="white"{} _SkinRow("Skin",Float)=0 _PreviewLighting("Preview Lighting",Float)=0 _HitFlash("Hit Flash",Float)=0 _Blink("Blink",Range(0,1))=0}
 SubShader{Tags{"RenderType"="Opaque"} Pass{
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fog
 #include "UnityCG.cginc"
 #include "EasyCraftWorldLight.cginc"
 sampler2D _MainTex; half _PreviewLighting,_HitFlash,_Blink;float _SkinRow;
 struct a{float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 eye:TEXCOORD1;};
 struct v{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float shade:TEXCOORD1;float2 eye:TEXCOORD2;UNITY_FOG_COORDS(3)};
 v vert(a i){v o;o.vertex=UnityObjectToClipPos(i.vertex);o.uv=i.uv+float2(0,_SkinRow);o.eye=i.eye;float3 n=UnityObjectToWorldNormal(i.normal);o.shade=.67+.33*saturate(dot(n,normalize(float3(-.4,.8,.5))));UNITY_TRANSFER_FOG(o,o.vertex);return o;}
 fixed4 frag(v i):SV_Target
 {
  fixed4 c=tex2D(_MainTex,i.uv);
  if(_Blink>0 && i.eye.y>.5)
  {
   // The eyelid follows the same palette row as the rest of the face.
   float edge=lerp(1.04,-.07,_Blink);
   half covered=smoothstep(edge-.03,edge+.03,i.eye.x);
   half crease=(1-smoothstep(.035,.093,abs(i.eye.x-.13)))*smoothstep(.83,1,_Blink);
   half3 lid=tex2D(_MainTex,float2(2.5/16,i.uv.y)).rgb;
   c.rgb=lerp(c.rgb,lid*(1-.54*crease),covered);
  }
  c.rgb=lerp(EasyCraftWorldLight(c.rgb*i.shade),c.rgb*i.shade,_PreviewLighting);
  c.rgb=lerp(c.rgb,half3(.94,.20,.15),_HitFlash*.72);
  UNITY_APPLY_FOG(i.fogCoord,c);
  return c;
 }
 ENDCG
 }}
}
