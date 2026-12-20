using UnityEngine;
using static UnityEngine.Mathf;

public partial class EchoGame
{
    public const string WeddingMode = "wedding";
    static readonly Vector3 WeddingStart = new(-13.65f,.05f,0);
    static readonly Vector3 BridalRoom = new(12.3f,.05f,6.65f);
    Material lacquer, paper, goldThread;
    Door weddingExit;

    void WeddingSpawn() => Teleport(WeddingStart,90,9);

    // A converted tenement. Each flat connects both to the central passage and
    // its neighbours. There are three parallel ways through the building.
    void BuildWeddingFloor()
    {
        lacquer=Tinted(Color.white*.58f);
        paper=Tinted(Color.white*.93f);
        goldThread=Tinted(Color.white);
        foreach(var mat in new[]{lacquer,paper,goldThread}) mat.SetFloat("_Cull",0);
        goldThread.SetFloat("_EchoGlow",.27f);
        var shell=Group("Double Happiness • sixth floor",Vector3.zero,0);
        Box(shell,new Vector3(1,-.05f,0),new Vector3(32.2f,.1f,18.2f));
        Box(shell,new Vector3(0,3.05f,0),new Vector3(30.2f,.1f,18.2f));
        WallX(shell,-9,-15,15); WallX(shell,9,-15,15);
        WallZ(shell,-15,-9,9); WallZ(shell,15,-9,9,0);
        OutsideX=15.42f;
        bool ritual=MonsterEnabled && !CoopActive;
        weddingExit=MakeDoor(0,15,false,true);
        weddingExit.name="East stair gate";
        WeddingPanel(weddingExit.transform,new Vector3(.476f,1.37f,.054f),.54f);
        AddRoom("procession hall",-15,-2,15,2);
        string[] names={"tea shop","family altar","sewing room","bunk room",
                        "kitchen","mahjong room","wedding altar","bridal chamber"};
        float[] bays={-11.25f,-3.75f,3.75f,11.25f};
        for(int row=0;row<2;row++)
        {
            int s=row==0?-1:1;
            float z=2*s;
            WallX(shell,z,-15,15,bays);
            for(int column=0;column<4;column++)
            {
                float x=bays[column];
                int id=row*4+column;
                bool altar=id==1||id==6;
                AddRoom(names[id],x-3.75f,Min(z,9*s),x+3.75f,Max(z,9*s));
                var door=altar ? null : MakeDoor(x,z,true);
                Link(door,new Vector3(x,0,z),Vector3.forward*s,0,id+1);
                if(column>0){
                    float wall=x-3.75f;
                    WallZ(shell,wall,Min(z,9*s),Max(z,9*s),4.48f*s);
                    var side=column==2?MakeDoor(4.48f*s,wall,false):null;
                    Link(side,new Vector3(wall,0,4.48f*s),Vector3.right,id,id+1);
                }
                var front=Group(names[id]+" • screen",new Vector3(x,0,z-.08f*s),s<0?0:180);
                ScreenAndLanterns(front,altar);
                FitWeddingFlat(id,x,s);
            }
        }
        for(int i=-1;i<=1;i++){
            MoonGate(i*7.5f);
            foreach(int s in new[]{-1,1}){
                PaperGuest(i*7.5f-1.17f, s, i);
                if(i!=0)PaperGuest(i*7.5f+1.17f,-s,i);
            }
        }
        // The paired strokes in the runner lead from the radio to the east stairs.
        var runner=new WeddingMesh();
        for(int s=-1;s<=1;s+=2){
            foreach(float w in new[]{.69f,.76f})
                runner.Bar(new Vector3(0,.002f,w*s),29.85f,.004f,.018f);
            for(int i=-14;i<=14;i++){
                runner.Bar(new Vector3(i,.004f,.63f*s),.17f,.004f,.026f);
                runner.Bar(new Vector3(i,.004f,.58f*s),.026f,.004f,.09f);
            }
        }
        runner.Show(shell,"Woven procession runner",lacquer);
        var entrance=Group("Tea for two",new Vector3(-12.6f,0,1.42f),180);
        TeaTable(entrance,1.52f,.68f);
        SpawnRadio(new Vector3(-12.72f,.92f,1.26f),205,.29f);
        SpawnProp("porcelain cup",PrimitiveType.Cylinder,new Vector3(-12.16f,.88f,1.4f),new Vector3(.09f,.048f,.09f),.15f);
        BuildBucket(new Vector3(-13.35f,0,-1.26f));
        foreach(int s in new[]{-1,1}){
            var end=Group("Stair lantern",new Vector3(14.65f,0,.98f*s),-90);
            var m=new WeddingMesh();
            Lantern(m,new Vector3(0,2.08f,0),1.2f);
            m.Show(end,"End of the procession",paper);
        }
        PrepareWeddingSounds();
        if(CatEnabled&&!CoopActive) SpawnCat(new Vector3(-10.45f,.03f,-.84f));
        if(ritual) SpawnMonster(BridalRoom,220);
    }

    void WeddingPanel(Transform parent,Vector3 p,float w)
    {
        var emblem=new WeddingMesh();
        emblem.Happiness(p,w);
        emblem.Show(parent,"Double happiness",goldThread);
    }

    static void Lantern(WeddingMesh m,Vector3 p,float f)
    {
        Vector3 At(float y)=>p+Vector3.up*(y*f);
        m.Thread(.009f,At(.26f),At(.96f));
        m.Turn(p,48,12,.04f,0, (-.25f*f,.1f*f,.1f*f),(-.2f*f,.2f*f,.2f*f),
            (-.11f*f,.255f*f,.255f*f),(0,.273f*f,.273f*f),(.11f*f,.255f*f,.255f*f),
            (.2f*f,.2f*f,.2f*f),(.25f*f,.1f*f,.1f*f));
        for(int j=-2;j<=2;j++){
            float r=(.275f-.018f*j*j)*f;
            m.Hoop(At(j*.1f),r,r,.006f*f,true);
        }
        for(int j=0;j<12;j++){
            float a=j*PI/6;
            Vector3 axis=new Vector3(Cos(a),0,Sin(a))*f;
            m.Thread(.007f*f,At(-.25f)+axis*.1f,At(-.16f)+axis*.238f,p+axis*.284f,
                     At(.16f)+axis*.238f,At(.25f)+axis*.1f);
        }
        foreach(int s in new[]{-1,1}) m.Bar(At(s*.26f),.23f*f,.048f*f,.22f*f);
        m.Thread(.012f*f,At(-.26f),At(-.4f));
        m.Bead(At(-.35f),.036f*f);
        m.Turn(At(-.42f),12,6,.14f,0,(-.18f*f,.046f*f,.046f*f),(0,.024f*f,.024f*f),(.04f*f,.014f*f,.014f*f));
    }

    void MoonGate(float x)
    {
        var frame=Group("Moon gate",new Vector3(x,0,0),90);
        var m=new WeddingMesh();
        foreach(float r in new[]{1.37f,1.45f,1.52f})
            m.Hoop(new Vector3(0,1.28f,0),r,r,r==1.45f?.06f:.016f,false,-58,238);
        m.Bar(new Vector3(0,2.91f,0),3.95f,.17f,.32f);
        foreach(int s in new[]{-1,1}){
            m.Bar(new Vector3(1.74f*s,1.48f,0),.16f,2.96f,.19f);
            for(int j=0;j<5;j++)
                m.Bar(new Vector3(s*(1.68f-j*.067f),2.39f+j*.096f,0),.28f+.19f*j,.07f,.25f);
            for(int j=0;j<7;j++){
                float h=.15f+j*.31f;
                float a=Sqrt(1.53f*1.53f-Pow(h-1.28f,2));
                m.Bar(new Vector3(s*(1.68f+a)*.5f,h,0),1.68f-a,.025f,.055f);
            }
            var post=Box(frame,new Vector3(s*1.58f,1.35f,0),new Vector3(.41f,2.7f,.09f));
            post.GetComponent<Renderer>().enabled=false;
        }
        m.Show(frame,"Carved circular screen",paper);
        var swag=new WeddingMesh();
        for(int j=0;j<5;j++){
            var pts=new Vector3[37];
            for(int i=0;i<pts.Length;i++){
                float u=i/36f;
                float sag=Abs(Sin(2*PI*u));
                pts[i]=new Vector3(3.48f*(u-.5f),2.87f-(.28f+.059f*j)*sag-.018f*j,-.21f-.04f*sag-.008f*j);
            }
            swag.Thread(.029f,pts);
        }
        for(int j=0;j<8;j++){
            float a=j*PI/4;
            swag.Hoop(new Vector3(.105f*Cos(a),2.77f+.105f*Sin(a),-.314f),.069f,.069f,.026f);
        }
        swag.Bead(new Vector3(0,2.77f,-.354f),.094f);
        swag.Thread(.012f,new Vector3(0,2.76f,-.33f),new Vector3(0,2.48f,-.33f));
        swag.Bar(new Vector3(0,2.44f,-.33f),.104f,.104f,.018f,45);
        swag.Show(frame,"Knotted silk",paper);
    }

    void ScreenAndLanterns(Transform front,bool paired)
    {
        var m=new WeddingMesh();
        for(int s=-1;s<=1;s+=2){
            m.Bar(new Vector3(s*.57f,1.13f,.02f),.099f,2.26f,.12f);
            for(int k=0;k<2;k++){
                float x=(1.42f+1.52f*k)*s;
                m.Bar(new Vector3(x,.52f,0),1.39f,.8f,.05f);
                foreach(float h in new[]{.14f,.89f,1.02f,2.24f,2.34f})
                    m.Bar(new Vector3(x,h,.05f),1.41f,.042f,.069f);
                for(int j=-3;j<=3;j++)
                    m.Bar(new Vector3(x+j*.222f,1.63f,.036f),j%3==0?.053f:.022f,1.22f,.054f);
                for(int j=-1;j<=1;j++){
                    m.Bar(new Vector3(x,1.63f+j*.44f,.046f),1.34f,.023f,.052f);
                    foreach(int d in new[]{-1,1})foreach(int b in new[]{-1,1})
                        m.Bar(new Vector3(x+j*.44f+.11f*d,1.63f+.11f*b,.089f),.024f,.31f,.024f,d*b*45);
                }
            }
            Lantern(m,new Vector3(.91f*s,2.15f,.39f),paired?1.14f:.74f);
            if(paired) Lantern(m,new Vector3(1.53f*s,2.34f,.35f),.74f);
        }
        m.Bar(new Vector3(0,2.19f,.056f),1.47f,.105f,.18f);
        m.Bar(new Vector3(0,2.87f,0),7.48f,.19f,.24f);
        m.Bar(new Vector3(0,2.53f,.05f),.49f,.49f,.046f,45);
        m.Show(front,"Wood lattice and ribbed lanterns",paper);
        WeddingPanel(front,new Vector3(0,2.53f,.091f),.37f);
    }

    void TeaTable(Transform t,float w,float d)
    {
        Box(t,new Vector3(0,.77f,0),new Vector3(w,.08f,d));
        var m=new WeddingMesh();
        m.Bar(new Vector3(0,.69f,0),w-.05f,.06f,d-.045f);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
            var p=new Vector3(i*(w/2-.082f),.365f,j*(d/2-.082f));
            Box(t,p,new Vector3(.075f,.73f,.075f));
            m.Bar(p+Vector3.up*.23f+Vector3.left*.077f*i,.039f,.25f,.046f,i*45);
            m.Bar(p-Vector3.up*.33f,.108f,.07f,.1f);
        }
        m.Show(t,"Carved apron",lacquer);
    }

    void FitWeddingFlat(int id,float x,int s)
    {
        Vector3 At(float dx,float dz,float y=0)=>new(x+dx,y,s*dz);
        Transform Place(string label,float dx,float dz)=>Group(label,At(dx,dz),s==1?180:0);
        var rear=Place("Back gallery",0,8.88f);
        var m=new WeddingMesh();
        // Casements, bamboo blind, iron guard and an overhead pipe.
        m.Thread(.053f,new Vector3(-3.7f,2.64f,.11f),new Vector3(2.71f,2.64f,.11f),new Vector3(2.83f,2.5f,.11f),new Vector3(2.83f,.03f,.11f));
        for(int j=-2;j<=2;j++) m.Bar(new Vector3(.69f*j,1.65f,0),.046f,1.62f,.08f);
        foreach(float y in new[]{.84f,1.47f,2.46f})m.Bar(new Vector3(0,y,0),2.88f,.064f,.14f);
        for(int j=0;j<6+id;j++)m.Bar(new Vector3(0,2.4f-.065f*j,.09f),2.71f,.043f,.02f);
        if(id==1||id==6){
            InstallBell(Place(id==1?"The family bell":"The wedding bell",0,6.78f),id==1?0:1);
            foreach(int side in new[]{-1,1}){
                var sideboard=Place("Offering stand",side*2.6f,7.8f);
                TeaTable(sideboard,1.25f,.68f);
                var a=new WeddingMesh();
                for(int j=-1;j<=1;j++){
                    float h=1.42f-.13f*Abs(j);
                    a.Bar(new Vector3(j*.32f,(h+.81f)/2,0),.215f,h-.81f,.081f);
                    a.Bar(new Vector3(j*.32f,h,0),.262f,.066f,.103f);
                    a.Bar(new Vector3(j*.32f,1.04f,.05f),.024f,.306f,.018f);
                }
                a.Show(sideboard,"Ancestor tablets",paper);
            }
        }else if(id==3||id==7){
            foreach(int side in new[]{-1,1}){
                var bed=Place("Canopy bed",side*2.32f,7.24f);
                Box(bed,new Vector3(0,.28f,0),new Vector3(1.61f,.56f,2.22f));
                Box(bed,new Vector3(0,.63f,-.72f),new Vector3(1,.14f,.39f));
                var wood=new WeddingMesh();
                foreach(int a in new[]{-1,1}){
                    foreach(int b in new[]{-1,1})wood.Bar(new Vector3(.76f*a,1.12f,1.04f*b),.07f,2.24f,.07f);
                    wood.Bar(new Vector3(.76f*a,2.12f,0),.09f,.23f,2.19f);
                    wood.Bar(new Vector3(0,2.12f,1.04f*a),1.59f,.23f,.08f);
                    for(int k=0;k<9;k++)wood.Bar(new Vector3(.745f*a,1.28f,-1+k*.096f),.046f,1.46f,.082f);
                }
                wood.Show(bed,"Curtains",paper);
            }
            if(id==7)WeddingPanel(rear,new Vector3(0,1.55f,.178f),.91f);
        }else{
            var table=Place("Work table",-1.35f,6.8f);
            TeaTable(table,2.28f,1.06f);
            foreach(int side in new[]{-1,1})
                BuildChair(Group("Rosewood chair",At(-1.35f+.64f*side,5.82f),s==1?180:0));
            if(id==5){
                // End of a mahjong game. Leave a few tiles loose for decoys.
                var tiles=new WeddingMesh();
                for(int j=0;j<13;j++)foreach(int k in new[]{-1,1})
                    tiles.Bar(new Vector3(.079f*(j-6),.866f,.36f*k),.068f,.112f,.05f);
                tiles.Show(table,"Mahjong",paper);
                for(int j=-1;j<=1;j++)SpawnProp("mahjong tile",PrimitiveType.Cube,At(-1.35f+.16f*j,6.74f,.842f),new Vector3(.078f,.046f,.114f),.095f,new Vector3(0,36*j,0));
            }else if(id==2){
                var sewing=new WeddingMesh();
                sewing.Bar(new Vector3(0,.84f,0),.84f,.06f,.39f);
                sewing.Thread(.08f,new Vector3(.26f,.9f,0),new Vector3(.26f,1.22f,0),new Vector3(.15f,1.27f,0),new Vector3(-.24f,1.27f,0),new Vector3(-.24f,1.11f,0));
                sewing.Thread(.008f,new Vector3(-.24f,1.1f,0),new Vector3(-.24f,.885f,0));
                sewing.Hoop(new Vector3(.33f,1.19f,.1f),.176f,.176f,.019f);
                sewing.Show(table,"Treadle machine",paper);
                for(int j=0;j<5;j++)m.Bar(new Vector3(-1.6f+j*.75f,1.55f,.44f),.67f,1.88f-.16f*j,.023f);
            }else{
                for(int j=-2;j<=2;j++)SpawnProp("tea bowl",PrimitiveType.Cylinder,At(-1.35f+j*.33f,6.52f,.872f),new Vector3(.129f,.053f,.129f),.24f);
                for(int j=0;j<4;j++){
                    Vector3 p=new Vector3(j*.57f-1,1.04f,.31f);
                    m.Turn(p,24,0,0,0,(-.22f,.153f,.153f),(0,.194f,.194f),(.18f,.12f,.12f),(.32f,.068f,.068f),(.35f,.084f,.084f));
                }
                Box(rear,new Vector3(0,.4f,.33f),new Vector3(2.94f,.8f,.58f));
                if(id==4)DressKitchen(Place("Icebox",2.58f,7.96f));
            }
            if(id!=4) BuildBookshelf(Place("Supply cupboard",2.34f,8.46f),42+id);
        }
        m.Show(rear,"Back windows",lacquer);
    }

    void DressKitchen(Transform fridge)
    {
        Box(fridge,new Vector3(0,.87f,0),new Vector3(.86f,1.74f,.82f));
        Dress(fridge,"fridge");
    }
}
