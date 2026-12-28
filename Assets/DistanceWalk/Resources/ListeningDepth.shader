Shader "Hidden/Distance/ListeningDepth" {
    Properties { _MainTex("Source",2D)="white"{} }
    SubShader {
        Pass {
            Cull Off ZTest Always ZWrite Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // Bearing (turns), camera offset, foreground and background envelopes.
            float4 _Field;
            float4 _Scene; // breath, width in design units, hint side, hint strength
            float _Focus,_AmbientOnly;
            float4 _Local, _Away, _Wash;

            float dust(float2 uv, float count, float radius) {
                float2 key=floor(uv);
                key.x=key.x-floor(key.x/count)*count;
                float3 seed=frac(key.xyx*float3(.1031,.1030,.0973));
                seed+=dot(seed,seed.yzx+33.33);
                seed=frac((seed.xxy+seed.yzz)*seed.zyx);
                float2 delta=frac(uv)-.2-.60*seed.xy;
                float size=radius*(.54+.46*seed.z);
                return exp2(-dot(delta,delta)/(size*size))*(.32+.68*seed.z);
            }
            float4 frag(v2f_img i):SV_Target {
                float2 p=float2((i.uv.x-.5)*_Scene.y,(1-i.uv.y)*_Wash.y-_Wash.z);
                if(_AmbientOnly>.5){
                    float2 xy=(i.uv-float2(.5,.5))*float2(_Wash.w,_Wash.y);
                    float d=length(xy)/(.5*length(float2(_Wash.w,_Wash.y)));
                    float w=smoothstep(0,1,_Wash.x);
                    float front=w*1.52-.26-d,wet=smoothstep(-.24,.24,front);
                    float3 tint=lerp(_Local.rgb,_Away.rgb,wet);
                    float2 side=(p-float2(_Scene.z*187,0))/float2(58,90);
                    float3 col=float3(.009,.013,.024)+tint*(.015+.05*exp2(-d*d*5)+.028*wet);
                    col+=_Away.rgb*.11*exp2(-front*front*47)*sin(w*3.14159265);
                    col+=lerp(tint,1,.45)*(.39*_Scene.w*exp2(-dot(side,side))+.1*_Focus*exp2(-dot(p,p)*.0004));
                    return float4(col,1);
                }
                float u=p.x/255;
                float angle=_Field.x*6.2831853+atan(u);
                float slide=_Field.y*rsqrt(1+u*u);
                float farA=angle+.25*slide;
                float nearA=angle+slide;
                float h=p.y-56*u*u;
                float back=h+33+16*sin(5*farA)+7*cos(12*farA)+_Scene.x*2;
                float mid=h+5+20*cos(5*angle+.8)+9*sin(9*angle);
                float front=h-32+17*sin(6*nearA+1)+7*cos(13*nearA)-_Scene.x*2;
                float nearMask=smoothstep(-4,3,front);
                float farLight=exp2(-abs(back)*.12)*.17+exp2(-abs(back)*.025)*.095;
                farLight*=1-.88*smoothstep(-1,2,mid);
                float ridge=exp2(-abs(mid)*.59)*.22+exp2(-abs(mid)*.049)*.13;
                float glow=(_Field.w*farLight+_Field.z*ridge)*(1-.91*nearMask);
                glow+=_Field.z*(.14*exp2(-abs(front)*.21)+.058*exp2(-abs(front)*.037));
                // Cylindrical grain coordinates wrap exactly once around the listener.
                float y=max(h+36,0);
                float fog=exp2(-abs(h-10)*.017);
                float fine=dust(float2(farA*53.47606,log2(1+y*.025)*23),336,.128);
                float soft=dust(float2(nearA*15.278875,h*.044),96,.235);
                glow+=_Field.z*(fine*.57*smoothstep(0,32,y)+soft*.19)*fog;
                glow+=.033*fog*_Field.w;
                // Normalise the moving front in screen space, independent of orientation.
                float2 screen=(i.uv-float2(.5,.5))*float2(_Wash.w,_Wash.y);
                float radius=length(screen)/(.5*length(float2(_Wash.w,_Wash.y)));
                float progress=smoothstep(0,1,_Wash.x);
                float frontDistance=progress*1.52-.26-radius;
                float wet=smoothstep(-.24,.24,frontDistance);
                float wave=exp2(-frontDistance*frontDistance*47)*sin(progress*3.14159265);
                float3 tint=lerp(_Local.rgb,_Away.rgb,wet);
                float field=glow*(1+.058*_Scene.x)*(1-smoothstep(137,212,abs(p.y)));
                float3 col=float3(.009,.013,.019)+tint*(field+.026+.055*exp2(-radius*radius*4)+.04*wet);
                col+=_Away.rgb*wave*.155;
                float2 guide=(p-float2(_Scene.z*187,0))/float2(58,90);
                float2 approach=p/float2(60,12);
                col+=lerp(_Local.rgb,1,.45)*(.39*_Scene.w*exp2(-dot(guide,guide))+.32*_Focus*exp2(-dot(approach,approach)));
                return float4(col,1);
            }
            ENDCG
        }
    }
}
