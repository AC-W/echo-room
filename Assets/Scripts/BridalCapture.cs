using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

// A private capture layer on the same camera as the original death sequence.
// The contact frame and stereo cue share a zero-time cut.
sealed class BridalCapture
{
    const int Layer = 29;
    readonly Transform root, veil, mask, lower, enamel;
    readonly Transform[] shards = new Transform[2];
    readonly Material[] surface = new Material[6];
    readonly Mesh face;
    readonly Vector3[] rest, open, pose;
    readonly int dropId=Shader.PropertyToID("_Drop");
    readonly int lightId=Shader.PropertyToID("_Light");
    readonly int tearId=Shader.PropertyToID("_Tear");
    float lastPose=-1;

    static Transform Node(Transform parent,string name)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false);
        t.gameObject.layer=Layer;
        return t;
    }

    public BridalCapture(Transform head)
    {
        root=Node(head,"Last echo");
        veil=Node(root,"First return");
        mask=Node(root,"Wax mask");
        enamel=Node(mask,"Teeth");
        lower=Node(enamel,"Jaw");
        Shader shader=Resources.Load<Shader>("Wedding/LastEcho");
        for(int i=0;i<surface.Length;i++){
            surface[i]=new Material(shader);
            surface[i].SetFloat("_Kind",i);
        }
        using(var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Wedding/Mask").bytes))){
            int count=r.ReadInt32(),indexCount=r.ReadInt32();
            rest=new Vector3[count];open=new Vector3[count];pose=new Vector3[count];
            foreach(var a in new[]{rest,open}) for(int i=0;i<count;i++)
                a[i]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            var indices=new int[indexCount];
            for(int i=0;i<indexCount;i++)indices[i]=r.ReadInt32();
            face=new Mesh {name="Paper bride • moving mask"};
            face.MarkDynamic();
            face.vertices=rest;
            face.triangles=indices;
            face.RecalculateNormals();
        }
        ProcMesh.Show("Paper",mask,face,surface[0],Layer);
        BuildVeil();
        BuildDetails();
        veil.gameObject.SetActive(false);
        mask.gameObject.SetActive(false);
    }

    void BuildVeil()
    {
        var silk=new WeddingMesh();
        silk.Turn(Vector3.zero,96,16,.065f,.036f,(-.331f,.265f,.218f),(-.24f,.217f,.193f),
            (.12f,.173f,.169f),(.164f,.135f,.135f),(.18f,0,0));
        silk.Show(veil,"Shroud",surface[1],Layer);
        var seal=new WeddingMesh();
        seal.Happiness(new Vector3(0,-.064f,.218f),.194f);
        seal.Show(veil,"Paper seal",surface[3],Layer);
        Monster.Crown(veil,surface[4],1);
        Monster.Crown(mask,surface[4],.61f);
    }

    void BuildDetails()
    {
        // Black thread follows the orbital ridge. The ink under the fastenings
        // is shaded in the capture pass and inherits every turn of the head.
        var thread=new WeddingMesh();
        var knots=new WeddingMesh();
        var dark=new WeddingMesh();
        var rng=new System.Random(137);
        float Jitter()=> (float)rng.NextDouble()-.5f;
        for(int k=0;k<2;k++){
            int side=k*2-1;
            dark.Turn(new Vector3(side*.03f,.007f,-.009f),24,0,0,0,
                (-.014f,0,0),(-.005f,.02f,.006f),(.01f,.019f,.007f),(.017f,0,0));
            for(int j=0;j<8;j++){
                float x=(.014f+.0047f*j)*side;
                float z=.0044f-.54f*Pow((Abs(x)-.016f)*3,2);
                var a=new Vector3(x,.015f+.004f*Jitter(),z+.001f);
                var b=new Vector3(x+.004f*side*Jitter(),-.001f+.006f*Jitter(),z+.001f);
                var mid=(a+b)*.5f+new Vector3(.001f*Jitter(),0,.002f);
                thread.Thread(.00079f,a,mid,b);
                thread.Thread(.00048f,a,mid+Vector3.right*.002f,b+Vector3.right*.002f);
                knots.Bead(mid,.00072f);
                if(j%3==0)thread.Thread(.00042f,b,b+new Vector3(.002f,-.023f,.003f),b+new Vector3(.001f,-.076f,.006f));
            }
            var hair=new WeddingMesh();
            for(int j=0;j<100;j++){
                float x=.045f+.036f*(float)rng.NextDouble();
                float z=.022f-.8f*(x-.045f)+.019f*Jitter();
                float sway=.016f*Jitter();
                hair.Thread(.00033f+.0009f*(float)rng.NextDouble(),
                    new Vector3((x-.031f)*side,.103f,-.017f),new Vector3((x-.017f)*side,.079f,z),
                    new Vector3((x+sway)*side,.026f,z+.003f),new Vector3((x-.004f)*side,-.046f,z+.004f),
                    new Vector3((x+sway)*side,-.117f,z+.022f),new Vector3((x+.016f)*side,-.254f,z+.019f));
            }
            shards[k]=hair.Show(mask,"Unpinned hair",surface[1],Layer);
        }
        thread.Show(mask,"Knotted eyes",surface[2],Layer);
        knots.Show(mask,"Wet thread",surface[4],Layer);
        dark.Show(mask,"Hollow eyes",surface[5],Layer);
        var mark=new WeddingMesh();
        mark.Happiness(new Vector3(0,.047f,.015f),.028f);
        mark.Show(mask,"Forehead stamp",surface[2],Layer);
        foreach(int sign in new[]{-1,1}){
            var teeth=new WeddingMesh();
            for(int j=-5;j<=5;j++){
                float x=j*.0038f;
                float y=-.057f+.001f*Jitter()-.002f*Abs(j)/5;
                float h=.01f+.004f*Jitter()+.003f*(Abs(j)==3?1:0);
                float r=.0019f+.0004f*Jitter();
                teeth.Turn(new Vector3(x,y,.0142f-15*x*x),16,0,0,0,
                    (.002f*sign,0,0),(0,r*.76f,.001f),(-h*.55f*sign,r,.0021f),
                    (-h*.9f*sign,r*.71f,.00142f),(-h*sign,0,0));
            }
            teeth.Show(sign==1?enamel:lower,"Enamel",surface[4],Layer);
        }
    }

    // The standalone capture test samples this same timeline at fixed intervals.
    public void Pose(float t,bool blind)
    {
        bool shroud=!blind && t>=1.55f && t<1.83f;
        bool faceOn=!blind && t<1.27f;
        veil.gameObject.SetActive(shroud);
        mask.gameObject.SetActive(faceOn);
        if(!shroud && !faceOn) return;
        float strength;
        if(shroud){
            veil.localPosition=new Vector3(.41f,-.031f,.99f);
            veil.localRotation=Quaternion.Euler(13,196,31);
            strength=.51f*(1-SmoothStep(0,1,(t-1.55f)/.28f));
        }else{
            float u=t;
            float slam=SmoothStep(0,1,u/.063f);
            float shock=Sin(u*67)*Exp(-u*9);
            float jaw=.48f+.52f*SmoothStep(0,1,u/.078f);
            float amount=jaw*(.89f+.11f*Sin(u*105+2*Sin(13*u)));
            mask.localRotation=Quaternion.Euler(6-9*slam+4*shock,171+11*slam,29-39*slam+6*shock);
            mask.localPosition=new Vector3(-.021f+.03f*slam+.004f*shock,.018f+.026f*jaw,.17f-.032f*slam+.013f*shock);
            enamel.gameObject.SetActive(jaw>.17f);
            lower.localPosition=amount*new Vector3(.0046f,-.097f,-.014f);
            for(int i=0;i<2;i++)shards[i].localRotation=Quaternion.Euler(0,(i*2-1)*shock*6,shock*4);
            if(Abs(amount-lastPose)>.001f){
                for(int i=0;i<pose.Length;i++)pose[i]=Vector3.LerpUnclamped(rest[i],open[i],amount);
                face.vertices=pose;
                face.RecalculateNormals();
                face.RecalculateBounds();
                lastPose=amount;
            }
            surface[0].SetFloat(dropId,amount);
            surface[0].SetFloat(tearId,3*u);
            strength=1-SmoothStep(0,1,(u-.83f)/.44f);
        }
        foreach(var m in surface)m.SetFloat(lightId,strength);
    }

    public void End()
    {
        if(mask)mask.gameObject.SetActive(false);
        if(veil)veil.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        End();
        foreach(var m in surface)Object.Destroy(m);
        Object.Destroy(face);
    }
}
