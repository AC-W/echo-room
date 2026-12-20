using System.Collections.Generic;
using UnityEngine;

// Co-op: other players, and the sounds they make.
//  - Every sound a player makes (voice, footsteps, bumps, doors) is sent to the others and lights up the world there too.
//  - How much of another player's sound you see depends on you: it looks dimmer the farther you are from it,
//    and dimmer again if something (a wall, a tree, the cabin) is between you and it.
//  - Other players are figures that show up when a sound reaches them, like everything else.
//  - The host picks the world; players who joined follow the host. The monster and the cat stay out of co-op games.
public partial class EchoGame
{
    const float RemoteSeeRange = 30f;          // another player's sounds fade to nothing this far from you
    const float RemoteBlockedFactor = 0.35f;   // ...and look this much dimmer with something in the way
    const float AvatarFollow = 14f;            // smoothing of other players' movement

    static bool CoopActive => CoopNet.I != null && CoopNet.I.role != CoopNet.Role.Off;
    static bool coopArgsHandled;

    static byte ModeByte(string m) => m == "house" ? (byte)1 : m == "meadow" ? (byte)2 : m == WeddingMode ? (byte)3 : m == RainMode ? (byte)4 : (byte)0;
    static string ModeName(byte b) => b == 1 ? "house" : b == 2 ? "meadow" : b == 3 ? WeddingMode : b == 4 ? RainMode : null;
    static int SoundBlockMask => ~((1 << 1) | (1 << 2) | (1 << Cat.Layer));   // balls, players, creatures don't block

    readonly Dictionary<byte, Transform> avatars = new Dictionary<byte, Transform>();
    Material avatarMat;
    public int remoteSoundsShown;

    /// Command line: -host, or -join <address> (once per run).
    static void HandleCoopArgs()
    {
        if (coopArgsHandled) return;
        coopArgsHandled = true;
        var args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-host") >= 0) CoopNet.Ensure().StartHost();
        int j = System.Array.IndexOf(args, "-join");
        if (j >= 0 && j + 1 < args.Length) CoopNet.Ensure().StartClient(args[j + 1]);
    }

    /// A sound the player makes: shown here, and sent to the other players.
    void PlayerSound(Vector3 pos, float volume, float brightness = 1f, float lifetime = -1f, bool occlude = true)
    {
        MakeSound(pos, volume, brightness, lifetime, occlude);
        if (CoopActive) CoopNet.I.SendSound(ModeByte(Mode), pos, volume, brightness, lifetime, occlude);
    }

    /// Players who joined go wherever the host is. True if a world switch has started.
    bool FollowHost()
    {
        var net = CoopNet.I;
        if (net == null || net.role != CoopNet.Role.Client || !net.Connected || net.HostMode == 0) return false;
        string want = ModeName(net.HostMode);
        if (want == Mode) return false;
        inSettings = inCoopPage = false;
        GoTo(want);
        return true;
    }

    void UpdateCoop()
    {
        var net = CoopNet.I;
        if (net == null || net.role == CoopNet.Role.Off) { ClearAvatars(); return; }
        byte my = ModeByte(inMenu ? null : Mode);
        if (body != null) net.SendState(my, body.transform.position, yaw, pitch);

        while (net.sounds.Count > 0)
        {
            var e = net.sounds.Dequeue();
            if (my != 0 && e.mode == my && head != null) RemoteSound(e);
        }

        foreach (var rem in net.remotes.Values)
        {
            if (!avatars.TryGetValue(rem.id, out var av) || av == null) avatars[rem.id] = av = MakeAvatar(rem.id, rem.pos, rem.yaw);
            bool here = my != 0 && rem.mode == my;
            if (av.gameObject.activeSelf != here) { av.gameObject.SetActive(here); av.position = rem.pos; }
            if (!here) continue;
            float k = 1f - Mathf.Exp(-AvatarFollow * Time.deltaTime);
            av.position = Vector3.Lerp(av.position, rem.pos, k);
            av.rotation = Quaternion.Slerp(av.rotation, Quaternion.Euler(0, rem.yaw, 0), k);
        }
        List<byte> gone = null;
        foreach (var id in avatars.Keys) if (!net.remotes.ContainsKey(id)) (gone ?? (gone = new List<byte>())).Add(id);
        if (gone != null) foreach (var id in gone) { if (avatars[id] != null) Destroy(avatars[id].gameObject); avatars.Remove(id); }
    }

    /// Another player's sound, as you see it: the farther away, and the more is in the way, the dimmer.
    void RemoteSound(CoopNet.SoundEvent e)
    {
        Vector3 ear = head.position;
        float seen = Mathf.Clamp01(1f - Vector3.Distance(ear, e.pos) / RemoteSeeRange);
        if (seen <= 0f) return;
        if (Physics.Linecast(ear, e.pos + Vector3.up * 0.5f, SoundBlockMask, QueryTriggerInteraction.Ignore))
            seen *= RemoteBlockedFactor;
        MakeSound(e.pos, e.volume, e.brightness * seen, e.lifetime, e.occlude);
        remoteSoundsShown++;
    }

    Transform MakeAvatar(byte id, Vector3 pos, float yawDeg)
    {
        if (avatarMat == null) avatarMat = Tinted(Color.white);
        var root = new GameObject("Player " + (id + 1)).transform;
        root.position = pos;
        root.rotation = Quaternion.Euler(0, yawDeg, 0);
        Prim(PrimitiveType.Capsule, root, new Vector3(0, 0.8f, 0), new Vector3(0.5f, 0.75f, 0.42f), avatarMat);
        Prim(PrimitiveType.Sphere, root, new Vector3(0, 1.6f, 0), new Vector3(0.27f, 0.3f, 0.29f), avatarMat);
        Prim(PrimitiveType.Sphere, root, new Vector3(0, 1.58f, 0.13f), new Vector3(0.08f, 0.06f, 0.08f), avatarMat);   // nose: which way they face
        foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Transform t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = Cat.Layer;
        TrackScanTarget(root);
        return root;
    }

    void ClearAvatars()
    {
        if (avatars.Count == 0) return;
        foreach (var av in avatars.Values) if (av != null) Destroy(av.gameObject);
        avatars.Clear();
    }

    // ------------------------------------------------------------------ the co-op page (4 on the title menu)

    bool inCoopPage, typingAddress;
    string addressText = "";

    void OpenCoopPage()
    {
        inCoopPage = true;
        typingAddress = false;
        CoopNet.Ensure();
    }

    void UpdateCoopPage()
    {
        var net = CoopNet.Ensure();
        if (typingAddress)
        {
            foreach (char c in Input.inputString)
            {
                if (c == '\b') { if (addressText.Length > 0) addressText = addressText.Substring(0, addressText.Length - 1); }
                else if (c == '\n' || c == '\r')
                {
                    typingAddress = false;
                    addressText = addressText.Trim();
                    if (addressText.Length > 0)
                    {
                        PlayerPrefs.SetString("coopAddress", addressText);
                        PlayerPrefs.Save();
                        net.StartClient(addressText);
                    }
                    return;
                }
                else if ((char.IsLetterOrDigit(c) || c == '.' || c == '-') && addressText.Length < 64) addressText += c;
            }
            return;
        }
        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Tab)) { inCoopPage = false; return; }
        if (Input.GetKeyDown(KeyCode.H)) net.StartHost();
        if (Input.GetKeyDown(KeyCode.J)) { typingAddress = true; addressText = PlayerPrefs.GetString("coopAddress", ""); }
        if (Input.GetKeyDown(KeyCode.L)) net.Stop();
    }

    void OnGUICoopPage()
    {
        var net = CoopNet.I;
        var title = new GUIStyle(textStyle) { fontSize = 48 };
        title.normal.textColor = Gray(0.85f, 0.85f, 0.85f, 0.9f);
        GUI.Label(new Rect(0, Screen.height * 0.16f, Screen.width, 80), "C O - O P", title);

        var item = new GUIStyle(textStyle) { fontSize = 26 };
        var small = new GUIStyle(textStyle) { fontSize = 18 };
        item.normal.textColor = Gray(0.95f, 0.95f, 0.95f, 0.95f);
        small.normal.textColor = Gray(1f, 1f, 1f, 0.55f);
        float y = Screen.height * 0.34f;

        string status = net != null ? net.Status : "";
        if (status != "") { GUI.Label(new Rect(0, y, Screen.width, 40), status, item); y += 50; }

        if (net != null && net.role == CoopNet.Role.Host)
        {
            var ips = CoopNet.LocalAddresses();
            GUI.Label(new Rect(0, y, Screen.width, 30), "Tell the others to join:  " + (ips.Count > 0 ? string.Join("   or   ", ips) : "(no network address found)"), small);
            y += 34;
        }
        y += 20;

        if (typingAddress)
        {
            string caret = (Time.unscaledTime % 1f) < 0.5f ? "_" : " ";
            GUI.Label(new Rect(0, y, Screen.width, 40), "Host's address:   " + addressText + caret, item);
            GUI.Label(new Rect(0, y + 44, Screen.width, 30), "type it, Enter to join   •   Esc to cancel", small);
        }
        else if (net == null || net.role == CoopNet.Role.Off)
        {
            GUI.Label(new Rect(0, y, Screen.width, 40), "H    host a game", item);
            GUI.Label(new Rect(0, y + 50, Screen.width, 40), "J    join a game (by the host's IP address)", item);
        }
        else
        {
            GUI.Label(new Rect(0, y, Screen.width, 40), "L    leave", item);
        }

        small.normal.textColor = Gray(1f, 1f, 1f, 0.4f);
        GUI.Label(new Rect(0, Screen.height * 0.70f, Screen.width, 90),
            "The host picks the world (1 or 2 on the title menu); everyone who joined goes there too.\n" +
            "No monster or cat in co-op.   Same Wi-Fi works as is; over the internet the host needs port " + CoopNet.Port + " (UDP) forwarded, or a VPN like Tailscale.\n" +
            "Esc / Backspace back", small);
    }

    void OnGUICoopHud()
    {
        if (!CoopActive) return;
        var st = new GUIStyle(smallStyle);
        st.normal.textColor = Gray(1f, 1f, 1f, 0.4f);
        GUI.Label(new Rect(16, 12, 900, 20), "Co-op: " + CoopNet.I.Status, st);
    }
}
