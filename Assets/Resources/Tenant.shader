Shader "Echo/Tenant"
{
    Properties {
        _Bite ("Whisper", Float)=0
        _Return ("Light", Float)=1
    }
    SubShader
    {
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "../Shaders/Tenant.cginc"
            float _Bite,_Return;
            struct varyings {
                float4 pos:SV_POSITION;
                float3 n:TEXCOORD0;
                float3 p:TEXCOORD1;
                float3 v:TEXCOORD2;
            };
            varyings vert(appdata_base a) {
                varyings o;
                o.p=a.vertex.xyz;
                a.vertex.y-=_Bite*.004*saturate((-a.vertex.y-.047)*80);
                o.pos=UnityObjectToClipPos(a.vertex);
                o.n=UnityObjectToWorldNormal(a.normal);
                o.v=WorldSpaceViewDir(a.vertex);
                return o;
            }
            float4 frag(varyings i):SV_Target {
                float3 view=normalize(i.v), n=normalize(i.n);
                float3 key=normalize(mul((float3x3)unity_CameraToWorld,float3(.63,-.44,.46)));
                float rim=1-saturate(abs(dot(n,view)));
                float light=.078+.77*saturate(.22+dot(n,key)*.78)+.28*rim*rim;
                light+=.22*pow(saturate(dot(n,normalize(view+key))),32);
                float skin=TenantSkin(i.p,light,_Bite);
                float2 q=i.pos.xy/_ScreenParams.xy-.5;
                float vignette=saturate(1.29-dot(q,q)*3.5);
                float g=_Return*(skin+.042*(TenantHash(i.pos.xy)-.5))*vignette;
                return float4(g.xxx,1);
            }
            ENDCG
        }
    }
}
