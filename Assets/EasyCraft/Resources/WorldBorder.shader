Shader "EasyCraft/WorldBorder"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 position:SV_POSITION; float3 world:TEXCOORD0; };
            v2f vert(float4 vertex:POSITION){v2f o;o.position=UnityObjectToClipPos(vertex);o.world=mul(unity_ObjectToWorld,vertex).xyz;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float fade=saturate(1-distance(i.world,_WorldSpaceCameraPos)/32);
                float horizontal=i.world.x+i.world.z;
                float2 gridDistance=abs(frac(float2(horizontal,i.world.y)*2)-.5);
                float grid=step(.46,max(gridDistance.x,gridDistance.y));
                float alpha=fade*fade*(.10+.55*grid);clip(alpha-.003);
                return fixed4(.27,.79,.86,alpha);
            }
            ENDCG
        }
    }
}
