using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// Batch each carved panel, lantern row or articulated part into a single draw.
// Wood uses the house shader's face-edge UVs. Silk and turned wood get only a rim.
sealed class WeddingMesh
{
    readonly List<Vector3> v = new();
    readonly List<Vector2> uv = new();
    readonly List<int> faces = new();
    static readonly Vector2 Plain = new(.5f,.5f);
    static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;

    public Transform Show(Transform parent, string name, Material material, int layer = 0)
    {
        Mesh mesh = new() { name = name };
        if (v.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(faces,0);
        mesh.RecalculateNormals();
        return ProcMesh.Show(name,parent,mesh,material,layer);
    }

    void Cell(int a,int b,int c,int d)
    {
        faces.Add(a); faces.Add(b); faces.Add(c);
        faces.Add(a); faces.Add(c); faces.Add(d);
    }

    void Quad(Vector3 p, Vector3 w, Vector3 h)
    {
        int a = v.Count;
        v.Add(p-w-h); v.Add(p+w-h); v.Add(p+w+h); v.Add(p-w+h);
        uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
        Cell(a,a+1,a+2,a+3);
    }

    public void Bar(Vector3 p, float width, float height, float depth, float roll = 0)
    {
        var q = Quaternion.AngleAxis(roll,Z);
        Vector3 x = q*X*(width/2), y = q*Y*(height/2), z = Z*(depth/2);
        Quad(p+z,x,y); Quad(p-z,-x,y);
        Quad(p+x,-z,y); Quad(p-x,z,y);
        Quad(p+y,x,-z); Quad(p-y,x,z);
    }

    // Sweep sections from bottom to top. Optional fluting and lifted hem for cloth.
    public void Turn(Vector3 p, int sides, int pleats, float fold, float hem,
                     params (float y, float x, float z)[] profile)
    {
        for (int j=0;j<profile.Length;j++)
        {
            var r=profile[j];
            for (int i=0;i<sides;i++)
            {
                float a=2*PI*i/sides;
                float f = 1+fold*Cos(a*pleats+.24f*j);
                float wave = hem * (Cos(3*a)+.33f*Sin(7*a)) * Max(0,1-.5f*j);
                int k=v.Count;
                v.Add(p+new Vector3(Cos(a)*r.x*f,r.y+wave,Sin(a)*r.z*f));
                uv.Add(Plain);
                int next = i==sides-1 ? k-sides+1 : k+1;
                if (j>0) Cell(k-sides,k,next,next-sides);
            }
        }
    }

    public void Bead(Vector3 center,float r)
    {
        Turn(center,8,0,0,0, (-r,0,0),(-.57f*r,.84f*r,.84f*r),(.25f*r,r,r),(.85f*r,.53f*r,.53f*r),(r,0,0));
    }

    public void Thread(float r,params Vector3[] points)
    {
        const int n=6;
        Vector3 axis=Z;
        for(int j=0;j<points.Length;j++)
        {
            Vector3 tangent=(points[Min(j+1,points.Length-1)]-points[Max(0,j-1)]).normalized;
            if (Abs(Vector3.Dot(tangent,axis))>.98f) axis=Abs(tangent.y)>.9f?X:Y;
            var right=Vector3.Cross(axis,tangent).normalized;
            axis=Vector3.Cross(tangent,right);
            for (int i=0;i<n;i++)
            {
                float a=2*PI*i/n;
                int k=v.Count;
                v.Add(points[j]+r*(Cos(a)*right+Sin(a)*axis)); uv.Add(Plain);
                int next=i==n-1?k-n+1:k+1;
                if (j>0) Cell(k-n,next-n,next,k);
            }
        }
    }

    public void Hoop(Vector3 p, float rx,float ry,float thick, bool horizontal=false, float from=0, float through=360)
    {
        int n=Clamp(CeilToInt(Max(rx,ry)*50),16,64);
        var pts=new Vector3[n+1];
        for(int j=0;j<=n;j++){
            float a=Lerp(from,through,(float)j/n)*Deg2Rad;
            pts[j]=p+X*(rx*Cos(a))+(horizontal?Z:Y)*(ry*Sin(a));
        }
        Thread(thick,pts);
    }

    // The two halves of a cut-paper 囍. Stroke geometry stays legible on
    // a glancing return without a font, text overlay, or permanent light.
    public void Happiness(Vector3 p,float width)
    {
        float u=width/22;
        void Stroke(float x,float y,float w,float h) => Bar(p+new Vector3(x*u,y*u,0),w*u,h*u,u*.7f);
        foreach (float x in new[]{-5.5f,5.5f})
        {
            Stroke(x,8,10,1); Stroke(x,8,1.2f,4.5f); Stroke(x,6,8,1);
            foreach(float y in new[]{3f,-6.5f})
            {
                Stroke(x,y+1.45f,8,1); Stroke(x,y-1.45f,8,1);
                Stroke(x-3.5f,y,1,3); Stroke(x+3.5f,y,1,3);
            }
            Stroke(x-2,0,1.2f,2.6f); Stroke(x+2,0,1.2f,2.6f);
            Stroke(x,-3.35f,1.2f,3);
        }
        Stroke(0,-1.5f,22,1.2f);
    }
}
