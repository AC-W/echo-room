using UnityEngine;
using static UnityEngine.Mathf;

public partial class Monster
{
    bool bride;
    readonly Transform[] sleeves = new Transform[2], wrists = new Transform[2], ribbons = new Transform[2];

    // The bride only knows the two bell locations. An incorrect reply breaks
    // the truce and sends her to the sounding stand, even if the player fled.
    public void InviteBride()
    {
        moveSpeed=0;
        path=null;
        Enter(State.Search,3);
    }

    public void ReleaseBride()
    {
        breath=0;
        nextBreath=Time.time+3;
        Enter(State.Search,3);
    }

    public void HuntBell(Vector3 at)
    {
        checkedSpots.Clear();
        previousStep=Vector3.zero;
        lastNoise=goal=at;
        lastHeard=Time.time;
        goalLoudness=1;
        rushUntil=Time.time+5;
        Replan();
        Enter(State.Investigate,40);
        game.PlaySfx(game.Lament,headT.position,.73f,.03f,.84f);
    }

    static Vector3 V(float x,float y,float z=0)=>new(x,y,z);

    // The same comb and pendant chains surround the throat during capture.
    public static void Crown(Transform parent,Material mat,float size)
    {
        var m=new WeddingMesh();
        m.Hoop(V(0,.113f),.195f,.166f,.017f,true);
        m.Hoop(V(0,.147f),.20f,.175f,.009f,true);
        m.Hoop(V(0,.224f,.102f),.072f,.072f,.009f);
        m.Bead(V(0,.224f,.112f),.033f);
        m.Thread(.009f,V(0,.27f,.107f),V(0,.35f,.09f));
        m.Bead(V(0,.36f,.09f),.019f);
        foreach(float s in new[]{-1f,1f}){
            for(int j=0;j<5;j++){
                float u=j*.25f;
                Vector3 tip=V(s*(.12f+.226f*u),.363f-.145f*u,-.043f);
                m.Thread(.008f,V(.067f*s,.135f,.141f),V(s*(.12f+.141f*u),.21f,.075f),tip);
                m.Bead(tip,.014f);
            }
            m.Thread(.012f,V(.12f*s,.13f,.072f),V(s*.3f,.16f),V(s*.414f,.145f,-.083f));
            for(int j=0;j<4;j++){
                float x=s*(.235f+.048f*j);
                Vector3 a=V(x,.148f,-.02f*j);
                Vector3 b=V(x,-.31f+.087f*j,-.026f*j);
                m.Thread(.0035f,a,b);
                for(int k=0;k<5;k++)m.Bead(Vector3.Lerp(a,b,k*.2f),.0085f);
                m.Bead(b,.017f);
                m.Turn(b,8,0,0,0,(-.102f,.019f,.019f),(-.027f,.009f,.009f),(0,.004f,.004f));
            }
        }
        var t=m.Show(parent,"Phoenix comb",mat,Layer);
        t.localScale=Vector3.one*size;
    }

    void BuildBride(Material silk)
    {
        bride=true;
        name="The Unanswered Bride";
        silk.SetFloat("_Cull",0);
        var braid=new Material(silk);
        braid.SetFloat("_EchoGlow",.3f);
        braid.SetColor("_EchoColor",Color.white);
        var shadow=new Material(silk);
        shadow.SetColor("_EchoColor",Color.white*.38f);
        model=Joint(transform,"Procession");
        upper=Joint(model,"Waist");
        headT=Joint(upper,"Veiled head",V(0,.6f,.044f));
        // Rigid sections articulate about joints. Never deform a mesh stored
        // in the command buffer for a wave that already hit the bride.
        var gown=new WeddingMesh();
        gown.Turn(Vector3.zero,96,16,.064f,.049f,(-1.02f,.425f,.34f),(-.98f,.412f,.33f),
            (-.79f,.36f,.31f),(-.46f,.27f,.236f),(-.22f,.218f,.185f),(-.09f,.183f,.149f),
            (.035f,.15f,.126f),(.216f,.207f,.161f),(.322f,.239f,.145f),(.39f,.203f,.135f),
            (.43f,.077f,.082f),(.61f,.066f,.076f));
        gown.Show(upper,"Pleated wedding robe",silk,Layer);
        var trim=new WeddingMesh();
        for(int j=-3;j<=3;j++){
            float x=j*.038f;
            trim.Thread(.005f,V(x,0,.129f),V(1.38f*x,-.4f,.228f-x*x*4),V(x*2.25f,-.94f,.351f-7*x*x));
        }
        foreach(float s in new[]{-1f,1f}){
            trim.Thread(.012f,V(s*.082f,.424f,.079f),V(s*.036f,.34f,.15f),V(-s*.137f,.167f,.124f),V(-s*.15f,.085f,.072f));
            trim.Hoop(V(0,s*.031f),.171f,.143f,.011f,true);
            trim.Hoop(V(.045f*s,-.027f,.158f),.046f,.024f,.006f);
            trim.Thread(.009f,V(0,0,.164f),V(.099f*s,-.179f,.178f),V(.116f*s,-.287f,.189f));
        }
        trim.Show(upper,"Crossed collar and frog fastenings",braid,Layer);
        var veil=new WeddingMesh();
        veil.Turn(V(0,0,0),84,12,.067f,.041f,(-.317f,.235f,.214f),(-.28f,.23f,.209f),
            (-.091f,.191f,.18f),(.111f,.174f,.15f),(.153f,.13f,.12f),(.185f,.004f,.004f));
        veil.Show(headT,"Paper veil",shadow,Layer);
        var edge=new WeddingMesh();
        edge.Happiness(V(0,-.083f,.209f),.205f);
        for(int i=-6;i<=6;i++){
            float a=i*PI/13;
            Vector3 end=V(Sin(a)*.247f,-.31f+.042f*Sin(a*3),Cos(a)*.221f);
            edge.Thread(.0032f,V(.177f*Sin(a),.113f,.16f*Cos(a)),V(.201f*Sin(a),-.12f,.192f*Cos(a)),end);
            edge.Bead(end,.009f);
        }
        edge.Show(headT,"Embroidered veil",braid,Layer);
        Crown(headT,braid,1);

        for(int i=0;i<2;i++){
            float s=i==0?-1:1;
            sleeves[i]=Joint(upper,"Sleeve",V(.211f*s,.32f));
            var arm=new WeddingMesh();
            arm.Turn(Vector3.zero,48,8,.072f,.025f,(-.655f,.177f,.154f),(-.58f,.168f,.151f),
                (-.365f,.094f,.113f),(-.206f,.103f,.116f),(-.019f,.116f,.129f),(.076f,.041f,.041f));
            arm.Show(sleeves[i],"Water sleeve",silk,Layer);
            var cuff=new WeddingMesh();
            for(int j=0;j<3;j++)cuff.Hoop(V(0,-.62f+j*.028f),.179f,.162f,.007f,true);
            cuff.Show(sleeves[i],"Brocade",braid,Layer);
            wrists[i]=Joint(sleeves[i],"Knocking hand",V(0,-.619f));
            Bone(wrists[i],silk,new[]{V(0,.1f),V(0,0),V(s*.031f,-.112f,.048f),V(s*.029f,-.18f,.08f)},.064f,.037f,.058f,.042f);
            for(int j=-2;j<=2;j++){
                float x=.024f*j*s,y=-.474f+.045f*Abs(j);
                Bone(wrists[i],silk,new[]{V(x+s*.026f,-.145f,.06f),V(x*1.5f+s*.035f,y*.67f,.13f),
                    V(x*1.84f,y,.18f),V(x*1.67f,y-.024f,.24f)},.02f,.013f,.008f,.001f);
            }
            ribbons[i]=Joint(headT,"Unbound hair",V(.139f*s,-.038f,-.106f));
            for(int j=0;j<6;j++){
                float x=s*.023f*j;
                Bone(ribbons[i],shadow,new[]{V(x*.31f,0),V(x+.075f*s,-.287f,-.081f),
                    V(x+s*.109f,-.7f,-.14f),V(x+s*.173f,-1.1f-j*.073f,-.259f)},.037f,.032f,.016f,.001f);
            }
        }
        AnimateBride(0);
    }

    void AnimateBride(float dt)
    {
        gait+=dt*(1.51f+moveSpeed*3);
        float rush=Clamp01(moveSpeed/2);
        bool listen=game.BrideCalling || Waiting || state==State.Search;
        float fold=Physics.SphereCast(transform.position+Vector3.up*1.33f,.17f,Vector3.up,out _,1,AvoidMask)?1:0;
        duck=MoveTowards(duck,fold,dt*4);
        upper.localPosition=V(.028f*Sin(gait),1.161f+.036f*Sin(1.47f*gait)-.121f*duck,0);
        upper.localRotation=Quaternion.Euler(4+16*rush,0,3*Cos(gait));
        var target=Quaternion.Euler(listen?-11:12,-13*Sin(gait*.58f),listen?54:-9+7*Sin(gait));
        headT.localRotation=Quaternion.Slerp(headT.localRotation,target,dt*6);
        for(int i=0;i<2;i++){
            float s=i==0?-1:1;
            sleeves[i].localRotation=Quaternion.Euler(-19-69*rush+s*11*Sin(gait),s*9,s*(19+14*rush+(listen?25:0)));
            wrists[i].localRotation=Quaternion.Euler(12+23*Sin(gait+s),0,s*7);
            ribbons[i].localRotation=Quaternion.Euler(7+24*rush+s*7*Sin(gait),0,s*8);
        }
    }
}
