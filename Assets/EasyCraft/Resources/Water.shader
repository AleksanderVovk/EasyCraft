Shader "EasyCraft/Water"
{
    Properties
    {
        _Shallow ("Shallow tint",Color)=(.16,.52,.60,.42)
        _Deep ("Deep tint",Color)=(.055,.24,.36,.66)
        _Sky ("Grazing reflection",Color)=(.48,.75,.79,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            half4 _Shallow,_Deep,_Sky;
            struct Input {float4 vertex:POSITION;float3 normal:NORMAL;fixed4 color:COLOR;};
            struct Fragment {float4 vertex:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half2 style:TEXCOORD2;UNITY_FOG_COORDS(3)};
            Fragment vert(Input i)
            {
                Fragment o;o.vertex=UnityObjectToClipPos(i.vertex);o.world=mul(unity_ObjectToWorld,i.vertex).xyz;o.normal=UnityObjectToWorldNormal(i.normal);o.style=i.color.rg;UNITY_TRANSFER_FOG(o,o.vertex);return o;
            }
            fixed4 frag(Fragment i):SV_Target
            {
                half3 view=normalize(_WorldSpaceCameraPos-i.world);
                half rim=1-abs(dot(normalize(i.normal),view));rim*=rim;
                float2 p=floor(i.world.xz*8)*.125;
                float2 phase=float2(p.x*.19+p.y*.11,p.y*.23-p.x*.08)+_Time.y*half2(.06,-.045);
                half2 wave=1-abs(frac(phase)*2-1);half ripple=wave.x*wave.y*2-1;
                half4 tint=lerp(_Shallow,_Deep,i.style.y);
                half3 color=lerp(tint.rgb,_Sky.rgb,rim*.36);
                color+=(ripple*.022+smoothstep(.83,.98,ripple)*.035)*abs(i.normal.y);
                color=EasyCraftWorldLight(color)*i.style.x;
                half4 result=half4(color,saturate(tint.a+rim*.17));UNITY_APPLY_FOG(i.fogCoord,result);return result;
            }
            ENDCG
        }
    }
}
