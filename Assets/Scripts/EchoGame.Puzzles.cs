using System.Collections;
using UnityEngine;

public partial class EchoGame
{
    // The phrase begins and ends on the same pipe.
    readonly int[] melody={2,0,1,2};
    readonly string[] pitchNames={"Low","Middle","High"};
    readonly AudioClip[] reeds=new AudioClip[3];
    int reedIndex;
    Coroutine song;
    int pressure=5; // A and C are running. B is dry.
    bool drained;
    readonly int[] couples={3,7,6};
    readonly float[] nextPipe=new float[3];
    readonly AudioClip[] drops=new AudioClip[10];
    int previousDrop;
    Transform reflection;

    void PlayTune(float wait)
    {
        if(wait==0) SilenceLine();
        // Keep the ambient wind chimes out of the interval between the
        // last note and the player's first attempt.
        nextChime=Mathf.Max(nextChime,Time.time+wait+6f);
        quietUntil=Time.time+wait+3.22f;
        song=StartCoroutine(Tune(wait));
    }

    IEnumerator Tune(float wait)
    {
        if(wait>0)yield return new WaitForSeconds(wait);
        for(int i=0;i<melody.Length;i++){
            narrator.PlayOneShot(reeds[melody[i]],.83f);
            yield return new WaitForSeconds(.64f);
        }
        song=null;
    }

    void StrikeReed(int id,Vector3 p)
    {
        if(!cabinLatch.locked)return;
        SilenceLine();
        PlaySfx(reeds[id],p,.8f,0);
        MakeSound(p,.53f);
        if(id!=melody[melody.Length-1-reedIndex]){
            reedIndex=0;
            if(captureSource)Caught();
            else PlaySfx(SoundFx.Rattle,p,.52f);
            return;
        }
        if(++reedIndex!=melody.Length)return;
        cabinLatch.locked=false;
        PlayLine("MeadowOpen");
        Guide();
    }

    string PipeStatus()
    {
        string Flag(int i)=>((pressure&(1<<i))!=0?"wet":"dry");
        return $"A {Flag(0)}     B {Flag(1)}     C {Flag(2)}";
    }

    void TurnValve(int index,Vector3 point)
    {
        pressure^=couples[index];
        PlaySfx(ratchet,point,.67f,.06f);
        PlayerSound(point,.47f);
        nextPilot=Time.time+6;
        if(pressure!=0){
            if(listenOnly || gauges!=null)ReadGauges();
            return;
        }
        drained=true;
        PlayLine("Drained");
        PlaySfx(lift,point,.52f,0,.78f);
    }

    void ReadGauges()
    {
        SilenceLine();
        gauges=StartCoroutine(GaugeReport());
    }

    IEnumerator GaugeReport()
    {
        yield return new WaitForSeconds(.35f);
        for(int i=0;i<3;i++){
            if((pressure & (1<<i))==0) continue;
            AudioClip label=LineClip("Water"+i);
            narrator.PlayOneShot(label);
            yield return new WaitForSeconds(label.length+.07f);
        }
        gauges=null;
    }

    void LeakAt(Vector3 p,float volume)
    {
        int id=(previousDrop+UnityEngine.Random.Range(1,drops.Length))%drops.Length;
        previousDrop=id;
        PlaySfx(drops[id],p,volume,.027f,muteMic:false);
        MakeSound(p,.095f,.51f,.8f,occlude:false,heard:false,byMonster:true);
    }

    void PipeLeaks()
    {
        if(drained || Vector3.Distance(head.position,devices[2].bounds.center)>9)return;
        for(int i=0;i<3;i++){
            if((pressure&(1<<i))==0 || Time.time<nextPipe[i])continue;
            nextPipe[i]=Time.time+UnityEngine.Random.Range(.85f,1.61f);
            LeakAt(devices[i+1].bounds.center+new Vector3(.19f,-.32f,0),.48f);
        }
    }

    void LoadDrowned()
    {
        // The answer is a reflection, even the orientation of her face.
        captureMat=new Material(Resources.Load<Shader>("Line/Reflection"));
        reflection=ProcMesh.Show("Other bank",head,TenantFace.Sculpt(true),captureMat,CaptureLayer);
        reflection.gameObject.SetActive(false);
    }

    void DrownedBeat(float t)
    {
        reflection.gameObject.SetActive(!listenOnly && t<1.44f);
        float k=Mathf.SmoothStep(0,1,t/.094f);
        float sink=Mathf.SmoothStep(0,1,(t-.44f)/.91f);
        reflection.localPosition=new Vector3(.002f*Mathf.Sin(t*51),-.023f+.147f*sink,.146f-.052f*k+.066f*sink);
        reflection.localRotation=Quaternion.Euler(8,177+Mathf.Sin(21*t)*2,164+19*k-28*sink);
        captureMat.SetFloat("_Seconds",t);
    }
}
