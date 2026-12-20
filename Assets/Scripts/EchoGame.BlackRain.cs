using UnityEngine;
using static UnityEngine.Mathf;

// Black Rain. Four through-flats between the public access balcony and
// a line of linked back rooms. X increases towards the stairs.
public partial class EchoGame
{
    public const string RainMode = "rain";
    static readonly Vector3 RainStart = new(-14.86f,.05f,1.68f);
    static readonly Vector3 PanelPoint = new(15.78f,1.4f,-6.81f);
    Door rainExit;
    float intercomUntil, nextLeak, nextCall;
    Material steel, enamelTrim;
    AudioClip awning, lift;
    AudioLowPassFilter rainFilter;
    readonly AudioClip[] wetSteps = new AudioClip[4];

    void RainSpawn() => Teleport(RainStart,117,15);

    string RainHint() => rainExit.locked ?
        "18F   /   Reach the back of flat 1804. Play the radio at 40% by the stair intercom or speak loudly." :
        "18F   /   The stair door behind flat 1804 is unlocked. Drop the radio and use E.";

    // Only actual broadcasts and voice enter this circuit, never a cat,
    // a looping weather source, or the intercom's own locator tone.
    internal void IntercomSignal(Vector3 from,float level)
    {
        if (!drained || !rainExit || !rainExit.locked || PlayerCaught || level < .4f) return;
        if (Vector3.Distance(from,PanelPoint)>2.65f || from.z > -5.1f) return;
        rainExit.locked = false;
        PlayLine("RainOpen");
        intercomUntil = Time.time+1.6f;
        PlaySfx(lift,PanelPoint,.83f,0);
        MakeSound(PanelPoint,.7f);
    }

    void UpdateRainFloor()
    {
        PipeLeaks();
        var here = body.transform.position;
        float open = InverseLerp(-5.6f,1,here.z);
        rainSrc.volume = Lerp(.069f,.276f,open);
        rainFilter.cutoffFrequency = Lerp(540,8100,open*open);
        if (Time.time >= nextLeak && here.z > -1.25f)
        {
            nextLeak = Time.time+Random.Range(.55f,1.6f);
            var p = new Vector3(Clamp(here.x+Random.Range(-4f,4f),-15.8f,15.8f),.065f,Random.Range(2.3f,3.38f));
            LeakAt(p,.34f);
        }
        if (drained && rainExit.locked && here.x>6 && Time.time>=nextCall)
        {
            nextCall = Time.time+6.5f;
            PlaySfx(lift,PanelPoint,.46f,0,.7f,muteMic:false);
            MakeSound(PanelPoint,.32f,.66f,1.8f,heard:false,byMonster:true);
        }
    }

    void BuildRainFloor()
    {
        steel=Tinted(Color.white*.78f);
        enamelTrim=Tinted(Color.white);
        enamelTrim.SetFloat("_EchoGlow",.26f);
        steel.SetFloat("_Cull",0);
        enamelTrim.SetFloat("_Cull",0);
        var wet=Tinted(Color.white);
        wet.SetFloat("_WetTile",1);
        var floor=Group("18F • Black Rain",Vector3.zero,0);
        Box(floor,new Vector3(1,-.05f,-5),new Vector3(34.1f,.1f,10.02f));
        Prim(PrimitiveType.Cube,floor,new Vector3(0,-.05f,1.8f),new Vector3(32.12f,.1f,3.6f),wet);
        Box(floor,new Vector3(0,3.07f,-3.23f),new Vector3(32.15f,.14f,13.62f));
        WallX(floor,-10,-16,16);
        WallZ(floor,-16,-10,3.6f);
        WallZ(floor,16,-10,3.6f,-7.6f);
        WallX(floor,0,-16,16,-13.6f,-5.6f,2.4f,10.4f);
        WallX(floor,-5,-16,16,-11,-3,5,13);
        AddRoom("open gallery",-16,0,16,3.6f);
        string[] front={"parcel room","sitting room","overnight laundry","flat 1804"};
        string[] back={"storeroom","bedroom","drying room","service lobby"};
        for(int i=0;i<4;i++)
        {
            float x=-12+8*i;
            int a=i*2+1;
            AddRoom(front[i],x-4,-5,x+4,0);
            AddRoom(back[i],x-4,-10,x+4,-5);
            Door entry=i==1 || i==3 ? null : MakeDoor(x-1.6f,0,true);
            Link(entry,new Vector3(x-1.6f,0,0),Vector3.back,0,a);
            Link(null,new Vector3(x+1,0,-5),Vector3.back,a,a+1);
            if(i>0)
            {
                WallZ(floor,x-4,-10,0,-7.6f);
                Door link=i==2 ? MakeDoor(-7.6f,x-4,false) : null;
                Link(link,new Vector3(x-4,0,-7.6f),Vector3.right,a-1,a+1);
            }
            Balcony(x,i);
            RainFlat(x,i);
        }
        OutsideX=16.36f;
        rainExit=MakeDoor(-7.6f,16,false,true);
        rainExit.name="Fire stairs";
        var stairs=Group("Stairs • intercom",new Vector3(15.92f,0,-7.6f),-90);
        var sign=new WeddingMesh();
        sign.Bar(new Vector3(0,2.42f,0),1.17f,.44f,.046f);
        for(int j=0;j<4;j++)
        {
            sign.Bar(new Vector3(-.27f+.098f*j,2.28f+.073f*j,.046f),.108f,.024f,.02f);
            sign.Bar(new Vector3(-.32f+.098f*j,2.247f+.073f*j,.046f),.019f,.08f,.02f);
        }
        sign.Bar(new Vector3(.25f,2.45f,.045f),.31f,.026f,.017f,-42);
        sign.Bar(new Vector3(.32f,2.37f,.045f),.17f,.03f,.017f);
        sign.Bar(new Vector3(.404f,2.46f,.045f),.03f,.196f,.017f);
        Keypad(sign,.79f);
        sign.Show(stairs,"Backlit stair pictogram",enamelTrim);
        var stand=Group("Parcel shelf",new Vector3(-14.72f,0,.45f),0);
        Box(stand,new Vector3(0,.374f,0),new Vector3(1.21f,.748f,.53f));
        Box(stand,new Vector3(0,.78f,0),new Vector3(1.26f,.063f,.55f));
        SpawnRadio(new Vector3(-14.46f,.916f,.54f),-14,.3f);
        SpawnProp("empty can",PrimitiveType.Cylinder,new Vector3(-15.04f,.885f,.54f),new Vector3(.065f,.067f,.065f),.11f);
        BuildBucket(new Vector3(-13.3f,.02f,3.02f));

        // The wall above the balustrade has collision only. Keep the radio
        // retrievable even if thrown towards the open light well.
        var guard=Box(floor,new Vector3(0,1.5f,3.6f),new Vector3(32,3,.11f));
        guard.GetComponent<Renderer>().enabled=false;
        awning=Resources.Load<AudioClip>("Broadcast/Awning");
        for(int i=0;i<drops.Length;i++) drops[i]=LineClip("Drip"+i);
        lift=Resources.Load<AudioClip>("Broadcast/Intercom");
        for(int i=0;i<4;i++) wetSteps[i]=Resources.Load<AudioClip>("Broadcast/Tile"+i);
        rainSrc=floor.gameObject.AddComponent<AudioSource>();
        rainSrc.clip=awning;
        rainSrc.spatialBlend=0;
        rainSrc.loop=true;
        rainSrc.volume=.22f;
        rainFilter=floor.gameObject.AddComponent<AudioLowPassFilter>();
        rainSrc.Play();
        if(CatEnabled && !CoopActive) SpawnCat(new Vector3(-9,.05f,2.4f));
        if(MonsterEnabled && !CoopActive) SpawnMonster(new Vector3(6.6f,.05f,-6.23f),260);
    }

    static void Keypad(WeddingMesh m,float x)
    {
        m.Bar(new Vector3(x,1.38f,.052f),.206f,.428f,.076f);
        m.Hoop(new Vector3(x,1.49f,.096f),.054f,.054f,.008f);
        for(int j=-2;j<=2;j++) m.Bar(new Vector3(x,1.49f+j*.014f,.102f),.063f,.005f,.01f);
        for(int j=-1;j<=1;j++) for(int k=0;k<4;k++)
            m.Bar(new Vector3(x+.047f*j,1.36f-k*.045f,.102f),.032f,.024f,.015f);
    }

    // Seven-segment floor plaques without a font or lit HUD.
    static void Plaque(WeddingMesh panel,float x,float y,int digit)
    {
        int bits=new[]{63,6,91,79,102,109,125,7,127,111}[digit];
        for(int k=0;k<7;k++){
            if((bits&(1<<k))==0)continue;
            float dx=k==1||k==2?.058f:k==4||k==5?-.058f:0;
            float dy=k==0?.12f:k==3?-.12f:k==1||k==5?.06f:k==2||k==4?-.06f:0;
            panel.Bar(new Vector3(x-dx,y+dy,.097f),dx==0?.104f:.018f,dx==0?.018f:.103f,.015f);
        }
    }

    static void Condenser(WeddingMesh m,Vector3 p)
    {
        m.Bar(p,1.03f,.59f,.38f);
        Vector3 fan=p+new Vector3(-.16f,0,.218f);
        for(int j=1;j<=5;j++)m.Hoop(fan,.046f*j,.046f*j,.008f);
        for(int i=0;i<6;i++)m.Bar(fan,.48f,.012f,.014f,30*i);
        for(int j=-5;j<=5;j++)m.Bar(p+new Vector3(.31f,j*.041f,.204f),.245f,.019f,.026f);
        foreach(int s in new[]{-1,1})m.Bar(p+new Vector3(s*.38f,-.32f,0),.053f,.043f,.47f);
    }

    void Balcony(float x,int bay)
    {
        var t=Group("Estate • 180"+(bay+1),new Vector3(x,0,.065f),0);
        var m=new WeddingMesh();
        var line=new WeddingMesh();
        int[] digits={1,8,0,bay+1};
        for(int k=0;k<4;k++)Plaque(line,-1.33f-k*.18f,2.38f,digits[k]);
        m.Bar(new Vector3(-1.6f,2.38f,.042f),.89f,.395f,.072f);
        Keypad(m,-.71f);
        m.Bar(new Vector3(-1.6f,2.12f,.055f),1.25f,.073f,.096f);
        // Compressed expanding gates leave the full opening walkable.
        for(int i=0;i<5;i++){
            float post=-2.15f-i*.099f;
            m.Bar(new Vector3(post,1.06f,.102f),.028f,2.1f,.065f);
            if(i==0)continue;
            for(int j=0;j<6;j++)foreach(int s in new[]{-1,1})
                m.Bar(new Vector3(post+.05f,.2f+.338f*j,.138f),.021f,.345f,.023f,s*16);
        }
        for(int j=0;j<=8;j++)m.Bar(new Vector3(.07f+.312f*j,1.58f,.059f),j%4==0?.063f:.021f,1.34f,.083f);
        for(int j=0;j<4;j++)m.Bar(new Vector3(1.316f,.92f+.445f*j,.063f),2.55f,.034f,.086f);
        m.Bar(new Vector3(1.316f,.86f,.121f),2.71f,.095f,.24f);
        Condenser(m,new Vector3(2.74f,2.54f,.24f));
        for(int j=0;j<3;j++){
            float dx=3.54f+j*.123f;
            m.Thread(.035f,new Vector3(3.21f,2.56f-j*.078f,.225f),new Vector3(dx-.08f,2.56f-j*.078f,.225f),
                new Vector3(dx,2.43f-j*.078f,.18f),new Vector3(dx,.17f,.18f),new Vector3(dx+.07f,.025f,.18f));
        }
        for(int j=0;j<5;j++)m.Bar(new Vector3(3.655f,.39f+.5f*j,.18f),.44f,.046f,.105f);
        for(int j=0;j<3;j++)m.Bar(new Vector3(0,2.88f,.49f+j*.13f),8,.07f,.073f);
        m.Bar(new Vector3(0,2.89f,1.78f),2.09f,.123f,.28f);
        line.Bar(new Vector3(0,2.814f,1.78f),1.88f,.039f,.132f);
        // Drains, railings and standpipes on the exposed side of the block.
        m.Bar(new Vector3(0,.127f,3.43f),8,.254f,.158f);
        for(int i=0;i<44;i++) m.Bar(new Vector3(-4+i*8f/44,.645f,3.43f),.025f,.89f,.032f);
        for(int i=0;i<4;i++){
            m.Bar(new Vector3(i*2-4,.65f,3.43f),.08f,1.09f,.1f);
            for(int j=0;j<10;j++)m.Bar(new Vector3(-3.74f+i*2+.045f*j,.004f,3.15f),.024f,.008f,.2f);
        }
        line.Bar(new Vector3(0,1.14f,3.43f),8,.064f,.085f);
        m.Bar(new Vector3(0,1.01f,3.43f),8,.04f,.04f);
        Box(t,new Vector3(-3.83f,1.5f,3.285f),new Vector3(.32f,3,.46f));
        for(int j=0;j<2;j++)m.Thread(.056f,new Vector3(-3.55f,3,3.34f-j*.15f),new Vector3(-3.55f,0,3.34f-j*.15f));
        m.Show(t,"Gates, fan grilles, railings",steel);
        line.Show(t,"18F enamel",enamelTrim);
        // Visible across the light well when a strong sound reaches the facade.
        var opposite=Group("Opposite block",new Vector3(x,0,8.6f),180);
        var tower=new WeddingMesh();
        for(int j=-2;j<=2;j++){
            float h=j*3;
            tower.Bar(new Vector3(0,h,0),8,.22f,.73f);
            for(int k=-1;k<=1;k++){
                float u=k*2.65f;
                tower.Bar(new Vector3(u,h+1.5f,-.36f),2.58f,3,.18f);
                for(int w=-2;w<=2;w++)tower.Bar(new Vector3(u+w*.462f,h+1.68f,0),.058f,1.65f,.17f);
                foreach(float y in new[]{.85f,1.43f,2.49f})tower.Bar(new Vector3(u,h+y,0),1.92f,.068f,.16f);
                if((j+k+bay)%3==0)Condenser(tower,new Vector3(u-.42f,h+.51f,.166f));
                tower.Bar(new Vector3(u+1.17f,h+1.5f,.13f),.084f,3,.094f);
            }
        }
        tower.Show(opposite,"Casements",steel);
        var shower=new WeddingMesh();
        var seed=new System.Random(1800+bay);
        for(int i=0;i<880;i++){
            float R()=>(float)seed.NextDouble();
            shower.Bar(new Vector3(R()*8-4,R()*6-1.7f,3.67f+R()*3),.005f,.05f+.206f*R(),.005f,-13);
        }
        shower.Show(t,"Rain caught in the scan",enamelTrim);
    }

    void RainFlat(float x,int i)
    {
        var t=Group("Flat 180"+(i+1),new Vector3(x,0,0),0);
        var m=new WeddingMesh();
        void Unit(float u,float z,float w,float h,float d) =>
            Box(t,new Vector3(u,h/2,z),new Vector3(w,h,d));
        // A clear path through the front and around the junction at the back.
        Unit(-2.44f,-9.35f,2.4f,.82f,.84f);
        for(int k=0;k<3;k++){
            m.Bar(new Vector3(-3.2f+.77f*k,.41f,-8.91f),.74f,.73f,.042f);
            m.Bar(new Vector3(-3.2f+.77f*k,.68f,-8.86f),.2f,.026f,.042f);
            m.Bar(new Vector3(-3.2f+.77f*k,1.95f,-9.63f),.75f,.72f,.52f);
        }
        m.Thread(.02f,new Vector3(-2.45f,.8f,-9.62f),new Vector3(-2.45f,1.11f,-9.62f),
              new Vector3(-2.45f,1.18f,-9.53f),new Vector3(-2.45f,1.18f,-9.32f),new Vector3(-2.45f,1.09f,-9.31f));
        for(int j=0;j<4;j++){
            float z=j<2?-4.97f:-9.91f;
            float u=j%2==0?-1.83f:2.72f;
            m.Bar(new Vector3(u,2.84f,z+.14f),2.5f,.1f,.18f);
        }
        if(i==0 || i==3){
            // Parcel lockers, touch station and packages waiting for collection.
            Unit(3.53f,-2.4f,.73f,2.12f,3.67f);
            for(int j=0;j<5;j++)for(int k=0;k<5;k++){
                float z=-3.83f+.717f*j;
                m.Bar(new Vector3(3.14f,.24f+.408f*k,z),.07f,.387f,.683f);
                m.Bar(new Vector3(3.095f,.24f+.408f*k,z+.225f),.037f,.093f,.044f);
            }
            for(int j=0;j<3;j++){
                float h=.46f-.05f*j;
                Unit(-3.36f,-1.1f-j*.89f,.77f,h,.73f);
                m.Bar(new Vector3(-3.36f,h,-1.1f-j*.89f),.106f,.022f,.74f);
                m.Bar(new Vector3(-3.36f,h+.013f,-.89f-j*.89f),.34f,.009f,.145f);
            }
            BuildBookshelf(Group("Supply shelf",new Vector3(x+.18f,0,-9.7f),0),i+9);
        }else if(i==1){
            Unit(-3.35f,-2.69f,.92f,.41f,2.82f);
            Unit(-3.79f,-2.69f,.2f,1,2.82f);
            for(int j=-1;j<=1;j++)m.Bar(new Vector3(-3.26f,.48f,-2.69f+j*.9f),.82f,.17f,.88f);
            Unit(3.54f,-2.65f,.7f,.52f,2.62f);
            m.Bar(new Vector3(3.64f,1.37f,-2.65f),.056f,1.24f,2.2f);
            m.Bar(new Vector3(3.59f,.664f,-2.65f),.16f,.28f,.25f);
            Unit(2.59f,-9.07f,2.18f,.51f,1.44f);
            m.Bar(new Vector3(2.59f,.64f,-9.07f),2.22f,.24f,1.47f);
            m.Bar(new Vector3(3.32f,.825f,-9.07f),.47f,.147f,1.12f);
        }else{
            for(int j=0;j<3;j++){
                float u=1.2f+.86f*j;
                Unit(u,-.57f,.82f,1.02f,.86f);
                for(int h=0;h<2;h++)
                    m.Hoop(new Vector3(u,.46f,-1.04f),.267f+h*.055f,.267f+h*.055f,.024f);
                m.Bar(new Vector3(u-.17f,.886f,-1.02f),.34f,.128f,.049f);
                m.Hoop(new Vector3(u+.21f,.89f,-1.05f),.072f,.072f,.016f);
            }
            m.Thread(.026f,new Vector3(-3.96f,2.28f,-6.19f),new Vector3(3.96f,2.28f,-6.19f));
            for(int j=0;j<6;j++){
                float u=-3.24f+j*.61f;
                m.Hoop(new Vector3(u,2.26f,-6.19f),.052f,.073f,.008f,false,-90,165);
                m.Thread(.01f,new Vector3(u,2.18f,-6.19f),new Vector3(u-.24f,2.052f,-6.19f),
                    new Vector3(u+.24f,2.052f,-6.19f),new Vector3(u,2.18f,-6.19f));
                m.Turn(new Vector3(u,2.08f,-6.19f),28,8,.093f,.027f,(-.77f-.12f*(j%3),.255f,.068f),
                   (-.33f,.2f,.078f),(-.04f,.245f,.085f),(.055f,.105f,.049f));
            }
            Unit(-1.72f,-6.19f,3.77f,.035f,.27f);
        }
        for(int j=0;j<3;j++)SpawnProp("tin",PrimitiveType.Cylinder,new Vector3(x-3.32f+.215f*j,.92f,-9.21f),new Vector3(.115f,.086f,.115f),.19f);
        m.Show(t,"Occupied flats • fixtures",steel);
    }
}
