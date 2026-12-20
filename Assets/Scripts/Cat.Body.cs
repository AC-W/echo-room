using UnityEngine;
using static UnityEngine.Mathf;

// Each bone is a rigid, immutable mesh. The sound pass can remember its
// transform without a living tail or paws wobbling inside a previous scan.
public partial class Cat
{
    readonly Transform[] shoulders=new Transform[4], shins=new Transform[4], paws=new Transform[4];
    readonly Transform[] ankles=new Transform[4], ears=new Transform[2], eyes=new Transform[2];
    readonly Transform[] tail=new Transform[12];

    static Transform CatJoint(string label,Transform parent,Vector3 p)
    {
        var t=new GameObject(label).transform;
        t.SetParent(parent,false);
        t.localPosition=p;
        t.gameObject.layer=Layer;
        return t;
    }

    Transform Segment(string label,Material mat,float a,float b,float c)
    {
        var mesh=ProcMesh.SmoothLoft(new[]{P(-.055f,0),P(.12f,0),P(.47f,0),P(.91f,0),P(1.05f,0)},
            new[]{R(a*.63f,a*.65f),R(a,a),R(b,.91f*b),R(c,c),R(c*.62f,c*.65f)},4,18);
        return ProcMesh.Show(label,transform,mesh,mat,Layer);
    }

    void BuildCat(Material mat)
    {
        var tabby=new Material(mat);
        tabby.SetFloat("_Coat",1);
        mat.SetFloat("_Coat",3);
        model=CatJoint("Spine",transform,Vector3.zero);
        // High pelvis and shoulder blades, a soft waist and narrow neck.
        var spine=ProcMesh.SmoothLoft(
            new[]{P(-.079f,0),P(-.042f,.005f),P(.029f,.008f),P(.124f,.001f),P(.213f,-.012f),P(.289f,.011f),P(.354f,.057f),P(.39f,.088f)},
            new[]{R(.037f,.045f),R(.077f,.081f),R(.084f,.09f),R(.069f,.077f),R(.073f,.086f),R(.066f,.074f),R(.049f,.053f),R(.042f,.04f)},6,32);
        ProcMesh.Show("Rib cage",model,spine,tabby,Layer);
        headT=CatJoint("Head",model,P(.39f,.089f));
        var skull=ProcMesh.SmoothLoft(new[]{P(-.071f,0),P(-.052f,.006f),P(-.011f,.008f),P(.03f,.002f),P(.054f,-.013f),P(.067f,-.021f)},
            new[]{R(.028f,.032f),R(.054f,.051f),R(.065f,.058f),R(.053f,.044f),R(.037f,.029f),R(.016f,.017f)},6,32);
        var face=new Material(mat);
        face.SetFloat("_Coat",2);
        var contour=skull.vertices;
        for(int j=0;j<contour.Length;j++)
        {
            Vector3 p=contour[j];
            float f=Exp(-Pow((Abs(p.x)-.028f)/.018f,2)-Pow((p.y-.01f)/.014f,2));
            contour[j].z-=.014f*f*InverseLerp(.01f,.045f,p.z);
        }
        skull.vertices=contour;
        skull.RecalculateNormals();
        ProcMesh.Show("Skull",headT,skull,face,Layer);
        var shine=new Material(mat);
        shine.SetFloat("_Coat",0);
        shine.SetFloat("_EchoGlow",.56f);
        var hair=new Material(shine);
        hair.SetFloat("_EchoGlow",.29f);
        hair.SetFloat("_Cull",0);
        var dark=new Material(shine);
        dark.SetFloat("_EchoGlow",0);
        dark.SetColor("_EchoColor",Color.black);
        var soft=new Material(shine);
        soft.SetFloat("_EchoGlow",.155f);
        var whiskers=new WeddingMesh();
        for(int i=0;i<2;i++){
            float side=i*2-1;
            var ear=ears[i]=CatJoint("Pinna",headT,new Vector3(.038f*side,.038f,-.018f));
            var shell=new WeddingMesh();
            shell.Turn(Vector3.zero,22,0,0,0,(-.018f,.027f,.014f),(.006f,.026f,.013f),(.028f,.019f,.009f),(.057f,.003f,.002f),(.06f,0,0));
            shell.Thread(.0026f,new Vector3(-.022f,0,.01f),new Vector3(0,.056f,.003f),new Vector3(.02f,.009f,.009f));
            shell.Show(ear,"Ear",hair,Layer);
            Part(PrimitiveType.Sphere,ear,new Vector3(0,.014f,.01f),new Vector3(.026f,.051f,.008f),dark);
            // Move lids with the whole eye at a blink. All these shapes need
            // a sound to be seen, including the reflective pupil surround.
            var eye=eyes[i]=CatJoint("Eye",headT,new Vector3(side*.028f,.01f,.055f));
            eye.localRotation=Quaternion.Euler(0,side*25,side*11);
            Part(PrimitiveType.Sphere,eye,P(-.004f,0),new Vector3(.033f,.025f,.019f),dark);
            Part(PrimitiveType.Sphere,eye,Vector3.zero,new Vector3(.026f,.017f,.015f),shine);
            Part(PrimitiveType.Sphere,eye,P(.0065f,0),new Vector3(.008f,.017f,.005f),dark);
            Part(PrimitiveType.Sphere,eye,new Vector3(.003f,.003f,.009f),Vector3.one*.003f,shine);
            Part(PrimitiveType.Sphere,headT,new Vector3(side*.012f,-.021f,.056f),new Vector3(.035f,.029f,.038f),soft);
            for(int j=-3;j<=3;j++){
                float y=-.021f+.0021f*j;
                float length=.107f+.018f*Cos(j*2);
                whiskers.Thread(.00051f,new Vector3(side*.019f,y,.071f),new Vector3(side*.045f,y+.001f*j,.082f),
                    new Vector3(side*.078f,y+.004f*j,.083f),new Vector3(side*length,y+.009f*j-.01f,.072f));
            }
            for(int j=0;j<4;j++)
                whiskers.Thread(.00057f,new Vector3(side*.028f,.024f,.036f),new Vector3(side*(.041f+j*.007f),.061f,.051f));
        }
        whiskers.Show(headT,"Vibrissae",hair,Layer);
        Part(PrimitiveType.Sphere,headT,P(.076f,-.012f),new Vector3(.022f,.012f,.011f),dark);
        Part(PrimitiveType.Sphere,headT,P(.056f,-.034f),new Vector3(.036f,.022f,.023f),soft);
        for(int i=0;i<4;i++){
            bool front=i<2;
            shoulders[i]=Segment(front?"Shoulder":"Haunch",mat,front?.04f:.052f,front?.037f:.047f,front?.019f:.027f);
            shins[i]=Segment("Shin",mat,front?.021f:.028f,front?.018f:.024f,.014f);
            ankles[i]=Segment("Pastern",mat,.016f,.014f,.015f);
            paws[i]=CatJoint("Paw",transform,Vector3.zero);
            Part(PrimitiveType.Sphere,paws[i],P(.008f,.002f),new Vector3(.038f,.028f,.047f),soft);
            for(int k=-1;k<=1;k++)
                Part(PrimitiveType.Sphere,paws[i],new Vector3(.011f*k,-.002f,.025f-.003f*Abs(k)),new Vector3(.014f,.019f,.019f),soft);
        }
        for(int i=0;i<tail.Length;i++){
            float r=.019f-.009f*i/11;
            var section=ProcMesh.Loft(new[]{P(-.23f,0),P(-.07f,0),P(.96f,0),P(1.2f,0)},
                new[]{R(.84f*r,.84f*r),R(r,r),R(.96f*r,.96f*r),R(.85f*r,.85f*r)},18);
            tail[i]=ProcMesh.Show("Tail",transform,section,soft,Layer);
        }
    }

    static void Across(Transform bone,Vector3 start,Vector3 end)
    {
        bone.localPosition=start;
        bone.localRotation=Quaternion.LookRotation(end-start,Vector3.right);
        bone.localScale=new Vector3(1,1,Vector3.Distance(start,end));
    }

    void Animate(float dt)
    {
        float t=Time.time, run=InverseLerp(WalkSpeed,RunSpeed,moveSpeed), k=Clamp01(moveSpeed/WalkSpeed);
        pose=MoveTowards(pose,state==State.Idle && stateTime>.38f ? 1:0,dt*2.4f);
        float lean=pose*29+rear*53;
        float wave=Sin(gait*PI*2);
        model.localRotation=Quaternion.Euler(-lean,0,k*3*wave);
        model.localPosition=new Vector3(.008f*k*wave,.226f-.133f*pose-.024f*rear+.0055f*k*Sin(4*PI*gait)+.002f*Sin(t*3.7f),-.136f-.041f*pose);
        headT.localRotation=Quaternion.Euler(lean*.92f+Sin(t*2)*4,Sin(t*1.68f)*(12-8*k),-wave*k*2);
        float blink=1-.945f*Exp(-Pow((Repeat(t,3.71f)-1.71f)*21,2));
        for(int i=0;i<2;i++){
            eyes[i].localScale=new Vector3(1,blink,1);
            ears[i].localRotation=Quaternion.Euler(run*48-5,(2*i-1)*(22+Sin(2*t+i)*13),-(2*i-1)*(16+run*29+9*Pow(Max(0,Sin(6*t+i)),15)));
        }
        for(int i=0;i<4;i++){
            bool front=i<2;
            float s=i%2==0?-1:1;
            float u=Repeat(gait+(s>0?.5f:0)+(front?0:Lerp(.22f,.49f,run)),1);
            float support=Lerp(.6f,.42f,run), swing=Clamp01((u-support)/(1-support));
            float step=(u<support?.5f-u/support:SmoothStep(-.5f,.5f,swing))*Lerp(.54f,.83f,run)*support*k;
            float lift=Sin(swing*PI)*k;
            Vector3 foot=new Vector3(.052f*s,.014f+lift*(.046f+.049f*run),
                (front?.148f:-.127f)+step+(front?-.084f:.031f)*pose);
            if(front)foot+=new Vector3(.022f*s,i==1?.39f:.29f,i==1?.302f:.16f)*rear;
            Vector3 hip=model.localPosition+model.localRotation*new Vector3(.046f*s,.01f,front?.268f:0);
            Vector3 hock=foot+P(front?-.009f:-.039f,front?.032f:.081f-.047f*pose);
            Vector3 axis=(hock-hip).normalized;
            Vector3 pole=Vector3.ProjectOnPlane(front?Vector3.back:Vector3.forward,axis).normalized;
            float len=front?.117f:.118f;
            Vector3 knee=(hip+hock)*.5f+pole*Sqrt(Max(.0002f,len*len-(hip-hock).sqrMagnitude*.25f));
            Across(shoulders[i],hip,knee);
            Across(shins[i],knee,hock);
            Across(ankles[i],hock,foot);
            paws[i].localPosition=foot;
            paws[i].localRotation=Quaternion.Euler(29*lift,0,0);
        }
        var tip=model.localPosition+model.localRotation*P(-.058f,.017f);
        for(int i=0;i<tail.Length;i++){
            float u=i/11f;
            float a=Lerp(.41f+u*1.47f,.21f*Sin(u*4),run);
            Vector3 axis=new Vector3(Sin(2*t-u*2.8f)*(.13f+u*.4f),Sin(a),-Cos(a));
            axis=Vector3.Lerp(axis,new Vector3(Sin(4.1f*u),-.95f*Exp(-u*4),-Cos(4.1f*u)),pose);
            Vector3 end=tip+axis.normalized*.027f;
            end.y=Max(.02f,end.y);
            Across(tail[i],tip,end);
            tip=end;
        }
    }
}
