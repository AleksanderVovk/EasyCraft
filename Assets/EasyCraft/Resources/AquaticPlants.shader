Shader "EasyCraft/AquaticPlants"
{
    Properties { _MainTex ("8x8 atlas",2D)="white" {} _Distance("Draw distance",Float)=48 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "DisableBatching"="True" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            sampler2D _MainTex;float _Distance;
            struct Input {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 anchor:TEXCOORD1;fixed4 color:COLOR;};
            struct Fragment {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;half fade:TEXCOORD1;UNITY_FOG_COORDS(2)};
            Fragment vert(Input i)
            {
                Fragment o;float3 p=mul(unity_ObjectToWorld,i.vertex).xyz;
                float height=max(0,p.y-i.anchor.y);float phase=i.anchor.x*.6+i.anchor.z*.45+_Time.y*.9;
                p.x+=sin(phase)*height*height*.055;p.z+=cos(phase*.83)*height*height*.035;
                o.vertex=mul(UNITY_MATRIX_VP,float4(p,1));o.uv=i.uv;o.color=i.color;
                float3 delta=p-_WorldSpaceCameraPos;o.fade=saturate((_Distance*_Distance-dot(delta,delta))/max(1,_Distance*10));UNITY_TRANSFER_FOG(o,o.vertex);return o;
            }
            fixed4 frag(Fragment i):SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.uv)*i.color;clip(c.a*i.fade-.35);c.rgb=EasyCraftWorldLight(c.rgb);UNITY_APPLY_FOG(i.fogCoord,c);return c;
            }
            ENDCG
        }
    }
}
