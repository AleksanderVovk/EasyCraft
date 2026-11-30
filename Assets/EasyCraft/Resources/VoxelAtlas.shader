Shader "EasyCraft/VoxelAtlas"
{
    Properties { _MainTex ("Atlas", 2D) = "white" {} _PreviewLighting("Preview Lighting",Float)=0 _SrcBlend("Source Blend",Float)=1 _DstBlend("Destination Blend",Float)=0 _ZWrite("Depth Write",Float)=1 _Cutoff("Alpha Cutoff",Float)=0.3 }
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
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float4 block : TEXCOORD1; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; UNITY_FOG_COORDS(1) half glow : TEXCOORD2; };
            sampler2D _MainTex; half _PreviewLighting, _Cutoff;
            float4 _EasyCraftBlockHit, _EasyCraftBlockHitScale, _EasyCraftBlockHitRotation, _EasyCraftBlockHitOffset;
            v2f vert(appdata v)
            {
                v2f o;
                float3 position=mul(unity_ObjectToWorld,v.vertex).xyz;
                // Only chunk vertices carry block.w=1. Item/debris meshes use the same atlas safely.
                if(_EasyCraftBlockHit.w>.5 && v.block.w>.5)
                {
                    float3 center=v.block.xyz;
                    float3 delta=center-_EasyCraftBlockHit.xyz;
                    if(dot(delta,delta)<.01)
                    {
                        float3 relative=(position-center)*_EasyCraftBlockHitScale.xyz;
                        float3 q=_EasyCraftBlockHitRotation.xyz;
                        relative+=2*cross(q,cross(q,relative)+_EasyCraftBlockHitRotation.w*relative);
                        position=center+relative+_EasyCraftBlockHitOffset.xyz;
                    }
                }
                o.uv=v.uv; o.color=v.color;
                o.glow=0;
                if(v.block.w<-2.5)
                {
                    float age=frac(_Time.y*.83+v.block.x);
                    position.y+=age*v.block.y;
                    position.x+=sin(age*5.2+v.block.x)*age*.10;
                    position.z+=cos(age*4.5+v.block.x)*age*.10;
                    o.color.a*=1-smoothstep(.57,1,age);
                    o.glow=1;
                }
                else if(v.block.w<-1.5)
                {
                    float time=_Time.y*7.5+v.block.y;
                    o.uv.x+=fmod(floor(time),4)*v.block.x;
                    position.x+=sin(time*.84)*.044*v.block.z;
                    position.y+=sin(time*1.28)*.024*v.block.z;
                    o.glow=.97;
                }
                else if(v.block.w<-.5)
                    o.glow=.92+.08*sin(_Time.y*2.7+dot(v.block.xz,float2(.77,.91)));
                o.vertex=mul(UNITY_MATRIX_VP,float4(position,1));
                UNITY_TRANSFER_FOG(o,o.vertex); return o;
            }
            fixed4 frag(v2f i) : SV_Target { fixed4 c = tex2D(_MainTex,i.uv) * i.color; clip(c.a - _Cutoff); c.rgb = lerp(EasyCraftWorldLight(c.rgb),c.rgb,max(_PreviewLighting,i.glow)); UNITY_APPLY_FOG(i.fogCoord,c); return c; }
            ENDCG
        }
    }
}
