using UnityEngine;
using static UnityEngine.Mathf;

public partial class EchoGame
{
    enum Panel { Tape, Phone, Cylinder, Book, Chime, Wheel, Pull }
    Material lineMetal, lineFace;

    // Mount at ear height. A broad interaction collider covers the whole
    // instrument, including its handle. Sound still occludes through the wall.
    void Device(string label,Vector3 p,float yawDeg,Panel kind=Panel.Tape,int index=0)
    {
        if(!lineMetal){
            lineMetal=Tinted(Color.white*.76f);
            lineMetal.SetFloat("_Cull",0);
            lineFace=Tinted(Color.white);
            lineFace.SetFloat("_EchoGlow",.36f);
            lineFace.SetFloat("_Cull",0);
        }
        var t=Group(label,p,yawDeg);
        var hit=t.gameObject.AddComponent<BoxCollider>();
        hit.size=kind switch{
            Panel.Pull=>new(.29f,.49f,.141f),
            Panel.Chime=>new(.56f,1.08f,.31f),
            Panel.Wheel=>new(.72f,.93f,.31f),
            _=>new(.73f,.8f,.24f)
        };
        stations.Add(hit,devices.Count);
        devices.Add(hit);
        var bodywork=new WeddingMesh();
        var trim=new WeddingMesh();
        Vector3 V(float x,float y,float z)=>new(x,y,z);
        if(kind==Panel.Chime || kind==Panel.Book){
            float top=kind==Panel.Chime?.476f:.02f;
            bodywork.Bar(V(0,(top-1.31f)/2,-.112f),.08f,top+1.31f,.1f);
            bodywork.Bar(V(0,-1.23f,-.1f),.29f,.088f,.31f);
        }
        if(kind==Panel.Chime){
            float bottom=-.54f+.178f*index;
            for(int s=-1;s<=1;s+=2){
                bodywork.Bar(V(s*.073f,.384f,-.104f),.024f,.223f,.041f,-s*41);
                trim.Bead(V(s*.152f,.474f,.164f),.011f);
            }
            bodywork.Bar(V(0,.477f,0),.51f,.059f,.33f);
            foreach(int s in new[]{-1,1})bodywork.Thread(.009f,V(s*.066f,.456f,0),V(s*.066f,.285f,.044f));
            bodywork.Turn(V(0,0,.044f),32,0,0,0,(bottom,.104f,.104f),(bottom+.028f,.078f,.078f),(.299f,.078f,.078f),(.302f,0,0));
            for(int j=0;j<=index;j++)trim.Hoop(V(0,.24f-.044f*j,.044f),.08f,.08f,.007f,true);
            trim.Thread(.01f,V(0,bottom,.044f),V(0,bottom-.09f,.044f));
            trim.Bead(V(0,bottom-.09f,.044f),.027f);
        }else if(kind==Panel.Wheel){
            for(int i=-1;i<=1;i+=2){
                bodywork.Thread(.059f,V(0,i*1.68f,-.063f),V(0,i*.06f,-.063f),V(0,0,.074f));
                bodywork.Bar(V(0,i*.32f,-.068f),.194f,.038f,.174f);
            }
            bodywork.Hoop(V(0,0,.129f),.255f,.255f,.026f);
            trim.Hoop(V(0,0,.131f),.237f,.237f,.008f);
            for(int i=0;i<3;i++)bodywork.Bar(V(0,0,.127f),.49f,.028f,.029f,i*60+index*13);
            trim.Bead(V(0,0,.123f),.05f);
            for(int i=0;i<=index;i++)trim.Bar(V(.064f*(i-index*.5f),.421f,.036f),.022f,.102f,.033f);
        }else if(kind==Panel.Pull){
            bodywork.Bar(V(0,0,0),.25f,.48f,.139f);
            trim.Hoop(V(0,.107f,.089f),.073f,.073f,.013f);
            for(int j=-3;j<=3;j++)trim.Bar(V(0,.1f+.012f*j,.094f),.094f,.005f,.017f);
            trim.Bar(V(0,-.115f,.103f),.174f,.082f,.053f);
        }else{
            bodywork.Bar(V(0,0,0),.656f,.66f,.158f);
            for(int i=-1;i<=1;i+=2){
                trim.Bar(V(0,i*.311f,.092f),.636f,.012f,.014f);
                foreach(int j in new[]{-1,1})trim.Bead(V(j*.293f,i*.279f,.09f),.009f);
            }
            if(kind==Panel.Phone){
                bodywork.Thread(.045f,V(.175f,.192f,.144f),V(.235f,.175f,.116f),V(.235f,-.18f,.116f),V(.175f,-.213f,.144f));
                for(int k=-1;k<=1;k++)for(int j=0;j<4;j++)
                    trim.Bar(V(k*.078f-.054f,.05f-j*.078f,.107f),.057f,.052f,.048f);
                for(int k=-2;k<=2;k++)trim.Bar(V(-.054f,.187f+.017f*k,.11f),.22f,.007f,.013f);
                var coil=new Vector3[81];
                for(int i=0;i<coil.Length;i++)coil[i]=V(.192f+.054f*Cos(PI*i/40)+.013f*Sin(i*1.81f),-.235f-.32f*Sin(i*PI/80),.126f+.012f*Cos(i*1.81f));
                bodywork.Thread(.008f,coil);
            }else if(kind==Panel.Tape){
                foreach(int s in new[]{-1,1}){
                    var hub=V(.14f*s,.094f,.107f);
                    trim.Hoop(hub,.121f,.121f,.011f);
                    trim.Hoop(hub,.042f,.042f,.008f);
                    for(int i=0;i<3;i++)bodywork.Bar(hub,.232f,.012f,.018f,i*60);
                }
                trim.Bar(V(0,-.079f,.118f),.431f,.012f,.02f);
                for(int k=-2;k<=2;k++)bodywork.Bar(V(.09f*k,-.201f,.111f),.073f,.087f,.051f);
            }else if(kind==Panel.Cylinder){
                for(int j=-7;j<=7;j++){
                    bodywork.Bar(V(j*.033f,.036f,.096f),.023f,.31f+.009f*j,.029f);
                    trim.Bead(V(j*.033f,.057f*Sin(4*j),.132f),.01f);
                }
                trim.Hoop(V(0,-.201f,.12f),.043f,.043f,.013f);
                trim.Bar(V(.061f,-.195f,.142f),.14f,.021f,.034f);
                trim.Bead(V(.142f,-.19f,.146f),.024f);
            }else{
                for(int i=-1;i<=1;i+=2){
                    bodywork.Bar(V(i*.147f,0,.091f),.276f,.466f,.036f);
                    for(int j=0;j<8;j++)trim.Bar(V(i*.15f,.171f-j*.048f,.114f),.16f+.038f*Sin(4*j),.009f,.008f,i*2);
                }
            }
        }
        bodywork.Show(t,"Housing",lineMetal);
        trim.Show(t,"Raised markings",lineFace);
    }
}
