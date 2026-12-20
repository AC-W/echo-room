using UnityEngine;

public partial class Monster
{
    // A hollow resonator on four crooked stilts. Its throat is its only sense organ.
    static Transform Joint(Transform parent, string name, Vector3 pos = default)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    static Transform Bone(Transform parent, Material mat, Vector3[] points, params float[] widths)
    {
        var r = new Vector2[widths.Length];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(widths[i], widths[i]*.82f);
        bool macro = parent.gameObject.layer == EchoGame.CaptureLayer;
        return ProcMesh.Show("cartilage", parent, ProcMesh.SmoothLoft(points,r,macro?8:3,macro?28:9), mat, Layer);
    }

    public class Throat
    {
        public Transform root;
        readonly Transform[] lobes = new Transform[2];

        public Throat(Transform parent, Material mat, bool macro=false)
        {
            root = Joint(parent, "Resonator");
            // The opening goes all the way through. Three nested folds echo
            // the shape of the player's sound waves, each with a different pitch.
            for (int i=0;i<2;i++)
            {
                float s = i==0 ? -1 : 1;
                var lobe = lobes[i] = Joint(root,"Valve");
                if (macro) lobe.gameObject.layer = EchoGame.CaptureLayer;
                for (int j=0;j<3;j++)
                {
                    float w = .155f+j*.04f, h = .244f+j*.032f;
                    float z = .09f-j*.072f;
                    Bone(lobe,mat,new[] {
                        new Vector3(0,-h,z-.04f), new Vector3(s*w*.57f,-h*.78f,z),
                        new Vector3(s*w,-h*.19f,z+.04f), new Vector3(s*w*.92f,h*.41f,z),
                        new Vector3(s*w*.69f,h*.92f,z-.04f),new Vector3(s*w*.26f,h*1.12f,z),
                        new Vector3(-s*.006f,h*.97f,z+.02f) },
                        .016f,.033f,.042f,.032f,.051f,.029f,.006f);
                }
                if(macro)
                {
                    // A receding second set of vocal folds only visible at contact.
                    var folds=new WeddingMesh();
                    for(int k=0;k<13;k++)
                    {
                        float f=1-k*.061f;
                        var points=new Vector3[49];
                        for(int q=0;q<points.Length;q++)
                        {
                            float a=(q/48f-.5f)*Mathf.PI;
                            float r=f*(1+.06f*Mathf.Sin(7*a+k)+.045f*Mathf.Sin(21*a+k*.3f));
                            points[q]=new Vector3(s*.16f*r*Mathf.Cos(a),.224f*r*Mathf.Sin(a),-.033f*k);
                        }
                        folds.Thread(.011f*f,points);
                        for(int j=0;j<10;j++)
                        {
                            var start=points[4+j*4];
                            folds.Thread(.0024f*f,start,start*.85f+Vector3.back*(k*.006f+.014f),
                                start*.74f+Vector3.back*(k*.009f+.049f));
                        }
                    }
                    folds.Show(lobe,"Vocal folds",mat,EchoGame.CaptureLayer);
                }
                for (int j=0;j<16;j++)
                {
                    float v = j/15f, y = (v-.5f)*.43f;
                    float x = .15f*Mathf.Sqrt(1-3.4f*(v-.5f)*(v-.5f));
                    float len = (.041f+.065f*Mathf.Abs(Mathf.Sin(4.1f*j+i)))*(.94f-.5f*v);
                    float z = .101f + .018f*Mathf.Cos(j*7);
                    Bone(lobe,mat,new[] {new Vector3(s*x,y,z),new Vector3(s*(x-len*.62f),y+.012f,z+.029f),
                        new Vector3(s*(x-len),y+.024f,z-.014f)},.011f,.007f,.0005f);
                }
                for (int j=0;j<6;j++)
                {
                    float y = -.16f+.064f*j;
                    Bone(lobe,mat,new[] {new Vector3(s*.18f,y,-.01f),new Vector3(s*(.24f+j*.014f),y+.046f,-.095f),
                        new Vector3(s*(.32f+j*.022f),y+.13f,-.165f),new Vector3(s*(.37f+j*.018f),y+.08f,-.26f)},
                        .019f,.013f,.006f,.001f);
                }
            }
        }

        public void Open(float amount)
        {
            for (int i=0;i<2;i++)
            {
                float sign = i==0 ? -1 : 1;
                lobes[i].localRotation = Quaternion.Euler(0,sign*(amount-1)*53,sign*(.5f-amount)*13);
                lobes[i].localPosition = new Vector3(sign*(amount-.6f)*.079f,0,0);
            }
        }
    }

    Throat throat;
    readonly Transform[] proximal = new Transform[4], distal = new Transform[4], feet = new Transform[4];

    void BuildBody(Material mat)
    {
        model = Joint(transform,"Stilts");
        upper = Joint(model,"Spine");
        Bone(upper,mat,new[] {new Vector3(0,-.15f,-.44f), new Vector3(0,.04f,-.31f),
            new Vector3(.035f,.18f,-.09f), new Vector3(0,.17f,.18f),new Vector3(0,.08f,.37f),
            new Vector3(0,.14f,.53f)},.085f,.1f,.055f,.148f,.075f,.05f);
        for (int i=0;i<4;i++)
        {
            float s = i%2==0 ? -1 : 1;
            bool front = i<2;
            float z = front ? .24f : -.32f;
            for (int j=0;j<4;j++)
            {
                float r = j*.067f;
                Bone(upper,mat,new[] {new Vector3(0,.19f,z-r),new Vector3(.18f*s,.13f,z-r),
                    new Vector3(.21f*s,-.035f,z-r-.07f),new Vector3(.055f*s,-.19f+r*.45f,z-r-.13f)},
                    .022f,.026f,.018f,.003f);
            }
            proximal[i]=Bone(model,mat,new[] {Vector3.zero,new Vector3(s*.04f,0,.33f),new Vector3(0,0,.91f),Vector3.forward},
                .075f,.047f,.025f,.046f);
            distal[i]=Bone(model,mat,new[] {Vector3.zero,new Vector3(0,.044f,.18f),new Vector3(s*.023f,0,.83f),Vector3.forward},
                .047f,.036f,.015f,.027f);
            feet[i]=Joint(model,"Feelers");
            for (int j=-2;j<=2;j++)
                Bone(feet[i],mat,new[] {Vector3.zero,new Vector3(j*.028f,.031f,.076f),
                    new Vector3(j*.055f,.008f,.17f),new Vector3(j*.062f,-.04f,.235f-.038f*Mathf.Abs(j))},
                    .018f,.012f,.007f,.001f);
        }
        throat = new Throat(upper,mat);
        headT = throat.root;
        headT.localPosition = new Vector3(0,.15f,.54f);
        Animate(0);
    }

    static void Span(Transform bone, Vector3 a, Vector3 b)
    {
        bone.localPosition = a;
        bone.localRotation = Quaternion.LookRotation(b-a,Vector3.up);
        bone.localScale = new Vector3(1,1,(b-a).magnitude);
    }

    void Animate(float dt)
    {
        gait += moveSpeed * dt * 7.3f;
        float k = Mathf.Clamp01(moveSpeed/.8f);
        bool low = Physics.SphereCast(transform.position+Vector3.up*1.15f,.14f,Vector3.up,out _,1.1f,AvoidMask);
        if (low && duck<.01f) stoops++;
        duck = Mathf.MoveTowards(duck,low ? 1 : 0,dt*4);
        float high = Waiting || state==State.Search ? 1 : Hunting ? 0 : .26f;
        float target = .55f + high*(1-duck)*1.06f;
        float height = Mathf.MoveTowards(upper.localPosition.y,target,dt*3.7f);
        if (dt==0) height=target;
        upper.localPosition = new Vector3(.044f*Mathf.Sin(gait)*k,height,.02f);
        upper.localRotation = Quaternion.Euler(-height*12+Mathf.Sin(gait*2)*3*k,0,7*k*Mathf.Cos(gait));
        float tilt = Waiting ? 63 : Hunting ? -23 : 7;
        headT.localRotation = Quaternion.Slerp(headT.localRotation,Quaternion.Euler(height*13,12*Mathf.Sin(Time.time*1.8f),tilt),dt*6);
        throat.Open((Waiting ? .96f : .52f)+.075f*Mathf.Sin(Time.time*4));
        for(int i=0;i<4;i++)
        {
            float s=i%2==0 ? -1 : 1, z=i<2 ? 1 : -1;
            float phase=gait + (s*z>0 ? Mathf.PI : 0) + (i>=2 ? .48f : 0);
            Vector3 a=upper.localPosition+upper.localRotation*new Vector3(s*.13f,.04f,z*.27f);
            Vector3 b=new Vector3(s*.34f,.047f+.15f*k*Mathf.Max(0,Mathf.Sin(phase)),z*.52f+.39f*k*Mathf.Cos(phase));
            Vector3 axis=(b-a).normalized;
            Vector3 pole=Vector3.ProjectOnPlane(new Vector3(s*.75f,.7f,-z*.65f),axis).normalized;
            Vector3 joint=(a+b)*.5f+pole*Mathf.Sqrt(Mathf.Max(.035f,.89f*.89f-(a-b).sqrMagnitude*.25f));
            Span(proximal[i],a,joint);
            Span(distal[i],joint,b);
            feet[i].localPosition=b;
        }
    }
}
