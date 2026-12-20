using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

// One adult head sculpt shared between the contact shot and the frozen silhouette.
// Reuse the bundled CC0 base topology before the bride's jaw deformation.
static class TenantFace
{
    public static Mesh Sculpt(bool reflection=false)
    {
        using var reader=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Wedding/Mask").bytes));
        int n=reader.ReadInt32(),count=reader.ReadInt32();
        var vertices=new List<Vector3>(n+2000);
        var faces=new List<int>(count+12000);
        for(int i=0;i<n;i++){
            float x=reader.ReadSingle(),y=reader.ReadSingle(),z=reader.ReadSingle();
            if (reflection){
                float jaw=InverseLerp(-.02f,-.09f,y);
                x*=.97f-.23f*jaw;
                z-=.007f*Exp(-Pow((Abs(x)-.042f)/.026f,2)-Pow((y+.022f)/.027f,2));
                vertices.Add(new Vector3(x,y,z));
                continue;
            }
            float mask=InverseLerp(-.055f,0,z);
            float mouth=Exp(-Pow((y+.059f)/.021f,2))*mask;
            float cheek=Exp(-Pow((Abs(x)-.034f)/.021f,2));
            y+=mouth*cheek*(x>0?.011f:.016f);
            z-=.006f*cheek*mask*Exp(-Pow((y+.022f)/.024f,2));
            x*=1+.38f*mouth*Exp(-Pow(x/.033f,2));
            vertices.Add(new Vector3(x,y,z));
        }
        reader.BaseStream.Position+=12*n;
        for(int i=0;i<count;i++)faces.Add(reader.ReadInt32());
        // Recessed oral cavity and curved corneas. The close-up and the
        // regular echo pass use the same object-space markings.
        void Patch(Vector3 center,float w,float h,float bulge)
        {
            const int samples=31;
            for(int j=0;j<samples;j++)for(int k=0;k<samples;k++){
                float u=k/15f-1,v=j/15f-1;
                int a=vertices.Count;
                vertices.Add(center+new Vector3(w*u,h*v,bulge*(1-u*u-v*v)));
                if(k==0||j==0)continue;
                faces.Add(a-samples-1);faces.Add(a-samples);faces.Add(a);
                faces.Add(a-samples-1);faces.Add(a);faces.Add(a-1);
            }
        }
        Patch(new Vector3(0,-.058f,-.005f),.03f,.014f,.012f);
        foreach(int s in new[]{-1,1})Patch(new Vector3(s*.0315f,.009f,-.009f),.022f,.016f,.015f);
        Mesh mesh=new(){name=reflection?"Pond reflection":"The Tenant"};
        mesh.SetVertices(vertices);
        mesh.SetTriangles(faces,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
