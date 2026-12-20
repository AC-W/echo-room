using UnityEngine;
using static UnityEngine.Mathf;

// The Tenant wears an ordinary collared shirt. His sleeves stop much too
// early. When listening he offers one ear and holds his hands perfectly still.
public partial class Monster
{
    bool tenant;
    readonly AudioClip[] whispers=new AudioClip[4];
    readonly Transform[] forearms=new Transform[2], shirtSleeves=new Transform[2], palms=new Transform[2];
    Transform collar;

    void BuildTenant(Material mat)
    {
        tenant=true;
        for(int i=0;i<whispers.Length;i++)whispers[i]=Resources.Load<AudioClip>("Broadcast/Breath"+i);
        name="The Tenant";
        model=Joint(transform,"Standing figure");
        upper=Joint(model,"Dress shirt");
        var shirt=new WeddingMesh();
        shirt.Turn(Vector3.zero,56,13,.028f,.016f,(-.59f,.184f,.118f),(-.45f,.161f,.122f),
            (-.33f,.131f,.109f),(-.22f,.15f,.115f),(-.1f,.229f,.129f),(.002f,.242f,.091f),
            (.06f,.09f,.07f),(.064f,.074f,.051f));
        for(int j=0;j<6;j++)shirt.Bead(new Vector3(0,-.044f-j*.082f,j==0?.107f:j<3?.128f:.115f),.008f);
        shirt.Thread(.006f,new Vector3(-.015f,.016f,.093f),new Vector3(-.015f,-.132f,.133f),
            new Vector3(-.015f,-.34f,.114f),new Vector3(-.015f,-.51f,.117f));
        shirt.Show(upper,"Unbuttoned cotton",mat,Layer);
        collar=Bone(model,mat,new[]{Vector3.zero,PalmPoint(.42f),Vector3.forward},.081f,.049f,.067f);
        headT=Joint(model,"Listening");
        var faceMat=new Material(mat);
        faceMat.SetFloat("_EchoGlow",.18f);
        faceMat.SetFloat("_Tenant",1);
        var face=TenantFace.Sculpt();
        ProcMesh.Show("Fixed smile",headT,face,faceMat,Layer);
        headT.localScale=Vector3.one*1.12f;
        for(int i=0;i<2;i++)
        {
            float s=i*2-1;
            shirt=new WeddingMesh();
            shirt.Bar(new Vector3(.067f*s,.014f,.084f),.07f,.152f,.023f,33*s);
            shirt.Show(upper,"Collar",mat,Layer);
            shirtSleeves[i]=Bone(model,mat,new[]{Vector3.zero,PalmPoint(.085f),PalmPoint(.5f),PalmPoint(.95f),Vector3.forward},
                         .076f,.084f,.062f,.05f,.056f);
            forearms[i]=Bone(model,mat,new[]{Vector3.zero,PalmPoint(.24f),PalmPoint(.82f),Vector3.forward},.046f,.051f,.024f,.026f);
            palms[i]=Joint(model,"Listening hand");
            Bone(palms[i],mat,new[]{Vector3.zero,Vector3.down*.077f,Vector3.down*.133f},.028f,.047f,.036f);
            for(int j=-2;j<3;j++)
            {
                float len=.17f-.013f*j*j;
                Vector3 tip=new Vector3(s*j*.018f,-.107f+.009f*Abs(j),0);
                Bone(palms[i],mat,new[]{tip,tip+new Vector3(s*j*.009f,-len*.58f,.019f),
                    tip+new Vector3(s*j*.014f,-len,.007f),tip+new Vector3(s*j*.015f,-len-.023f,-.019f)},.011f,.009f,.007f,.003f);
            }
            proximal[i]=Bone(model,mat,new[]{Vector3.zero,PalmPoint(.22f),PalmPoint(.88f),Vector3.forward},.09f,.094f,.055f,.059f);
            distal[i]=Bone(model,mat,new[]{Vector3.zero,PalmPoint(.26f),PalmPoint(.94f),Vector3.forward},.061f,.064f,.041f,.045f);
            feet[i]=Joint(model,"Shoes");
            Bone(feet[i],mat,new[]{Vector3.back*.046f,Vector3.zero,Vector3.forward*.137f,Vector3.forward*.213f},.038f,.059f,.053f,.031f);
        }
        AnimateTenant(0);
    }

    static Vector3 PalmPoint(float z)=>Vector3.forward*z;

    void AnimateTenant(float dt)
    {
        float k=Clamp01(moveSpeed/.83f);
        gait+=moveSpeed*dt*5.8f;
        float phase=Sin(gait);
        bool low=Physics.SphereCast(transform.position+Vector3.up*1.15f,.12f,Vector3.up,out _,1.16f,AvoidMask);
        if(low && duck<.01f)stoops++;
        duck=MoveTowards(duck,low?1:0,dt*5);
        float lean=Max(duck,Hunting?.92f:Waiting?.16f:.03f);
        Vector3 hips=new Vector3(.024f*phase*k,1.041f-.11f*lean+.026f*k*Abs(phase),-.041f);
        upper.localRotation=Quaternion.Euler(9+lean*46,phase*5*k,Waiting?-12:4);
        upper.localPosition=hips+upper.localRotation*Vector3.up*.494f;
        float still=Waiting || state==State.Dormant?1:0;
        Vector3 ear=upper.localPosition+new Vector3(-.063f*still,.25f-lean*.068f,.15f+lean*.089f);
        Span(collar,upper.localPosition,ear+Vector3.back*.076f);
        headT.localPosition=ear+Vector3.forward*.039f;
        // No sight check. The neck twists towards the last sound, even if the
        // player has already gone through another door.
        Vector3 localNoise=transform.InverseTransformPoint(lastNoise)-ear;
        float turn=Time.time-lastHeard<3?Clamp(Atan2(localNoise.x,localNoise.z)*Rad2Deg,-57,57):0;
        headT.localRotation=Quaternion.Slerp(headT.localRotation,
            Quaternion.Euler(9+lean*-14,turn,still*48-lean*24+17),dt==0?1:dt*15);
        for(int i=0;i<2;i++){
            float s=i*2-1;
            Vector3 foot=new Vector3(s*.12f,.048f+Max(0,phase*s)*k*.086f,s*(.065f+Cos(gait)*.296f*k));
            Vector3 hip=hips+Vector3.right*s*.087f;
            Vector3 knee=(hip+foot)*.5f+Vector3.forward*(.081f+.24f*lean+.066f*Max(0,phase*s)*k);
            Span(proximal[i],hip,knee);
            Span(distal[i],knee,foot);
            feet[i].localPosition=foot;
            var shoulder=upper.localPosition+upper.localRotation*new Vector3(.189f*s,-.07f,0);
            var elbow=shoulder+new Vector3(s*(.086f+.13f*lean),-.445f+.14f*lean,-.118f-.071f*k*s*phase);
            var wrist=elbow+new Vector3(.014f*s,-.43f+.34f*lean,.095f+.39f*lean-.116f*k*s*Cos(gait));
            Span(shirtSleeves[i],shoulder,elbow);
            Span(forearms[i],elbow,wrist);
            palms[i].localPosition=wrist;
            palms[i].localRotation=Quaternion.Euler(-53*lean,s*27,s*(7+lean*17));
        }
    }
}
