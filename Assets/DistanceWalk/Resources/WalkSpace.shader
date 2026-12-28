Shader "Hidden/Distance/WalkSpace" {
    SubShader {
        Pass {
            ZWrite Off ZTest Always Cull Off Blend One One
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex project
            #pragma fragment shade
            #include "UnityCG.cginc"
            float4 _View, _Motion, _Source, _Style, _Local, _Away;
            struct Input { float4 vertex:POSITION; float3 seed:NORMAL; float2 uv:TEXCOORD0; };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 light:TEXCOORD1; };
            Output project(Input v){
                float3 seed=v.vertex.xyz,q=v.seed;
                float2 local=v.uv,p=0,streak=0;
                float t=_Motion.z,k=_Motion.w,pan=_Motion.x,cam=_Motion.y;
                float level=1,soft=0;
                int mode=(int)_Style.x;
                if(mode==1 || mode==4 || mode==5){
                    float u=seed.x-.5,b=seed.y-1,L=seed.y*1.77;
                    float a=local.x*.82,theta=pan+a,d=a-_Source.z;
                    float z=cos(a),f=326/z;
                    p.x=f*(sin(a)-cam/(3.8-b*2.15));
                    if(mode==1){
                        float m=t*.14;
                        float wave=.13*sin(theta*3+L+m+u*1.9)+.052*sin(theta*7-m*.83+u*3.1)+.055*cos(4*theta+m+L);
                        float idle=wave+u*(.21+.11*sin(5*theta+L-m))+.045*b;
                        float ph=u*1.35+b*2.08,beat=t*.45,w=sin(d);
                        float lockY=sin(4.35*w)*(.196*cos(ph+beat*.58)+.078*sin(ph-beat*.42))
                            +sin(8.7*w)*.042*sin(ph*1.6+beat)+w*.12*sin(ph+beat*.26)+.024*u+.006*b;
                        p.y=lerp(idle*f,lockY*f+_Source.y,k);
                        p.x+=k*(_Source.x-326*tan(_Source.z));
                        level=(.24+.76*pow(abs(cos(u*3.14159)),2))*(.070+.062*(1-abs(b)));
                        level*=lerp(1,.58+1.35*pow(saturate(.5+.5*cos(u*16-t*.53+L)),4),k);
                    }else if(mode==5){
                        float side=seed.y==1?-1:1;
                        float r=1.6+seed.x*seed.x*22;
                        float h=1.04+.16*cos(theta*5+seed.x*5+side*t*.14)+.055*sin(13*theta-seed.x*7+t*.14);
                        float ph=t*.47-seed.x*8;
                        float answer=1+.39*(cos(d*5)*sin(ph)+.44*sin(9*d)*cos(ph))+.11*side*sin(ph+d*6);
                        p.y=side*f*lerp(h,answer,k)/r+k*_Source.y;
                        level=seed.y==2?0:.14*lerp(1,.5+1.75*pow(saturate(.5+.5*sin(ph)),5),k);
                    }else{
                        // Vertical strands are attached to the same angle while turning.
                        a=6.283185*seed.z-pan;float depth=cos(a);
                        float ph=t*.5+sin(a-_Source.z)*10;
                        float y=local.x*(128+q.z*114);
                        p.x=326*(sin(a)-cam/(1+q.x*5))/max(.35,depth)+k*23*sin(ph+y*.022);
                        p.y=y+110*(q.y-.5)+lerp(47*sin(seed.z*25+t*.08),_Source.y+54*sin(ph),k);
                        level=step(.4,depth)*(.28+.52*q.x)*pow(saturate(1-abs(local.x)),2);
                        level*=lerp(1,.4+1.9*pow(saturate(.5+.5*cos(ph)),3),k);
                    }
                    if(mode==4)p.x+=local.y*1.04;
                    else p.y+=local.y*1.08;
                }else{
                    float a=seed.x*6.283185,phi=a-pan;
                    float r=1.22+5.9*seed.y,phase=q.x*6.283185+t*.14;
                    float height=seed.z*(1.15+1.6*q.y)+.42*sin(a*4+seed.y*3+t*.08)+.22*cos(a*9+seed.y*6-t*.05);
                    float band=floor(q.z*2.999)-1,bend=4.4*sin(phi-_Source.z)+t*.21+band*1.82;
                    if(mode==3){
                        float orbit=t*(.19+.09*seed.y)+q.x*6.283185;
                        r=lerp(r,3.55+(.24+q.y*q.y*q.y*1.65)*cos(orbit),k);
                        phi+=k*.089*sin(orbit);
                        height=2.45*seed.z+.21*cos(4*a+t*.14)+k*.29*cos(orbit);
                    }
                    if(mode==2){
                        phi+=k*.067*sin(bend);
                        height=lerp(1.75*seed.z+.2*cos(4*a+t*.14),r*(.24*cos(bend)+band*.13+.11*seed.z+.038*sin(phase)),k);
                    }
                    if(mode==6){
                        float d=phi-_Source.z,ph=t*.33+band*2.094;
                        float flow=.116*sin(d*5+ph)*sin(d*3)+.09*band*cos(4*d-ph*.52);
                        height=lerp(height*.17+.32*(.5-seed.y),r*(flow+.016*seed.z),k);
                        level+=k*(.3+1.6*pow(saturate(.5+.5*cos(d*14-ph*2)),4));
                    }
                    if(mode==7){
                        float wave=length(float2(r*sin(phi-_Source.z),r*cos(phi-_Source.z)-4))*5.25-t*.79;
                        height=lerp(.59+height*.056,.59+.13*sin(wave)+.026*seed.z,k);
                        level=lerp(1,.38+4.3*pow(saturate(.5+.5*cos(wave)),5),k);
                    }
                    float3 world=float3(r*sin(phi)-cam,height,r*cos(phi));
                    if(mode==0 && q.y>.19){
                        float lane=q.z>.5?1:-1;
                        float radius=.28+1.74*seed.y+.22*seed.z;
                        float orbit=q.x*6.283185+t*lane*(.083+.053/(radius+.32));
                        float c=cos(orbit),s=sin(orbit);
                        float xx=radius*c,zz=3.45+radius*s*.83;
                        float weight=k*smoothstep(.35,.83,cos(phi-_Source.z));
                        float3 dest=float3(xx+zz*_Source.x/326,radius*(s*.31+c*lane*.32)+.078*seed.z+zz*_Source.y/326,zz);
                        world=lerp(world,dest,weight);
                        level+=weight*(.12+.92*pow(saturate(.5+.5*c),4));
                        streak=float2(-s,.31*c-lane*.32*s)*radius*weight*step(.52,frac(seed.y*61+q.x*29));
                    }
                    float z=max(.4,world.z);
                    p=world.xy*326/z;
                    float def=saturate(abs(1/z-1/3.5)*3.2);
                    if(mode==2){
                        float spin=lerp(a+q.x*1.73+.68*sin(t*.12),-atan(1.05*sin(bend))+.12*(q.y-.5)+3.14159*floor((a+q.x*1.73)/3.14159+.5),k);
                        float tilt=lerp(q.z*3.14159+.14*sin(t*.14+a),.95+.88*sin(bend)+.17*sin(t*.5+q.y*4),k);
                        float2 v2=local*float2(cos(tilt),.36-.16*k)*min(122,326*(.045+.33*q.y*q.y)/z);
                        p+=float2(v2.x*cos(spin)-v2.y*sin(spin),v2.y*cos(spin)+v2.x*sin(spin));
                        level=(.48+.65*q.x)*(.61+1.1*pow(abs(sin(tilt+t*.063)),5))/(1+.45*def);
                    }else if(mode==3){
                        def*=lerp(1,.06+1.6*pow(abs(q.y),3),k);
                        float size=min(122,1.7+(1.8+def*46)*(.15+q.z*q.z)*(.6+1/z));
                        p+=local*size;level=(.18+.82*q.y)*(.8+.2*sin(phase));soft=saturate(size/8);
                    }else{
                        soft=def*(1-.5*k);
                        float size=1.12+2.35*pow(abs(q.x),6)+soft*5.8;
                        if(frac(seed.x*37+q.z*11+seed.y*13)<.075){
                            // A sparse second scale of the same volume provides diffuse light.
                            p+=local*float2(93,mode==0?81:44);
                            level=(mode==0?.009:.006)*(.5+.5*q.z)*smoothstep(.42,.88,world.z);soft=2;
                        }else{
                            float stretch=length(streak);
                            float2 axis=stretch>.001?streak/max(.001,stretch):float2(1,0);
                            p+=axis*local.x*(size+stretch*3.1)+float2(-axis.y,axis.x)*local.y*size;
                            level*=(.065+.61*q.z*q.z)*(.78+.22*sin(t*.43+phase+a*3));
                        }
                        if(mode==6)level*=.52;
                        if(mode==7)level*=.78;
                    }
                    level*=smoothstep(.42,.88,world.z);
                }
                float2 xy=(p+_View.zw)/_View.xy;
                float radius=length((xy-.5)*_View.xy)/(.5*length(_View.xy));
                float front=smoothstep(0,1,_Source.w)*1.52-.26-radius;
                float3 ink=lerp(_Local.rgb,_Away.rgb,smoothstep(-.24,.24,front));
                level*=1-smoothstep(.29,.5,abs(xy.y-.52));
                Output o;
                o.pos=float4(xy*float2(2,-2)+float2(-1,1),.5,1);
                o.uv=local;o.light=float4(ink*level*_Style.y,soft);return o;
            }
            half4 shade(Output i):SV_Target {
                float2 p=i.uv;float r=dot(p,p);float s=i.light.a;
                float l=0;
                int mode=(int)_Style.x;
                if(mode==1||mode==4||mode==5)l=saturate(1-abs(p.y));
                else if(mode==3)l=lerp(exp2(-r*4),(.075+.095*exp2(-100*(r-.76)*(r-.76)))*(1-smoothstep(.76,1,r)),s);
                else if(mode==2){
                    float edge=p.y-.19*p.x;
                    float h=(1-p.x)*.44;
                    l=step(abs(edge),h)*(.19+.52*smoothstep(.85,1,edge/max(.001,h)));
                }else if(s>1.5)l=exp2(-r*6);
                else l=exp2(-r*(8+5*s))*(1-.86*s)+.06*exp2(-r*4);
                return half4(i.light.rgb*l,0);
            }
            ENDCG
        }
    }
}
