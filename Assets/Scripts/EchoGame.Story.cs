using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Fourth Line. Clues and physical locks live for one visit to a map.
// Only crossing a threshold writes a chapter ending to the local profile.
public partial class EchoGame
{
    const string ArchiveKey="fourthLine.completed.v1";
    static readonly string[] chapters={"house","meadow",WeddingMode,RainMode};
    static readonly string[] codes={"House","Meadow","Wedding","Rain"};
    static readonly string[] titles={"The House","The Meadow","The Wedding Floor","Black Rain"};
    int Chapter => Array.IndexOf(chapters,Mode);
    int archive;
    int NextChapter
    {
        get {
            for(int i=1;i<=chapters.Length;i++){
                int c=(Chapter+i)%chapters.Length;
                if((archive&(1<<c))==0)return c;
            }
            return -1;
        }
    }

    [Serializable] sealed class Dispatch { public string key,title,body; }
    [Serializable] sealed class DirectoryTape { public Dispatch[] lines; }
    readonly Dictionary<string,Dispatch> directory=new();
    readonly Dictionary<Collider,int> stations=new();
    readonly List<Collider> devices=new();
    readonly List<string> notes=new();
    AudioSource narrator;
    AudioClip pilot,page,ratchet;
    float captionUntil,routeUntil,nextPilot,quietUntil;
    string currentLine,routeText="";
    int replayCursor;
    Coroutine gauges;
    bool VoiceOn => narrator && narrator.isPlaying;
    bool LineBusy => VoiceOn || Time.time<quietUntil;
    Door houseExit, cabinLatch;
    int clues;
    bool BothClues => (clues & 3)==3;
    bool dialling;
    string dialled="";
    const string PhoneCode="4671";
    bool EmergencyBypass => !micOk || !receiver || receiver.transform.position.y < -1;
    bool manualCall;
    float pullTime;

    void StartStory()
    {
        archive=SelfTestRun ? 0 : PlayerPrefs.GetInt(ArchiveKey,0)&15;
        if(inMenu)return;
        var tape=JsonUtility.FromJson<DirectoryTape>(Resources.Load<TextAsset>("Line/Messages").text);
        foreach(var d in tape.lines)directory.Add(d.key,d);
        narrator=gameObject.AddComponent<AudioSource>();
        narrator.playOnAwake=false;
        narrator.priority=9;
        narrator.spatialBlend=0;
        narrator.volume=.66f;
        pilot=LineClip("Pilot");
        page=LineClip("Page");
        ratchet=LineClip("Valve");
        if(Mode=="house"){
            Device("Living room recorder",new Vector3(-5.34f,1.42f,-6.826f),0);
            Device("Study recorder",new Vector3(2.174f,1.42f,4.44f),90);
            Device("Exchange",new Vector3(50.83f,1.43f,-9.52f),-90,Panel.Phone);
        }
        if(Mode=="meadow"){
            cabinLatch=MakeDoor(2,5.5f,true,true);
            cabinLatch.name="Cabin latch";
            Device("Music box",new Vector3(.72f,1.46f,5.319f),180,Panel.Cylinder);
            Device("Field book",OnGround(3.54f,-11.8f,1.32f),0,Panel.Book);
            for(int i=0;i<3;i++){
                reeds[i]=LineClip("Reed"+i);
                Device(pitchNames[i]+" pipe",OnGround(1.26f+.74f*i,-13.65f,1.29f),0,Panel.Chime,i);
            }
        }
        if(Mode==RainMode){
            Device("Service phone",new Vector3(-11.4f,1.41f,-.175f),180,Panel.Phone);
            for(int i=0;i<3;i++)Device("Valve "+"ABC"[i],new Vector3(.207f,1.33f,-3.43f+i*.88f),90,Panel.Wheel,i);
            Device("Stair call",PanelPoint,-90,Panel.Pull);
        }
        PlayLine(codes[Chapter]+"In");
        nextPilot=Time.time+2.5f;
    }

    static AudioClip LineClip(string name)=>Resources.Load<AudioClip>("Line/"+name);

    void PlayLine(string key,bool remember=false)
    {
        SilenceLine();
        replayCursor=0;
        currentLine=key;
        if(remember && !notes.Contains(key))notes.Add(key);
        narrator.clip=LineClip(key);
        narrator.Play();
        captionUntil=Time.time+Mathf.Max(4.6f,narrator.clip.length+.36f);
    }

    void SilenceLine()
    {
        if(song!=null){ StopCoroutine(song); song=null; }
        if(gauges!=null){ StopCoroutine(gauges); gauges=null; }
        narrator.Stop();
        captionUntil=quietUntil=0;
    }

    // Replay evidence in reverse discovery order without touching the prop
    // a second time. Always include the opening, even if it was cut short.
    void ReplayLog()
    {
        int index=replayCursor%(notes.Count+1);
        string key=index==notes.Count ? codes[Chapter]+"In" : notes[notes.Count-1-index];
        PlayLine(key);
        if(key=="Melody") PlayTune(narrator.clip.length+.21f);
        replayCursor=index+1;
    }

    void SaveEnding()
    {
        archive|=1<<Chapter;
        if(!SelfTestRun){
            PlayerPrefs.SetInt(ArchiveKey,archive);
            PlayerPrefs.Save();
        }
        PlayLine(codes[Chapter]+"Out");
        if(NextChapter<0)StartCoroutine(LastCall());
    }

    IEnumerator LastCall()
    {
        yield return new WaitForSeconds(narrator.clip.length+.65f);
        PlayLine("Final");
    }

    // Subtitles and the log stay off in sound-only mode. The recording itself
    // is private. Pressing a physical key or turning a valve has a world sound.
    bool StoryHit(RaycastHit hit,bool press)
    {
        if(!stations.TryGetValue(hit.collider,out int id))return false;
        var spot=devices[id];
        var at=spot.bounds.center+spot.transform.forward*.18f;
        bool focus=listenOnly && lastFocusTarget!=spot && Time.time>=nextFocusCue;
        if(focus && Mode=="meadow" && id>=2 && BothClues && !LineBusy){
            focusTarget=lastFocusTarget=spot;
            nextFocusCue=Time.time+.24f;
            PlaySfx(reeds[id-2],at,.26f,0,muteMic:false);
        }else FocusCue(spot,at,1.46f+id*.08f);
        prompt="[E]  "+spot.name;
        if(Mode=="house" && id==2){
            prompt=houseExit.locked ? "[E]  Use the switchboard" : "The door beside the exchange is unlocked.";
            if(press && houseExit.locked){
                if(!BothClues){ Guide();return true; }
                dialling=true;
                dialled="";
                PlayLine("Recall");
            }
            return true;
        }
        if(Mode=="meadow" && id>=2){
            if(press){
                if(!BothClues) Guide();
                else StrikeReed(id-2,at);
            }
            return true;
        }
        if(Mode==RainMode && id>0){
            if(id==4){
                if(!drained)prompt="Stairwell flooded.  [Q]  Find the pump controls";
                else if(!rainExit.locked)prompt="Stairs released. Open the door.";
                else if(EmergencyBypass){
                    manualCall=true;
                    prompt=$"Hold E to sound the emergency buzzer   {Mathf.RoundToInt(pullTime/1.5f*100)}%";
                }else prompt="Speak loudly or play the radio here at 40% or more.";
                if(press&&!drained)Guide();
                return true;
            }
            prompt=drained ? "The pipe is dry." : $"[E]  Turn {spot.name}     /     {PipeStatus()}";
            if(press && !drained){
                if(clues==0)Guide();
                else TurnValve(id-1,at);
            }
            return true;
        }
        if(!press)return true;
        clues|=1<<id;
        PlaySfx(page,at,.4f);
        PlayerSound(at,.16f*PersonalGain);
        if(Mode=="house")PlayLine(id==0?"Receipt":"Study",true);
        else if(Mode=="meadow"){
            PlayLine(id==0?"Melody":"Mirror",true);
            if(id==0)PlayTune(narrator.clip.length+.21f);
        }else PlayLine("Pumps",true);
        nextPilot=Time.time+5;
        return true;
    }

    void NumberKey(int digit)
    {
        if(!dialling || !BothClues || !houseExit.locked)return;
        if(dialled.Length==0)SilenceLine();
        dialled+=digit;
        Vector3 p=devices[2].bounds.center+Vector3.left*.24f;
        PlaySfx(pilot,p,.59f,0,.92f+.085f*digit);
        PlayerSound(p,.14f*PersonalGain);
        if(dialled.Length!=4)return;
        dialling=false;
        if(dialled==PhoneCode){
            houseExit.locked=false;
            PlayLine("HouseOpen");
            PlaySfx(SoundFx.Creak,p,.4f);
            MakeSound(p,.44f);
        }else{
            PlayLine("Wrong");
            PlaySfx(SoundFx.Rattle,p,.8f);
            MakeSound(p,1);
        }
    }

    string StoryGoal()
    {
        if(Mode=="house"){
            if((clues&1)==0)return "Play the living room tape beside the sofa.";
            if(!BothClues)return "Find the second recorder on the study wall.";
            if(!houseExit.locked)return "Open the last door beside the exchange and step outside.";
            if(dialling)return "Dial both pairs, earliest call first. Hold H to check the call log.";
            return "Cross the east wing to the switchboard. Use Q at each doorway.";
        }
        if(Mode=="meadow"){
            if(!cabinLatch.locked)return "Return to the porch. Open the cabin door and go inside.";
            if((clues&1)==0)return "Wind the music box on the cabin porch behind you.";
            if(!BothClues)return "Read the field book beside the pond bench.";
            return "Play the tune backwards on the three pond pipes.  F replays the original.";
        }
        if(Mode==RainMode){
            if(clues==0)return "Read the service phone inside flat 1801.";
            if(!drained)return "In laundry 1803 each wheel switches its pipe and its neighbours. Drain all three.";
            if(rainExit.locked && EmergencyBypass)return "Back of 1804. Play the radio at 40% or hold E at the stair buzzer.";
            return RainHint();
        }
        if((clues&1)==0)return "Read a paper guest’s invitation at the west end of the hall.";
        if(!BothClues)return "Read a second invitation at the east end of the hall.";
        return WeddingHint();
    }

    void UpdateStory()
    {
        UpdateBuzzer(manualCall && Input.GetKey(KeyCode.E),Time.deltaTime);
        UpdateStoryInputs();
    }

    void UpdateBuzzer(bool pulling,float elapsed)
    {
        if(!pulling || !drained || !rainExit.locked)pullTime=0;
        else if((pullTime+=elapsed)>=1.5f){
            PlaySfx(SoundFx.Rattle,PanelPoint,.65f);
            IntercomSignal(PanelPoint,1);
            pullTime=0;
        }
    }

    void UpdateStoryInputs()
    {
        if(dialling){
            if(Vector3.Distance(head.position,devices[2].bounds.center)>2.35f || held)dialling=false;
            else{
                if(Input.GetKeyDown(KeyCode.Backspace)&&dialled.Length>0)dialled=dialled[..^1];
                for(int i=0;i<10;i++)
                    if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0+i))||Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0+i))) NumberKey(i);
                if(dialling)prompt="0–9   /   "+dialled.PadRight(4,'_')+"      Backspace   erase     E   replay";
            }
        }
        if(BrideCalling || PlayerCaught)return;
        if(Input.GetKeyDown(KeyCode.J)) ReplayLog();
        if(Mode=="meadow" && cabinLatch.locked && (clues&1)!=0 && (!held || held!=bucketRb) && Input.GetKeyDown(KeyCode.F))PlayTune(0);
        if(Input.GetKeyDown(KeyCode.Q)){
            Guide();
            if(Mode==RainMode && clues!=0 && !drained &&
                Vector3.Distance(head.position,devices[2].bounds.center)<3) ReadGauges();
        }
        else if(Time.time>=nextPilot && !dialling && Time.time>quietUntil) Guide(false);
    }
}

