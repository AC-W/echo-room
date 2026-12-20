// Capture-only monochrome material. The regular scan pass never sees this layer.
Shader "Echo/LastEcho"
{
    Properties
    {
        _Light ("Return", Float) = 0
        _Kind ("Paper / silk / thread / mirror / enamel", Float) = 0
        _Drop ("Jaw", Float) = 0
        _Tear ("Tear", Float) = 0
    }
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Light,_Kind,_Drop,_Tear;
            struct v2f {
                float4 pos:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 p:TEXCOORD1;
                float3 v:TEXCOORD2;
            };
            v2f vert(appdata_base a){
                v2f o;
                o.pos=UnityObjectToClipPos(a.vertex);
                o.n=UnityObjectToWorldNormal(a.normal);
                o.p=a.vertex.xyz;
                o.v=WorldSpaceViewDir(a.vertex);
                return o;
            }
            float hash(float2 p){
                float3 a=frac(p.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p){
                float2 i=floor(p),u=frac(p);
                u=u*u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            float4 frag(v2f i):SV_Target {
                float3 n=normalize(i.n), v=normalize(i.v);
                float3 k=normalize(mul((float3x3)unity_CameraToWorld,float3(-.51,.84,.46)));
                float rim=pow(1-saturate(abs(dot(n,v))),2.5);
                float diff=saturate(dot(n,k)*.82+.18);
                float glint=pow(saturate(dot(n,normalize(v+k))),28);
                float2 p=i.p.xy*10;
                float paper=noise(p*29)*.32+noise(p*77)*.28+noise(p*14)*.4;
                float grain=hash(i.pos.xy);
                float g=.035+.29*diff+.34*rim+.09*glint;
                if(_Kind<.5){
                    float x=abs(p.x),y=p.y;
                    float2 eye=float2((x-.305)*3.83,(y-.062+.044*(x-.3))*6.7);
                    float socket=length(eye);
                    float hollow=smoothstep(.54,1.47,socket+.17*(paper-.5));
                    float stream=noise(float2(p.x*67,y*1.8))+.32*noise(float2(p.x*135,y*9));
                    float ink=saturate((stream-.69)*3)*smoothstep(.13,.39,x)*(1-smoothstep(.39,.57,x))*smoothstep(-1.35,.04,y)*(1-smoothstep(.02,.14,y));
                    float mouth=length(float2((p.x-_Drop*.026)*3.72,(y+.596+.44*_Drop)/(.067+_Drop*.49)));
                    float lips=smoothstep(1.02,1.27,mouth+.096*paper);
                    float temple=smoothstep(.53,.78,x);
                    float light=(.085+.85*diff+.42*rim+.29*glint);
                    g=light*(.66+.59*paper)*lerp(.078,1.,hollow)*(.033+.967*lips)*(1-.79*ink)*(1-.87*temple);
                    g*=smoothstep(-.106,.098,i.p.z*10+max(0,mouth-1.16));
                    if(_Drop>.2 && y<-.56 && mouth<.98)clip(-1);
                    // A last, distorted ring moves from the lips across the paper.
                    float d=length(float2(p.x,y+.55))-.97*_Tear;
                    g+=.12*exp(-abs(d)*48)*hollow;
                }
                else if(_Kind<1.5)g=.012+.045*diff+.23*rim+.09*glint;
                else if(_Kind<2.5)g=.004+.035*diff+.14*glint+.055*rim;
                else if(_Kind<3.5)g=.31+.46*rim+.25*diff;
                else if(_Kind<4.5)g=(.124+.37*diff+.18*rim)*(.66+.58*paper);
                else g=0;
                float2 screen=i.pos.xy/_ScreenParams.xy-.5;
                g=(_Light*g+_Light*.033*(grain-.5))*saturate(1.19-dot(screen,screen)*2.49);
                return float4(g.xxx,1);
            }
            ENDCG
        }
    }
}
