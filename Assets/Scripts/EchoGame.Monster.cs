using System.Collections.Generic;
using UnityEngine;

// The monster's side of the game: spawning it, and what happens when it catches you (or you get out).
public partial class EchoGame
{
    public const float SoundRange = RangeAtFullVolume;
    Monster monster;
    public Transform PlayerBody => body != null ? body.transform : null;
    public Vector3 PlayerHead => head.position;
    public bool PlayerCaught => caughtUntil > 0f;
    void SpawnMonster(Vector3 pos, float yawDeg)
    {
        var go = new GameObject("Monster");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0, yawDeg, 0);
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.28f;
        cc.height = 1.7f;                       // shorter than it looks: it stoops under door frames
        cc.center = new Vector3(0, 0.85f, 0);
        cc.stepOffset = 0.3f;
        cc.minMoveDistance = 0f;
        monster = go.AddComponent<Monster>();
        // Dark, and only shows up when a sound reaches it from close by (never by its own sounds)
        var mat = Tinted(Color.white * .83f);
        mat.SetFloat("_EchoStealth", 1f);
        mat.SetFloat("_EchoReach", 0.6f);
        monster.Init(this, mat);
    }

    // ------------------------------------------------------------------ caught

    float caughtUntil;
    Monster.Throat closeUp;
    Transform tenantFace;
    BridalCapture brideCapture;
    Material captureMat;
    AudioSource captureSource;
    bool captureActive, previousPause;
    int previousMask;
    internal const int CaptureLayer = 29;
    const float CaptureDuration = 2.2f;

    // Build both mesh and decoded audio at map load. Contact should never
    // wait for a resource load or for the next player Update.
    void LoadCapture()
    {
        captureSource = head.gameObject.AddComponent<AudioSource>();
        captureSource.playOnAwake = false;
        captureSource.clip = Resources.Load<AudioClip>(Mode == WeddingMode ? "Line/SilkSplit" :
            Mode == "house" ? "Broadcast/Tenant" : Mode == "meadow" ? "Line/BelowWater" : "Line/LiftDrop");
        captureSource.clip.LoadAudioData();
        captureSource.ignoreListenerPause = true;
        captureSource.spatialBlend = 0;
        captureSource.priority = 0;
        captureSource.volume = .72f;
        if (Mode == WeddingMode) brideCapture = new BridalCapture(head);
        else if (Mode == "meadow") LoadDrowned();
        else if (Mode == "house")
        {
            captureMat=new Material(Resources.Load<Shader>("Tenant"));
            tenantFace=ProcMesh.Show("The Tenant",head,TenantFace.Sculpt(),captureMat,CaptureLayer);
            tenantFace.gameObject.SetActive(false);
        }
        else
        {
            captureMat = Tinted(Color.white);
            captureMat.SetFloat("_Cull",0);
            closeUp = new Monster.Throat(head,captureMat,true);
            SetLayer(closeUp.root,CaptureLayer);
            closeUp.root.gameObject.SetActive(false);
        }
    }

    void PrepareCapture()
    {
        var cam = head.GetComponent<Camera>();
        previousMask = cam.cullingMask;
        cam.cullingMask = 1 << CaptureLayer;
        scanDraws?.Clear();
        captureActive = true;
        previousPause = AudioListener.pause;
        AudioListener.pause = true;
        captureSource.Play();
        CaptureBeat(0);
    }

    void CaptureBeat(float u)
    {
        if (reflection) { DrownedBeat(u); return; }
        if (brideCapture != null) { brideCapture.Pose(u,listenOnly); return; }
        if (tenantFace)
        {
            tenantFace.gameObject.SetActive(!listenOnly && u<1.27f);
            float snap = Mathf.SmoothStep(0,1,u/.082f);
            float tremor = Mathf.Sin(u*55)*Mathf.Exp(-5*u);
            float cock = Mathf.SmoothStep(0,1,(u-.56f)/.058f);
            tenantFace.localPosition=new Vector3(.023f-.025f*snap+.005f*tremor,.015f,.151f-.062f*snap+.011f*tremor+.016f*cock);
            tenantFace.localRotation=Quaternion.Euler(-4,174+9*snap,35-41*snap+25*cock+5*tremor);
            captureMat.SetFloat("_Bite",Mathf.Sin(u*94+Mathf.Sin(u*19))*.85f);
            captureMat.SetFloat("_Return",1-Mathf.SmoothStep(0,1,(u-1.08f)/.19f));
            return;
        }
        closeUp.root.gameObject.SetActive(!listenOnly && u<1.27f);
        float rush = Mathf.SmoothStep(0,1,u/.068f);
        float recoil = Mathf.Sin(57*u)*Mathf.Exp(-7*u);
        closeUp.root.localPosition = new Vector3(.045f*(1-rush)+recoil*.029f,.015f,.49f-.142f*rush+.044f*recoil);
        closeUp.root.localRotation = Quaternion.Euler(0,180+recoil*13,24-41*rush+13*recoil);
        closeUp.Open(.63f+.37f*rush+.12f*recoil+.062f*Mathf.Sin(u*106));
        captureMat.SetFloat("_Capture", 1-Mathf.SmoothStep(0,1,(u-.63f)/.64f));
    }

    void EndCapture()
    {
        if (!captureActive) return;
        captureActive = false;
        AudioListener.pause = previousPause;
        if (captureSource) captureSource.Stop();
        if (reflection) reflection.gameObject.SetActive(false);
        if (brideCapture != null) brideCapture.End();
        else if (tenantFace) tenantFace.gameObject.SetActive(false);
        else if (closeUp?.root) closeUp.root.gameObject.SetActive(false);
    }
    public int timesCaught;

    public void Caught()
    {
        if (PlayerCaught || Escaped || !captureSource) return;
        timesCaught++;
        SilenceLine();
        dialling=false;
        pullTime=routeUntil=0;
        if (Mode == WeddingMode) CancelWeddingCall();
        caughtUntil = Time.time + CaptureDuration;
        if (held != null) Release(Vector3.zero);
        PrepareCapture();
    }

    /// True while you're caught (controls are off). Afterwards you wake up back at the start.
    bool UpdateCaught()
    {
        if (caughtUntil == 0f) return false;
        if (Time.time < caughtUntil)
        {
            CaptureBeat(Time.time - caughtUntil + CaptureDuration);
            return true;
        }
        EndCapture();
        head.GetComponent<Camera>().cullingMask = previousMask;
        caughtUntil = 0f;
        if (Mode == WeddingMode) WeddingSpawn();
        else if (Mode == RainMode) RainSpawn();
        else if (Mode == "meadow") Teleport(meadowStartPos,meadowStartYaw,0);
        else Teleport(new Vector3(-5.5f, 0.05f, -5.3f), 0f, 0f);
        if(monster) monster.ResetToCorner();
        stamina = 1f;
        return false;
    }

    // ------------------------------------------------------------------ escape (the win)

    float OutsideX = 9.4f;         // past the way out's outer face (set when the building is built)
    float escapedAt;
    public bool Escaped => escapedAt > 0f;

    /// True once you've made it out through the front door. R plays again.
    bool UpdateEscape()
    {
        if (!Escaped)
        {
            Door gate = Mode == WeddingMode ? weddingExit : Mode == RainMode ? rainExit :
                Mode == "meadow" ? cabinLatch : houseExit;
            if (!gate || gate.locked || !gate.IsOpen || PlayerCaught) return false;
            Vector3 p = body.transform.position;
            if (Mode == "meadow" ? p.z < 5.98f || p.z > 10.5f || Mathf.Abs(p.x-2) > 3.12f :
                p.x < OutsideX) return false;
            escapedAt = Time.time;
            SaveEnding();
            if (monster != null) monster.enabled = false;   // it stays inside
            if (Mode == WeddingMode && monster) PlaySfx(chime,head.position-head.forward*2,.57f,0,.56f);
            if (held != null) Release(Vector3.zero);
            Debug.Log($"[Game] escaped after {Time.time - startTime:0} s (caught {timesCaught}x)");
            return true;
        }
        if (Input.GetKeyDown(KeyCode.R)) PlayAgain();
        else if (!CoopActive && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            GoTo(NextChapter < 0 ? null : chapters[NextChapter]);
        return true;
    }

    /// Switch worlds (or back to the title menu with null) by rebuilding the scene.
    void GoTo(string mode)
    {
        Mode = mode;
        Microphone.End(null);
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    Texture2D echoPrint;

    // Broken concentric paths, drawn once without consuming the game's random stream.
    static Texture2D MakeEchoPrint()
    {
        const int size = 1200;
        var pixels = new Color32[size * size];
        System.Array.Fill(pixels, new Color32(0,0,0,255));

        for (int ring = 0; ring < 42; ring++)
        {
            float r = 60 + ring * 12;
            for (int j = 0; j < 5200; j++)
            {
                float t = j * (Mathf.PI * 2 / 5200);
                float fold = Mathf.Sin(3*t + ring*.09f) + .44f*Mathf.Sin(7*t - ring*.13f);

                float d = r + fold * (r*.07f);
                int x = (int)(600 + d*Mathf.Cos(t));
                int y = (int)(600 + d*Mathf.Sin(t));
                if (x < 0 || y < 0 || x >= size || y >= size) continue;
                float light = (.58f + .42f*Mathf.Cos(ring*.55f - t*2));
                light *= Mathf.Clamp01((560-d)/140) * Mathf.Clamp01((d-50)/90);
                for (int k = -2; k <= 2; k++)
                for (int l = -2; l <= 2; l++)
                {
                    int index = x+k+size*(y+l);
                    if (index < 0 || index >= pixels.Length) continue;
                    float value = light / (1 + k*k + l*l);
                    if (value*255 > pixels[index].r) pixels[index] = new Color(value,value,value,1);
                }
            }
        }
        var print = new Texture2D(size,size,TextureFormat.RGBA32,true);
        print.SetPixels32(pixels);
        print.Apply(true,true);
        return print;
    }

    void OnDestroy()
    {
        EndCapture();
        brideCapture?.Dispose();
        if (captureMat) Destroy(captureMat);
        scanDraws?.Release();
        if (echoPrint != null) Destroy(echoPrint);
    }

    void OnGUIMenu()
    {
        if (echoPrint == null) echoPrint = MakeEchoPrint();
        var old = GUI.color;
        float w = Screen.width, h = Screen.height;
        float scale = Mathf.Min(w/1280, h/720);
        float diameter = scale * (820 + 10*Mathf.Sin(Time.unscaledTime*1.3f));
        var matrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(4*Time.unscaledTime, new Vector2(w*.75f,h*.5f));
        GUI.DrawTexture(new Rect(w*.75f-diameter/2,(h-diameter)/2,diameter,diameter), echoPrint);
        GUI.matrix = matrix;
        var label = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
        void Write(string message, float x, float y, int size, float alpha)
        {
            label.fontSize = Mathf.RoundToInt(size*scale);
            label.normal.textColor = new Color(1,1,1,alpha);
            GUI.Label(new Rect(w*.09f+x*scale,h*.5f+y*scale,600*scale,90*scale),message,label);
        }
        Write("E C H O   R O O M",0,-240,48,1);
        Write("Headphones recommended",2,-184,17,.6f);
        string[] entries = { "The House", "The Meadow", "Settings", "Co-op", "The Wedding Floor", "Black Rain   /   18F" };
        for (int i = 0; i < entries.Length; i++)
        {
            float y = -101 + 46*i;
            Write("0" + (i+1),3,y,15,.53f);
            Write(entries[i],55,y,27,.94f);
            int c=i<2 ? i : i>=4 ? i-2 : -1;
            if(c>=0 && (archive & (1<<c))!=0) Write("CLEARED",347,y,12,.63f);
        }
        Write("1 - 6   select       /       Tab   menu       /       Esc   quit",2,208,16,.62f);
        GUI.color = old;
    }

    void PlayAgain()
    {
        restarts++;
        Microphone.End(null);
        UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUIEscape()
    {
        if (!Escaped) return;
        float t = Time.time - escapedAt;
        var old = GUI.color;
        GUI.color = Gray(0.85f, 0.9f, 1f, Mathf.Clamp01(t / 2f));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
        textStyle.normal.textColor = Gray(0.05f, 0.08f, 0.12f, Mathf.Clamp01((t - 1f) / 1f));
        var ending = directory[codes[Chapter]+"Out"];
        var style = new GUIStyle(textStyle) { fontSize = Mathf.Clamp(Screen.height / 32, 14, 27) };
        string message = ending.title + "\n\n" + ending.body;
        if (NextChapter<0) message += "\n\n" + directory["Final"].body;
        string next = CoopActive ? "" : NextChapter<0 ? "ALL FOUR LINES COMPLETE     " : "Enter   /   "+titles[NextChapter]+"     ";
        GUI.Label(new Rect(Screen.width*.18f, Screen.height*.1f, Screen.width*.64f, Screen.height*.8f),
            $"{message}\n\n{(int)(escapedAt-startTime)/60}:{(int)(escapedAt-startTime)%60:00}     /     caught {timesCaught}x\n\n{next}R   replay     Tab   menu",style);
    }

}
