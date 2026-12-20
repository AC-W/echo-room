using UnityEngine;

public partial class EchoGame
{
    sealed class WeddingBell
    {
        public Collider strike;
        public bool answered;
        public Vector3 Point => strike.bounds.center + strike.transform.forward*.49f;
    }

    readonly WeddingBell[] bells=new WeddingBell[2];
    WeddingBell weddingCall;
    int knockCount, knocksPlayed, answerCount;
    float nextKnock, replyDeadline, settleAt, nextGuide;
    bool replying;
    string weddingMessage;
    float messageUntil;
    AudioClip chime, wood, seal, split;
    internal AudioClip Lament { get; private set; }
    internal AudioClip Silk { get; private set; }
    internal bool BrideCalling => weddingCall != null;

    void PrepareWeddingSounds()
    {
        chime=Resources.Load<AudioClip>("Wedding/Bell");
        wood=Resources.Load<AudioClip>("Wedding/Wood");
        seal=Resources.Load<AudioClip>("Wedding/Seal");
        split=Resources.Load<AudioClip>("Wedding/Split");
        Lament=Resources.Load<AudioClip>("Wedding/Lament");
        Silk=Resources.Load<AudioClip>("Wedding/Silk");
        nextGuide=Time.time+2;
    }

    void InstallBell(Transform t, int index)
    {
        // One solid stand and one broad target so a player can find it by ear.
        var hit=t.gameObject.AddComponent<BoxCollider>();
        hit.center=new Vector3(0,1.16f,0);
        hit.size=new Vector3(1.28f,2.32f,.51f);
        bells[index]=new WeddingBell { strike=hit };
        var m=new WeddingMesh();
        foreach(int s in new[]{-1,1}){
            m.Bar(new Vector3(.56f*s,1.02f,0),.085f,2.04f,.086f);
            m.Bar(new Vector3(.56f*s,.069f,0),.18f,.138f,.53f);
            m.Bar(new Vector3(.49f*s,1.93f,0),.045f,.48f,.058f,s*-42);
            for(int j=0;j<3;j++)
                m.Bar(new Vector3(.62f*s,2.08f+.055f*j,0),.33f+j*.1f,.05f,.13f);
            Lantern(m,new Vector3(s*.86f,1.74f,0),.61f);
        }
        m.Bar(new Vector3(0,2.24f,0),1.93f,.12f,.15f);
        m.Hoop(new Vector3(0,1.98f,0),.105f,.18f,.025f);
        m.Show(t,"Bell frame",paper);
        var casting=new WeddingMesh();
        casting.Turn(Vector3.zero,48,8,.022f,.02f,(.74f,.43f,.43f),(.84f,.36f,.36f),
            (1.12f,.325f,.325f),(1.58f,.293f,.293f),(1.73f,.24f,.24f),(1.8f,.095f,.095f),(1.81f,0,0));
        casting.Bead(new Vector3(0,.748f,0),.084f);
        casting.Thread(.017f,new Vector3(0,.74f,0),new Vector3(0,.43f,0));
        casting.Show(t,"Cast bronze",lacquer);
        var trim=new WeddingMesh();
        foreach(float y in new[]{.84f,.89f,1.5f,1.56f}){
            float r=y<1?.37f:.31f;
            trim.Hoop(new Vector3(0,y,0),r,r,.012f,true);
        }
        trim.Happiness(new Vector3(0,1.21f,.346f),.45f);
        trim.Show(t,"Marriage seal",goldThread);
    }

    string WeddingHint()
    {
        if (!weddingExit.locked) return "Both bells answered. Open the gate at the far end of the hall.";
        return "Follow the chimes. At both bells, count her knocks. After the high chime, tap E that many times.";
    }

    // Existing interaction ray, reach and focus tones apply to the entire stand.
    bool WeddingInteraction(RaycastHit hit, bool press)
    {
        if(TouchGuest(hit,press)) return true;
        foreach(var bell in bells){
            if(hit.collider!=bell.strike) continue;
            FocusCue(bell.strike,hit.point,1.88f);
            if(!BothClues){
                prompt=StoryGoal();
                if(press)Guide();
            }else if(bell.answered){
                prompt="This bell has been answered.";
            }else if(weddingCall==null){
                prompt="[E] ask the bride     ·     Count her knocks";
                if(press)BeginWeddingCall(bell);
            }else if(press && weddingCall==bell) ReplyToBride();
            return true;
        }
        if(hit.collider.GetComponentInParent<Door>()!=weddingExit || !weddingExit.locked) return false;
        FocusCue(weddingExit,hit.point,.64f);
        prompt="The stair gate is bound. Answer both wedding bells.";
        if(press){
            PlaySfx(SoundFx.Rattle,hit.point,.72f);
            PlayerSound(hit.point+hit.normal*.1f,.34f);
            nextGuide=Time.time+.65f;
        }
        return true;
    }

    void BeginWeddingCall(WeddingBell bell)
    {
        SilenceLine();
        weddingCall=bell;
        knockCount=Random.Range(2,5);
        knocksPlayed=answerCount=0;
        replying=false;
        messageUntil=settleAt=0;
        nextKnock=Time.time+.88f;
        PlaySfx(chime,bell.Point,.66f,0,.72f);
        MakeSound(bell.Point,.55f,heard:false);
        if(monster) monster.InviteBride();
    }

    void ReplyToBride()
    {
        if(!replying || Time.time>replyDeadline || ++answerCount>knockCount){
            FinishWeddingCall(false);
            return;
        }
        PlaySfx(wood,weddingCall.Point,.68f,0,1.24f);
        MakeSound(weddingCall.Point,.24f,heard:false);
        if(answerCount==knockCount) settleAt=Time.time+.45f;
    }

    void CancelWeddingCall()
    {
        weddingCall=null;
        replying=false;
        settleAt=messageUntil=0;
        nextGuide=Time.time+5;
    }

    void FinishWeddingCall(bool correct)
    {
        var bell=weddingCall;
        CancelWeddingCall();
        messageUntil=Time.time+3.6f;
        if(correct){
            bell.answered=true;
            TurnGuests(bell.Point);
            weddingExit.locked=!(bells[0].answered && bells[1].answered);
            if(!weddingExit.locked) PlayLine("WeddingOpen");
            weddingMessage=weddingExit.locked ? "One bell remains. Follow its chime." : "The stair gate is free. Follow the lanterns.";
            PlaySfx(seal,bell.Point,.68f,0);
            MakeSound(bell.Point,.73f,heard:false);
            if(monster) monster.ReleaseBride();
            nextGuide=Time.time+2.4f;
        }else{
            weddingMessage="She heard the wrong answer. Move.";
            PlaySfx(split,bell.Point,.8f,0);
            MakeSound(bell.Point,1,heard:false);
            Accent(1);
            if(monster) monster.HuntBell(bell.Point);
            nextGuide=Time.time+10;
        }
    }

    void UpdateWedding()
    {
        if(weddingCall!=null){
            Vector3 at=weddingCall.Point;
            if(!replying && Time.time>=nextKnock){
                if(knocksPlayed<knockCount){
                    PlaySfx(wood,at,.9f,0);
                    MakeSound(at,.32f,.89f,1.15f,true,false,true);
                    knocksPlayed++;
                    nextKnock=Time.time+.53f;
                }else{
                    replying=true;
                    replyDeadline=Time.time+5;
                    PlaySfx(chime,at,.57f,0,1.51f);
                    MakeSound(at,.36f,heard:false,byMonster:true);
                }
            }
            prompt=replying ? $"[E] return her knocks     ·     {answerCount} tapped"
                             : "Listen. Wait for the high chime.";
            if(Vector3.Distance(head.position,at)>2.65f) FinishWeddingCall(false);
            else if(settleAt>0 && Time.time>=settleAt) FinishWeddingCall(true);
            else if(replying && Time.time>replyDeadline) FinishWeddingCall(false);
        }
        if(Time.time<messageUntil) prompt=weddingMessage;
        if(!BothClues || LineBusy || weddingCall!=null || Time.time<nextGuide) return;
        // Guide the player acoustically, even in V mode. No free global reveal.
        Vector3 source=new(14.77f,1.25f,0);
        if(weddingExit.locked){
            var near=bells[0];
            if(near.answered || (!bells[1].answered && (head.position-bells[1].Point).sqrMagnitude < (head.position-near.Point).sqrMagnitude)) near=bells[1];
            source=near.Point;
        }
        var note=weddingExit.locked?chime:seal;
        PlaySfx(note,source,.84f,0,weddingExit.locked?.82f:.76f);
        MakeSound(source,.37f,.65f,1.65f,true,false,true);
        nextGuide=Time.time+8;
    }
}
