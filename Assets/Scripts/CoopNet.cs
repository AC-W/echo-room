using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

// Co-op over plain UDP, by direct IP. One player hosts (listens on Port); the others join by typing the host's IP.
// Only small things go over the wire: where each player is and looks, and the sounds they make (position + loudness).
// The host relays every client's messages to the other clients. Survives scene reloads (switching worlds).
public class CoopNet : MonoBehaviour
{
    public const int Port = 7777;
    const float StateRate = 20f;               // position updates per second
    const float TimeoutSeconds = 5f;           // drop a player (or the host) after this long without a word
    const int MaxPlayers = 8;

    enum Msg : byte { Hello = 1, Welcome = 2, State = 3, Sound = 4, Bye = 5, Full = 6 }

    public enum Role { Off, Host, Client }

    public struct SoundEvent
    {
        public byte from, mode;
        public Vector3 pos;
        public float volume, brightness, lifetime;
        public bool occlude;
    }

    public class Remote
    {
        public byte id, mode;
        public Vector3 pos;
        public float yaw, pitch, lastHeard;
    }

    public static CoopNet I { get; private set; }

    public Role role { get; private set; }
    public byte MyId { get; private set; }
    public bool Connected => role == Role.Host || (role == Role.Client && welcomed);
    public string Status { get; private set; } = "";
    public string JoinAddress { get; private set; } = "";
    /// The world the host is in (1 house, 2 meadow, 0 title menu). Clients follow it.
    public byte HostMode { get; private set; }
    public readonly Dictionary<byte, Remote> remotes = new Dictionary<byte, Remote>();
    public readonly Queue<SoundEvent> sounds = new Queue<SoundEvent>();

    class Peer { public IPEndPoint ep; public byte id; public float lastHeard; }

    UdpClient udp;
    Thread rxThread;
    volatile bool running;
    readonly ConcurrentQueue<KeyValuePair<IPEndPoint, byte[]>> inbox = new ConcurrentQueue<KeyValuePair<IPEndPoint, byte[]>>();
    readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();   // host only, by endpoint
    IPEndPoint hostEp;
    bool welcomed;
    float nextHello, hostLastHeard, nextState;

    public static CoopNet Ensure()
    {
        if (I != null) return I;
        var go = new GameObject("CoopNet");
        DontDestroyOnLoad(go);
        I = go.AddComponent<CoopNet>();
        return I;
    }

    // ------------------------------------------------------------------ start / stop

    public bool StartHost()
    {
        Stop();
        try { OpenSocket(Port); }
        catch (Exception e) { Status = "Couldn't host on port " + Port + ": " + e.Message; return false; }
        role = Role.Host;
        MyId = 0;
        Status = "Hosting on port " + Port;
        return true;
    }

    public bool StartClient(string address)
    {
        Stop();
        JoinAddress = address;
        try
        {
            IPAddress ip;
            if (!IPAddress.TryParse(address, out ip))
            {
                ip = null;
                foreach (var a in Dns.GetHostAddresses(address))
                    if (a.AddressFamily == AddressFamily.InterNetwork) { ip = a; break; }
                if (ip == null) throw new Exception("no IPv4 address for that name");
            }
            hostEp = new IPEndPoint(ip, Port);
            OpenSocket(0);
        }
        catch (Exception e) { Status = "Couldn't join " + address + ": " + e.Message; return false; }
        role = Role.Client;
        welcomed = false;
        nextHello = 0f;
        hostLastHeard = Time.unscaledTime;
        Status = "Connecting to " + address + "…";
        return true;
    }

    public void Stop()
    {
        if (udp != null)
        {
            try
            {
                var bye = Pack(Msg.Bye, w => w.Write(MyId));
                if (role == Role.Host) foreach (var p in peers.Values) udp.Send(bye, bye.Length, p.ep);
                else if (role == Role.Client && welcomed) udp.Send(bye, bye.Length, hostEp);
            }
            catch { }
            running = false;
            try { udp.Close(); } catch { }
            udp = null;
        }
        role = Role.Off;
        welcomed = false;
        peers.Clear();
        remotes.Clear();
        sounds.Clear();
        HostMode = 0;
        Status = "";
    }

    void OpenSocket(int port)
    {
        udp = new UdpClient(port);
        // Windows: don't let an "unreachable" reply to an earlier packet kill the socket
        try { udp.Client.IOControl(-1744830452, new byte[] { 0 }, null); } catch { }
        running = true;
        rxThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "CoopNet rx" };
        rxThread.Start();
    }

    void ReceiveLoop()
    {
        var any = new IPEndPoint(IPAddress.Any, 0);
        while (running)
        {
            try
            {
                var from = any;
                byte[] data = udp.Receive(ref from);
                inbox.Enqueue(new KeyValuePair<IPEndPoint, byte[]>(from, data));
            }
            catch (SocketException) { if (!running) return; }
            catch (ObjectDisposedException) { return; }
            catch (Exception) { if (!running) return; }
        }
    }

    void OnDestroy() => Stop();
    void OnApplicationQuit() => Stop();

    /// Local IPv4 addresses, to show the host what to tell the others.
    public static List<string> LocalAddresses()
    {
        var list = new List<string>();
        try
        {
            foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) list.Add(a.ToString());
        }
        catch { }
        return list;
    }

    // ------------------------------------------------------------------ sending (called by the game)

    /// Where I am and where I look, sent ~20x a second.
    public void SendState(byte mode, Vector3 pos, float yaw, float pitch)
    {
        if (!Connected || Time.unscaledTime < nextState) return;
        nextState = Time.unscaledTime + 1f / StateRate;
        var data = Pack(Msg.State, w => { w.Write(MyId); w.Write(mode); WriteV(w, pos); w.Write(yaw); w.Write(pitch); });
        SendToOthers(data, null);
    }

    /// A sound I made (my voice, my footsteps, something I bumped or opened).
    public void SendSound(byte mode, Vector3 pos, float volume, float brightness, float lifetime, bool occlude)
    {
        if (!Connected) return;
        var data = Pack(Msg.Sound, w =>
        {
            w.Write(MyId); w.Write(mode); WriteV(w, pos);
            w.Write(volume); w.Write(brightness); w.Write(lifetime); w.Write(occlude);
        });
        SendToOthers(data, null);
    }

    void SendToOthers(byte[] data, string exceptKey)
    {
        try
        {
            if (role == Role.Host) { foreach (var kv in peers) if (kv.Key != exceptKey) udp.Send(data, data.Length, kv.Value.ep); }
            else if (role == Role.Client) udp.Send(data, data.Length, hostEp);
        }
        catch { }
    }

    void SendTo(byte[] data, IPEndPoint ep) { try { udp.Send(data, data.Length, ep); } catch { } }

    // ------------------------------------------------------------------ receiving

    void Update()
    {
        if (role == Role.Off) return;
        float now = Time.unscaledTime;

        if (role == Role.Client && !welcomed && now >= nextHello)
        {
            nextHello = now + 0.5f;
            SendTo(Pack(Msg.Hello, w => { }), hostEp);
        }

        while (inbox.TryDequeue(out var item)) Handle(item.Key, item.Value, now);

        // Timeouts
        if (role == Role.Host)
        {
            List<string> gone = null;
            foreach (var kv in peers)
                if (now - kv.Value.lastHeard > TimeoutSeconds) (gone ?? (gone = new List<string>())).Add(kv.Key);
            if (gone != null) foreach (var k in gone) { remotes.Remove(peers[k].id); peers.Remove(k); }
            Status = $"Hosting on port {Port}   •   {peers.Count + 1} player{(peers.Count == 0 ? "" : "s")}";
        }
        else if (now - hostLastHeard > TimeoutSeconds)
        {
            string addr = JoinAddress;
            bool was = welcomed;
            Stop();
            Status = was ? "Lost connection to " + addr : "No answer from " + addr + " (is it hosting? firewall?)";
        }
        else
        {
            List<byte> gone = null;
            foreach (var kv in remotes)
                if (now - kv.Value.lastHeard > TimeoutSeconds) (gone ?? (gone = new List<byte>())).Add(kv.Key);
            if (gone != null) foreach (var k in gone) remotes.Remove(k);
            if (welcomed) Status = $"Joined {JoinAddress} as player {MyId + 1}   •   {remotes.Count + 1} players";
        }
    }

    void Handle(IPEndPoint from, byte[] data, float now)
    {
        if (data.Length < 1) return;
        try
        {
            using (var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1)))
            {
                var type = (Msg)data[0];
                if (role == Role.Host) HandleAsHost(type, from, data, r, now);
                else HandleAsClient(type, from, r, now);
            }
        }
        catch { /* malformed packet: ignore */ }
    }

    void HandleAsHost(Msg type, IPEndPoint from, byte[] raw, BinaryReader r, float now)
    {
        string key = from.ToString();
        peers.TryGetValue(key, out var peer);
        if (type == Msg.Hello)
        {
            if (peer == null)
            {
                if (peers.Count + 1 >= MaxPlayers) { SendTo(Pack(Msg.Full, w => { }), from); return; }
                byte id = 1;
                while (IdTaken(id)) id++;
                peer = new Peer { ep = from, id = id };
                peers[key] = peer;
            }
            peer.lastHeard = now;
            byte pid = peer.id;
            SendTo(Pack(Msg.Welcome, w => w.Write(pid)), from);
            return;
        }
        if (peer == null) return;   // not one of ours
        peer.lastHeard = now;
        if (type == Msg.Bye) { remotes.Remove(peer.id); peers.Remove(key); return; }
        if (type == Msg.State || type == Msg.Sound)
        {
            byte id = r.ReadByte();
            if (id != peer.id) return;
            ApplyPayload(type, id, r, now);
            SendToOthers(raw, key);   // relay to everyone else
        }
    }

    bool IdTaken(byte id)
    {
        foreach (var p in peers.Values) if (p.id == id) return true;
        return false;
    }

    void HandleAsClient(Msg type, IPEndPoint from, BinaryReader r, float now)
    {
        if (!from.Address.Equals(hostEp.Address) || from.Port != hostEp.Port) return;
        hostLastHeard = now;
        switch (type)
        {
            case Msg.Welcome:
                MyId = r.ReadByte();
                welcomed = true;
                break;
            case Msg.Full:
                Stop();
                Status = "That game is full";
                break;
            case Msg.Bye:
            {
                byte id = r.ReadByte();
                if (id == 0) { string addr = JoinAddress; Stop(); Status = addr + " stopped hosting"; }
                else remotes.Remove(id);
                break;
            }
            case Msg.State:
            case Msg.Sound:
            {
                if (!welcomed) break;
                byte id = r.ReadByte();
                if (id == MyId) break;
                ApplyPayload(type, id, r, now);
                break;
            }
        }
    }

    void ApplyPayload(Msg type, byte id, BinaryReader r, float now)
    {
        byte mode = r.ReadByte();
        if (type == Msg.State)
        {
            if (!remotes.TryGetValue(id, out var rem)) remotes[id] = rem = new Remote { id = id };
            rem.mode = mode;
            rem.pos = ReadV(r);
            rem.yaw = r.ReadSingle();
            rem.pitch = r.ReadSingle();
            rem.lastHeard = now;
            if (id == 0) HostMode = mode;
        }
        else
        {
            var e = new SoundEvent { from = id, mode = mode, pos = ReadV(r) };
            e.volume = r.ReadSingle(); e.brightness = r.ReadSingle(); e.lifetime = r.ReadSingle(); e.occlude = r.ReadBoolean();
            if (sounds.Count < 256) sounds.Enqueue(e);
        }
    }

    // ------------------------------------------------------------------ packing

    static byte[] Pack(Msg type, Action<BinaryWriter> body)
    {
        using (var ms = new MemoryStream())
        using (var w = new BinaryWriter(ms))
        {
            w.Write((byte)type);
            body(w);
            w.Flush();
            return ms.ToArray();
        }
    }

    static void WriteV(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    static Vector3 ReadV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
