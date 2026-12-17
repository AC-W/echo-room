using System.Collections.Generic;
using UnityEngine;

// A simple map of the house for NPCs: rooms as rectangles, connected by doors.
// NPCs can only go through doors that are open.
public partial class EchoGame
{
    public class Room
    {
        public string name;
        public float x0, z0, x1, z1;
        public bool Contains(Vector3 p) => p.x >= x0 && p.x <= x1 && p.z >= z0 && p.z <= z1;
        public float DistanceTo(Vector3 p)
        {
            float dx = Mathf.Max(x0 - p.x, 0f, p.x - x1), dz = Mathf.Max(z0 - p.z, 0f, p.z - z1);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    public class DoorLink
    {
        public Door door;
        public Vector3 center, normal;   // normal points from room a into room b
        public int a, b;
        public bool Open => door == null || door.IsOpen;
    }

    public readonly List<Room> rooms = new List<Room>();
    public readonly List<DoorLink> doorLinks = new List<DoorLink>();

    void AddRoom(string name, float x0, float z0, float x1, float z1) =>
        rooms.Add(new Room { name = name, x0 = x0, z0 = z0, x1 = x1, z1 = z1 });

    void Link(Door door, Vector3 center, Vector3 normal, int a, int b) =>
        doorLinks.Add(new DoorLink { door = door, center = center, normal = normal, a = a, b = b });

    public int RoomAt(Vector3 p)
    {
        int best = 0; float bestD = float.MaxValue;
        for (int i = 0; i < rooms.Count; i++)
        {
            float d = rooms[i].DistanceTo(p);
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    public struct Waypoint
    {
        public Vector3 p;
        public DoorLink door;     // set for the points either side of a doorway
    }

    /// Waypoints from `from` to `to` through open doors, or null if `to` can't be reached.
    public List<Waypoint> PlanPath(Vector3 from, Vector3 to, bool throughClosedDoors = false)
    {
        int start = RoomAt(from), goal = RoomAt(to);
        var via = new DoorLink[rooms.Count];
        var prev = new int[rooms.Count];
        var seen = new bool[rooms.Count];
        var queue = new Queue<int>();
        queue.Enqueue(start); seen[start] = true;
        while (queue.Count > 0)
        {
            int r = queue.Dequeue();
            if (r == goal) break;
            foreach (var l in doorLinks)
            {
                if (!l.Open && !throughClosedDoors) continue;
                int other = l.a == r ? l.b : l.b == r ? l.a : -1;
                if (other < 0 || seen[other]) continue;
                seen[other] = true; via[other] = l; prev[other] = r;
                queue.Enqueue(other);
            }
        }
        if (!seen[goal]) return null;

        var rev = new List<Waypoint>();
        rev.Add(new Waypoint { p = to });
        for (int r = goal; r != start; r = prev[r])
        {
            var l = via[r];
            Vector3 into = l.b == r ? l.normal : -l.normal;   // direction of travel through this door
            rev.Add(new Waypoint { p = l.center + into * 0.6f, door = l });
            rev.Add(new Waypoint { p = l.center - into * 0.6f, door = l });
        }
        rev.Reverse();
        return rev;
    }

    /// Rooms reachable from `p` through open doors (including its own).
    public List<int> ReachableRooms(Vector3 p)
    {
        var result = new List<int>();
        var seen = new bool[rooms.Count];
        var queue = new Queue<int>();
        int s = RoomAt(p);
        queue.Enqueue(s); seen[s] = true;
        while (queue.Count > 0)
        {
            int r = queue.Dequeue();
            result.Add(r);
            foreach (var l in doorLinks)
            {
                if (!l.Open) continue;
                int other = l.a == r ? l.b : l.b == r ? l.a : -1;
                if (other >= 0 && !seen[other]) { seen[other] = true; queue.Enqueue(other); }
            }
        }
        return result;
    }

    /// A random clear spot on the floor of a room (away from walls and furniture).
    public Vector3 RandomSpotIn(int room)
    {
        var r = rooms[room];
        const int blockers = ~((1 << 1) | (1 << 2) | (1 << 4));   // ignore balls, player, cat
        Vector3 p = new Vector3((r.x0 + r.x1) / 2, 0, (r.z0 + r.z1) / 2);
        for (int i = 0; i < 16; i++)
        {
            p = new Vector3(Random.Range(r.x0 + 0.6f, r.x1 - 0.6f), 0, Random.Range(r.z0 + 0.6f, r.z1 - 0.6f));
            if (!Physics.CheckSphere(p + Vector3.up * 0.25f, 0.22f, blockers, QueryTriggerInteraction.Ignore)) return p;
        }
        return p;
    }

    void BuildNav(Door livingHall, Door kitchenHall, Door bedHall, Door bathHall, Door studyHall, Door livingKitchen)
    {
        AddRoom("living room", -9, -7, 1, 0);   // 0
        AddRoom("kitchen", 1, -7, 9, 0);        // 1
        AddRoom("hallway", -9, 0, 9, 2);        // 2
        AddRoom("bedroom", -9, 2, -2, 7);       // 3
        AddRoom("bathroom", -2, 2, 2, 7);       // 4
        AddRoom("study", 2, 2, 9, 7);           // 5
        Link(livingHall, new Vector3(-4f, 0, 0f), Vector3.forward, 0, 2);
        Link(kitchenHall, new Vector3(5f, 0, 0f), Vector3.forward, 1, 2);
        Link(bedHall, new Vector3(-5.5f, 0, 2f), Vector3.forward, 2, 3);
        Link(bathHall, new Vector3(0f, 0, 2f), Vector3.forward, 2, 4);
        Link(studyHall, new Vector3(5.5f, 0, 2f), Vector3.forward, 2, 5);
        Link(livingKitchen, new Vector3(1f, 0, -3.5f), Vector3.right, 0, 1);
    }

    void SpawnCat(Vector3 pos)
    {
        var go = new GameObject("Cat");
        go.transform.position = pos;
        var cc = go.AddComponent<CharacterController>();
        cc.radius = 0.12f;
        cc.height = 0.34f;
        cc.center = new Vector3(0, 0.18f, 0);
        cc.stepOffset = 0.08f;
        cc.skinWidth = 0.02f;
        cc.minMoveDistance = 0f;
        cc.slopeLimit = 50f;
        cat = go.AddComponent<Cat>();
        cat.Init(this, Tinted(new Color(1f, 0.8f, 0.55f)));
        Physics.IgnoreLayerCollision(BallLayer, Cat.Layer, true);   // the cat brushes through balls (and kicks them)
    }

    Cat cat;
    public Cat TheCat => cat;
}
