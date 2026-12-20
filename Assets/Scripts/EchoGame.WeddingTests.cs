using System.Collections;
using UnityEngine;

// Standalone: -wedding -selftest wedding. Renders the game camera with the original
// echo pass. This test doesn't open a microphone, enable lighting or edit settings.
public partial class EchoGame
{
    // -wedding -selftest last. Record the isolated game camera for the spoiler preview.
    IEnumerator FilmLastEcho()
    {
        if (brideCapture==null) { Debug.LogError("Use -wedding"); yield break; }
        var cam=head.GetComponent<Camera>();
        int mask=cam.cullingMask;
        cam.cullingMask=1<<CaptureLayer;
        scanDraws?.Clear();
        var folder=System.IO.Directory.CreateDirectory(Shot("LastEcho"));
        for(int i=0;i<66;i++){
            brideCapture.Pose(i/30f,false);
            CaptureEcho(System.IO.Path.Combine(folder.FullName,$"frame{i:D3}.png"));
        }
        brideCapture.Pose(0,true);
        CaptureEcho(Shot("wedding_blind_capture.png"));
        cam.cullingMask=mask;
        Debug.Log("[Wedding] recorded 66 frames");
        yield break;
    }

    IEnumerator TestWedding()
    {
        bool failed=false;
        void Check(bool ok,string label){
            Debug.Log("[Wedding] "+label+" = "+ok);
            failed |= !ok;
        }
        if(Mode!=WeddingMode){Debug.LogError("[Wedding] Use -wedding");yield break;}
        Check(monster && monster.name=="The Unanswered Bride" && chime && wood && split && seal && Silk && Lament, "bride and six sounds");
        Check(weddingExit.locked && rooms.Count==9 && doorLinks.Count==14,"gate and floor plan");
        foreach(var r in rooms)
            Check(PlanPath(WeddingStart,new Vector3((r.x0+r.x1)/2,0,(r.z0+r.z1)/2),true)!=null,r.name);
        Check(ReachableRooms(WeddingStart).Count>=5,"open return routes");
        monster.ResetToCorner();
        Teleport(new Vector3(-12.72f,.05f,0),90,6);
        yield return null;
        int before=soundsMade;
        ProcessVoice(true,1,.02f);
        ProcessVoice(false,0,3.1f);
        Check(soundsMade>before,"voice sends a scan");
        yield return new WaitForSeconds(1.68f);
        CaptureEcho(Shot("wedding_hall.png"));
        SetListening(true);
        yield return new WaitForSeconds(.45f);
        CaptureEcho(Shot("wedding_black.png"));
        SetListening(false);

        Teleport(new Vector3(-3.75f,.05f,-3.45f),180,6);
        yield return null;
        MakeSound(Feet,1,heard:false);
        yield return new WaitForSeconds(1.54f);
        CaptureEcho(Shot("wedding_bell.png"));
        Teleport(new Vector3(3.75f,.05f,.03f),90,2);
        monster.PlaceAt(new Vector3(6.53f,.05f,.03f),-90);
        yield return null;
        MakeSound(Feet,1,heard:false);
        yield return new WaitForSeconds(1.21f);
        CaptureEcho(Shot("wedding_bride.png"));
        monster.PlaceAt(new Vector3(8.6f,.05f,.03f),-90);
        yield return new WaitForSeconds(.39f);
        CaptureEcho(Shot("wedding_frozen.png"));
        monster.ResetToCorner();
        Check(InspectStation(WitnessAt(false)) && clues==1,"family invitation");
        Check(InspectStation(WitnessAt(true)) && BothClues,"bride invitation");
        bool Sample(int index){
            return Physics.Raycast(head.position,head.forward,out var hit,ReachDistance,~((1<<2)|(1<<BallLayer))) &&
                hit.collider==bells[index].strike && WeddingInteraction(hit,true);
        }
        Teleport(new Vector3(-3.75f,.05f,-5.44f),180,17);
        monster.PlaceAt(new Vector3(-3.75f,.05f,-2.74f),180);
        yield return null;
        Check(Sample(0)&&BrideCalling,"start with E");
        Check(Sample(0)&&!BrideCalling&&monster.Hunting&&Vector3.Distance(monster.LastHeard,bells[0].Point)<.01f,"early reply draws bride to sound");
        float stop=Time.time+6;
        while(!PlayerCaught&&Time.time<stop)yield return null;
        Check(PlayerCaught,"physical contact");
        if(!PlayerCaught)Caught();
        foreach(var at in new[]{0,.2f,.93f,1.63f,1.95f}){
            while(PlayerCaught && Time.time<caughtUntil-CaptureDuration+at)yield return null;
            CaptureEcho(Shot($"wedding_caught_{Mathf.RoundToInt(at*100)}.png"));
        }
        yield return new WaitForSeconds(1.05f);
        Check(!AudioListener.pause && head.GetComponent<Camera>().cullingMask!=1<<CaptureLayer,"mix and camera restored");
        Check(!PlayerCaught && !monster.IsAwake && Vector3.Distance(body.transform.position,WeddingStart)<.2f,"capture and respawn");
        for(int i=0;i<2;i++){
            float sign=i==0?-1:1;
            Teleport(new Vector3(3.75f*sign,.05f,5.44f*sign),i==0?180:0,17);
            yield return null;
            Check(Sample(i)&&BrideCalling,"bell "+i+" reachable");
            stop=Time.time+4.5f;
            while(!replying && Time.time<stop) yield return null;
            Check(replying && knocksPlayed==knockCount && knocksPlayed>=2 && knocksPlayed<=4,"knock pattern and high chime");
            int n=knocksPlayed;
            for(int j=0;j<n;j++){
                yield return new WaitForSeconds(.22f);
                Sample(i);
            }
            yield return new WaitForSeconds(.75f);
            Check(bells[i].answered && !BrideCalling && weddingExit.locked==(i==0),"seal "+i);
        }
        Teleport(new Vector3(13.94f,.05f,0),90,0);
        yield return null;
        weddingExit.Toggle(body.transform.position);
        yield return new WaitForSeconds(1.05f);
        yield return WalkInto(new Vector3(14.2f,.05f,0),90,1.52f);
        yield return null;
        Check(Escaped,"walk through gate");
        Debug.Log("[Wedding] "+(failed?"FAIL":"PASS"));
        if(failed)Application.Quit(1);
    }
}
