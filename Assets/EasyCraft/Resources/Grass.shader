Shader "EasyCraft/Grass"
{
    Properties { _MainTex ("8x8 grass",2D)="white" {} _GrassPatchFade ("Patch density fade",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "DisableBatching"="True" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "EasyCraftWorldLight.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 anchor:TEXCOORD1; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; float2 plant:TEXCOORD2; UNITY_FOG_COORDS(1) };
            sampler2D _MainTex;
            float4 _GrassWind, _GrassBend, _GrassPlayer;
            float _GrassPatchFade;
            float4 _GrassTrail[6];
            float _GrassTrailStrength[6],_GrassClock;
            float2 Push(float3 anchor,float3 samplePosition,float power)
            {
                float2 delta=anchor.xz-samplePosition.xz;
                float d2=dot(delta,delta);
                float w=saturate(1-d2*_GrassBend.x)*saturate(1-abs(anchor.y-samplePosition.y)*_GrassBend.w)*power;
                return delta*w; // No normalization/sqrt; bounded by the interaction radius.
            }
            v2f vert(appdata v)
            {
                v2f o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                float3 anchor=float3(floor(p.x)+.5,v.anchor.z,floor(p.z)+.5);
                float2 bend=Push(anchor,_GrassPlayer.xyz,_GrassPlayer.w);
                [unroll] for(int i=0;i<6;i++)
                {
                    float age=saturate(1-(_GrassClock-_GrassTrail[i].w)*_GrassBend.y);
                    bend+=Push(anchor,_GrassTrail[i].xyz,age*age*_GrassTrailStrength[i]);
                }
                // Limit overlap between trail samples without a costly per-blade simulation.
                bend=clamp(bend,-1,1);
                float tip=v.color.a*v.color.a;
                float wind=sin(_Time.y*_GrassWind.y+anchor.x*.23+anchor.z*.17+v.anchor.w*6.28)*_GrassWind.x;
                p.xz+=(bend*_GrassBend.z+float2(wind,wind*.55))*tip;
                p.y-=dot(bend,bend)*tip*.12;
                o.vertex=mul(UNITY_MATRIX_VP,float4(p,1)); o.uv=v.uv; o.color=v.color;
                o.plant=float2(frac(v.anchor.w),step(1.5,v.anchor.w));
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.color.rgb=GammaToLinearSpace(o.color.rgb);
                #endif
                UNITY_TRANSFER_FOG(o,o.vertex); return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 texel=tex2D(_MainTex,i.uv);
                fixed3 grassColor=i.color.rgb*lerp(.7,1,texel.r);
                fixed4 c=fixed4(lerp(grassColor,i.color.rgb*texel.rgb,i.plant.y),texel.a);
                clip(c.a-.5); clip(_GrassPatchFade-i.plant.x-.00001);
                c.rgb = EasyCraftWorldLight(c.rgb); UNITY_APPLY_FOG(i.fogCoord,c); return c;
            }
            ENDCG
        }
    }
}
