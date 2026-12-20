using UnityEngine;
using System.Collections;

public partial class EchoGame
{
    // Stage a player by each object, then use the gameplay ray, collision
    // mask, reach and handlers. The final step is a physical threshold test.
    bool InspectStation(Collider target, bool press=true)
    {
        var c=target.bounds.center;
        var stand=c+target.transform.forward*1.24f;
        if(paperGuests.ContainsKey(target)) stand=new Vector3(c.x,0,0);
        stand.y=(Mode=="meadow"?GroundH(stand.x,stand.z):0)+.06f;
        Teleport(stand,0,0);
        head.LookAt(c);
        Physics.SyncTransforms();
        bool reached=Physics.Raycast(head.position,head.forward,out var ray,ReachDistance,
            ~((1<<2)|(1<<BallLayer)),QueryTriggerInteraction.Ignore) && ray.collider==target;
        Debug.Log($"[Story] {target.name} @ {c} hit {ray.collider?.name} ({ray.distance:F2} m) = {reached}");
        return reached && (Mode==WeddingMode ? WeddingInteraction(ray,press) : StoryHit(ray,press));
    }

    IEnumerator StoryTests()
    {
        bool failed=false;
        void Check(bool ok,string label)
        {
            Debug.Log("[Story] "+label+" = "+ok);
            failed|=!ok;
        }
        Check(directory.Count>=24 && pilot && page && ratchet,"case files");
        foreach(var line in directory.Keys) if(!LineClip(line)) Check(false,line);
        string clip=Mode=="house"?"Tenant":Mode=="meadow"?"BelowWater":Mode==WeddingMode?"SilkSplit":"LiftDrop";
        Check(captureSource && captureSource.clip.name==clip && captureSource.clip.channels==2,"loaded "+clip);
        if(Mode==WeddingMode) yield return TestWedding();
        else if(Mode==RainMode) yield return TestBroadcast();
        else
        {
            if(monster)monster.enabled=false;
            Door gate=Mode=="meadow"?cabinLatch:houseExit;
            gate.Toggle(Feet);
            Check(gate.locked && !gate.IsOpen && !Escaped,"no shortcut");
            Check(InspectStation(devices[2]) && !dialling && !PlayerCaught && gate.locked,"needs both clues");
            Check(InspectStation(devices[0]) && clues==1,"first recording");
            Check(InspectStation(devices[1]) && BothClues && notes.Count==2,"second recording");
            Check(PlanPath(Feet,Destination(),true)!=null,"route to puzzle");
            if(Mode=="house"){
                bool linked=true;
                for(int i=0;i<rooms.Count;i++)
                    linked &= PlanPath(RoomCenter(i),Destination(),true)!=null;
                Check(linked,"exchange reachable from every room");
            }else{
                SetListening(true);
                PlayTune(0);
                Check(LineBusy && nextChime>Time.time+5,"private melody has space");
                yield return new WaitForSeconds(3.42f);
                SetListening(false);
            }
            int count=soundsMade;
            ReplayLog();
            Guide();
            Check(currentLine==notes[1] && !string.IsNullOrEmpty(routeText) && count==soundsMade,"private log and guide");
            if(Mode=="house"){
                Check(InspectStation(devices[2]) && dialling,"exchange");
                foreach(int n in new[]{7,1,4,6}) NumberKey(n);
                Check(!dialling && gate.locked && currentLine=="Wrong","wrong number");
                InspectStation(devices[2]);
                foreach(int n in new[]{4,6,7,1}) NumberKey(n);
            }else{
                Check(InspectStation(devices[2]) && PlayerCaught && AudioListener.pause,"wrong note");
                yield return new WaitForSeconds(.21f);
                CaptureEcho(Shot("meadow_rush.png"));
                yield return new WaitForSeconds(CaptureDuration);
                Check(!PlayerCaught && BothClues && gate.locked && !AudioListener.pause,"memory after drowning");
                foreach(int i in new[]{4,3,2,4})Check(InspectStation(devices[i]),"pipe "+i);
            }
            Check(!gate.locked && !Escaped,"released but still inside");
            ProcessVoice(true,1,.02f);
            ProcessVoice(false,0,3.1f);
            yield return new WaitForSeconds(.46f);
            head.LookAt(devices[Mode=="house"?2:3].bounds.center);
            CaptureEcho(Shot("story_"+Mode+".png"));
            Vector3 start=Mode=="house"?new Vector3(50.15f,.06f,-10.5f):new Vector3(2,.18f,4.66f);
            float heading=Mode=="house"?90:0;
            Teleport(start,heading,0);
            gate.Toggle(start);
            yield return new WaitForSeconds(1.03f);
            yield return WalkInto(start,heading,1.8f);
            yield return null;
        }
        Check(Escaped && archive==(1<<Chapter) && NextChapter==(Chapter+1)%4,"walk out and save "+body.transform.position);
        if (Mode==RainMode)
        {
            // Emulate arriving with three previous stamps. Do not write the player's profile.
            archive=7;
            SaveEnding();
            yield return new WaitForSeconds(narrator.clip.length+1f);
            Check(NextChapter<0 && currentLine=="Final" && narrator.clip==LineClip("Final"),"all four lines connected");
        }
        Debug.Log("[Story] "+Mode+" "+(failed?"FAIL":"PASS"));
        if(failed) Application.Quit(2);
    }
}
