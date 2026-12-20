Shader "Echo/StillWater" {
    Properties { _Seconds ("Sink", Float)=0 }
    SubShader {
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "../../Shaders/Tenant.cginc"

            float _Seconds;
            struct Out {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float3 n:TEXCOORD1;
                float3 v:TEXCOORD2;
            };
            Out vert(appdata_base a) {
                Out o;
                o.p=a.vertex.xyz;
                float lower=saturate((-o.p.y-.047)*96);
                a.vertex.y-=lower*(.019+.004*sin(36*_Seconds));
                o.n=UnityObjectToWorldNormal(a.normal);
                o.v=WorldSpaceViewDir(a.vertex);
                o.pos=UnityObjectToClipPos(a.vertex);
                float h=o.pos.y/o.pos.w;
                float swell=sin(h*35-_Seconds*14)+.39*sin(h*84+_Seconds*7);
                o.pos.x+=swell*o.pos.w*(.003+.017*smoothstep(.38,1.1,_Seconds));
                return o;
            }
            float4 frag(Out i):SV_Target {
                float3 n=normalize(i.n),v=normalize(i.v);
                float3 key=normalize(mul((float3x3)unity_CameraToWorld,float3(-.58,.72,-.34)));
                float2 uv=i.p.xy*1000;
                float x=abs(uv.x),y=uv.y;
                float grain=TenantNoise(uv*1.7);
                float wet=TenantNoise(uv*.24)*.54+TenantNoise(uv*.08)*.46;
                float light=.11+.54*abs(dot(n,key))+.27*pow(1-saturate(abs(dot(v,n))),3);
                float spec=pow(saturate(abs(dot(n,normalize(v+key)))),24);
                float skin=light*(.29+.62*wet+.21*grain)+.42*spec*wet;
                float2 eye=float2(x-31.5,y-8+(x-29)*.06);
                float lid=length(eye/float2(16,7.7))+.06*grain;
                skin*=.023+.977*smoothstep(.86,2.7,lid+.25*wet);
                float iris=length(eye-float2(1.4,2.8));
                float pale=(.33+.33*grain+.3*wet)*(1-smoothstep(5.4,6.3,iris));
                pale*=.44+.56*smoothstep(1.8,2.2,iris);
                skin+=pale*(1-smoothstep(.69,.95,lid))+.36*exp(-abs(lid-.97)*32)*step(0,eye.y);
                float run=TenantNoise(float2(x*1.24+sin(y*.09)*.76,y*.041));
                skin*=1-.79*smoothstep(.57,.8,run)*step(y,1)*exp(-abs(x-31)*.036);
                float mouth=length(float2(x*.041,(y+60+.006*x*x)*.071))+.08*wet;
                skin*=smoothstep(.94,1.23,mouth);
                skin+=.31*exp(-abs(mouth-1.08)*20)*grain;
                float2 q=i.pos.xy/_ScreenParams.xy-.5;
                float t=_Seconds;
                float caustic=sin(32*q.y+7*t+3*TenantNoise(q*8+float2(t,0)));
                float lightBand=.54+.37*caustic+.23*wet;
                float edge=1-smoothstep(.13,.53,length(q*float2(1,.67)));
                float surface=1-smoothstep(.47,.54,q.y+.016*caustic+.68*smoothstep(.62,1.54,t));
                float g=(skin*lightBand+.04*TenantHash(i.pos.xy))*edge*surface*(1-smoothstep(.62,1.43,t));
                return float4(g.xxx,1);
            }
            ENDCG
        }
    }
}
