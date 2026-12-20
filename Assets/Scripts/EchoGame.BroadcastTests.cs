using System.Collections;
using UnityEngine;

public partial class EchoGame
{
    // Run each of -house, -meadow, -wedding, -rain with -selftest radio.
    IEnumerator TestBroadcast()
    {
        bool failed=false;
        void Check(bool ok,string what)
        {
            Debug.Log("[SelfTest] "+what+" = "+ok);
            failed|=!ok;
        }
        var src=receiver.GetComponent<AudioSource>();
        Check(src.clip && src.loop && src.spatialBlend==1 && src.clip.channels==1 &&
            Mathf.Abs(src.clip.length-84)<.1f && src.clip.name==receiver.Track,Mode+" / "+receiver.Track);
        Check(src.clip.loadState==AudioDataLoadState.Loaded && src.volume>0,"loaded and audible");
        Check(receiver.Pulses>1,"ongoing pulses");
        Debug.Log("[SelfTest] audio cursor "+src.timeSamples+" playing "+src.isPlaying);
        var rb=receiver.GetComponent<Rigidbody>();
        var start=receiver.transform.position;
        var toRadio=start-head.position;
        Check(toRadio.magnitude<3 && start.y>0,"receiver near start");
        if(Mode==RainMode)
        {
            Check(Physics.Raycast(head.position,toRadio.normalized,out var hit,ReachDistance,~(1<<2)) &&
                hit.rigidbody==rb,"radio reachable");
            Check(rooms.Count==9 && doorLinks.Count==11 && rainExit.locked,"floor topology");
            Check(ReachableRooms(RainStart).Count==9,"two open through routes");
            Check(rainSrc.clip && drops[0] && lift && StepClip(Feet).name.StartsWith("Tile"),"storm and wet steps");
            MakeSound(Feet,1,heard:false);
            yield return new WaitForSeconds(1.94f);
            CaptureEcho(Shot("rain_gallery.png"));
            Teleport(new Vector3(-14.47f,.05f,2.6f),136,6);
            MakeSound(head.position,1,heard:false);
            yield return new WaitForSeconds(1.53f);
            CaptureEcho(Shot("rain_gate.png"));
            Teleport(new Vector3(-10.32f,.05f,1.14f),24,1);
            MakeSound(head.position,1,heard:false);
            yield return new WaitForSeconds(2.36f);
            CaptureEcho(Shot("rain_tower.png"));
            RainSpawn();
        }
        Grab(rb);
        receiver.Step(1);
        yield return new WaitForSeconds(.25f);
        Check(held==rb && Mathf.Approximately(receiver.volume,.4f) && !receiver.CutPower(),"carry and turn up");
        for(int i=0;i<6;i++)receiver.Step(-1);
        int before=receiver.Pulses;
        yield return new WaitForSeconds(.64f);
        Check(src.volume==0 && receiver.Pulses==before,"zero stops audio and scans");
        for(int i=0;i<3;i++)receiver.Step(1);
        yield return new WaitForSeconds(.61f);
        Check(src.volume>0 && receiver.Pulses>before,"resume");
        Release(Vector3.forward);
        Check(receiver.CutPower() && src.volume==0,"cut power after release");
        if (Mode=="house")
        {
            silentWalk=true;
            float v=FootstepVolume*PersonalGain;
            int slot=soundIndex;
            PlayerSound(Feet,v);
            Check(Mathf.Approximately(PersonalSpeed,.25f) && Mathf.Approximately(soundParams[slot].x,.33f) &&
                Mathf.Approximately(FootstepGain*PersonalGain,.0875f),"quarter speed, step gain and 33 cm scan");
            slot=soundIndex;
            ProcessVoice(true,.8f,.03f);
            ProcessVoice(false,0,3.1f);
            Check(Mathf.Approximately(soundParams[slot].x,2.4f),"quarter voice scan");
            silentWalk=false;
            Check(PersonalGain==1 && PersonalSpeed==WalkSpeed,"shift release");
            cat.Pet();
            yield return new WaitForSeconds(.65f);
            var cp=cat.transform.position;
            var cam=head.GetComponent<Camera>();
            float fov=cam.fieldOfView;
            Teleport(cp+cat.transform.forward*.91f+cat.transform.right*.39f,0,0);
            yield return null;
            head.position=cp+cat.transform.forward*.97f+cat.transform.right*.44f+Vector3.up*.39f;
            head.LookAt(cp+Vector3.up*.24f);
            cam.fieldOfView=36;
            // Isolate one return from the meow and the preceding voice test.
            System.Array.Clear(soundParams,0,soundParams.Length);
            foreach(var wave in scans)wave?.impressions.Clear();
            MakeSound(head.position,1,heard:false);
            yield return new WaitForSeconds(.51f);
            head.position=cp+cat.transform.forward*.97f+cat.transform.right*.44f+Vector3.up*.39f;
            head.LookAt(cp+Vector3.up*.24f);
            CaptureEcho(Shot("cat_detail.png"));
            cam.fieldOfView=fov;
            head.localPosition=Vector3.up*1.6f;
            Teleport(new Vector3(-2,.05f,1),-90,9);
            monster.PlaceAt(new Vector3(-4.55f,.05f,1),90);
            yield return null;
            MakeSound(head.position,1,heard:false);
            yield return new WaitForSeconds(.91f);
            CaptureEcho(Shot("tenant_scan.png"));
            Check(monster.name=="The Tenant" && !monster.Hunting && !PlayerCaught,"Tenant cannot see a silent player");
        }
        if(monster)
        {
            Caught();
            Check(PlayerCaught && captureSource.clip.channels==2 && AudioListener.pause &&
                captureSource.clip.loadState==AudioDataLoadState.Loaded,"instant capture and mix isolation");
            CaptureEcho(Shot(Mode+"_strike.png"));
            yield return new WaitForSeconds(.16f);
            CaptureEcho(Shot(Mode+"_rush.png"));
            if(Mode=="house"){
                SetListening(true);
                yield return new WaitForSeconds(.49f);
                CaptureEcho(Shot("tenant_black.png"));
                SetListening(false);
            }
            yield return new WaitForSeconds(CaptureDuration);
            Check(!PlayerCaught && !AudioListener.pause,"mix and control restored");
        }
        if(Mode==RainMode)
        {
            Check(Vector3.Distance(body.transform.position,RainStart)<.24f,"respawn");
            monster.enabled=false;
            IntercomSignal(PanelPoint,1);
            Check(rainExit.locked && !drained,"flood blocks the intercom");
            Check(InspectStation(devices[0]) && clues==1,"engineer recording");
            Check(InspectStation(devices[2]) && pressure==2,"middle reverses all pipes");
            Check(InspectStation(devices[2]) && pressure==5,"valve is reversible");
            Check(InspectStation(devices[1]) && pressure==6,"first valve");
            Check(InspectStation(devices[3]) && pressure==0 && drained && rainExit.locked,"stairs drained");
            Check(InspectStation(devices[4],false) && manualCall,"emergency call reachable");
            UpdateBuzzer(true,1.2f);
            UpdateBuzzer(false,.1f);
            UpdateBuzzer(true,.41f);
            Check(rainExit.locked,"interrupted buzzer resets");
            UpdateBuzzer(true,1.12f);
            Check(!rainExit.locked,"no-mic route unlocks");
            rainExit.locked=true;
            Teleport(new Vector3(14.68f,.05f,-7.6f),90,4);
            rb.position=new Vector3(15.4f,.11f,-6.81f);
            rb.linearVelocity=Vector3.zero;
            for(int i=0;i<3;i++)receiver.Step(1);
            yield return new WaitForSeconds(.65f);
            Check(rainExit.locked,"quiet broadcast rejected");
            receiver.Step(1);
            yield return new WaitForSeconds(.65f);
            Check(!rainExit.locked && Time.time<intercomUntil,"40 percent radio unlocks");
            receiver.CutPower();
            rainExit.locked=true;
            ProcessVoice(true,.8f,.021f);
            ProcessVoice(false,0,3.1f);
            Check(!rainExit.locked,"voice unlocks");
            rainExit.Toggle(Feet);
            yield return new WaitForSeconds(1);
            yield return WalkInto(new Vector3(15,.05f,-7.6f),90,1.75f);
            Check(Escaped,"walk out through stairs");
        }
        if(failed) { Debug.LogError("[SelfTest] broadcast failed"); Application.Quit(2); }
    }

    IEnumerator FilmTenant()
    {
        if(!tenantFace)yield break;
        var cam=head.GetComponent<Camera>();
        int mask=cam.cullingMask;
        cam.cullingMask=1<<CaptureLayer;
        scanDraws?.Clear();
        var folder=System.IO.Directory.CreateDirectory(Shot("Tenant"));
        for(int i=0;i<66;i++){
            CaptureBeat(i/30f);
            CaptureEcho(System.IO.Path.Combine(folder.FullName,$"frame{i:D3}.png"));
        }
        cam.cullingMask=mask;
        Debug.Log("[SelfTest] Tenant recorded 66 frames");
    }
}
