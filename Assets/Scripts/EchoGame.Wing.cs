using System.Collections.Generic;
using UnityEngine;

// The rest of the building: a big grid of rooms east of the house (through what used to be the front door),
// joined like a maze with a few loops, by doors and open archways. The way out is on the far side.
//
//   z = 14  +----+----+----+----+----+----+
//           |    |    |    |    |    |    |
//   z =  7  +----+----+----+----+----+----+
//   house D |    |    |    |    |    |    |      each room 7 x 7 m
//   z =  0  +----+----+----+----+----+----+
//           |    |    |    |    |    |    |
//   z = -7  +----+----+----+----+----+----+
//           |    |    |    |    |    |    D  <- the way out
//   z = -14 +----+----+----+----+----+----+
//          x=9                           x=51
public partial class EchoGame
{
    const int WingCols = 6, WingRows = 4;
    const float WingCell = 7f, WingX0 = 9f, WingZ0 = -14f;
    const int WingSeed = 1234;                 // same building every time
    const float ExtraLoopChance = 0.3f;        // extra openings beyond the maze, so there's more than one way round
    const float DoorChance = 0.65f;            // the rest of the openings are bare archways
    const float StartOpenChance = 0.35f;       // some doors start open

    System.Random wingRng;
    float R(float a, float b) => a + (float)wingRng.NextDouble() * (b - a);
    bool Chance(float p) => wingRng.NextDouble() < p;
    public int wingRooms, wingDoors, wingFurniture;

    void BuildWing(Door houseDoor)
    {
        wingRng = new System.Random(WingSeed);
        var shell = new GameObject("Wing").transform;
        float w = WingCols * WingCell, h = WingRows * WingCell, x1 = WingX0 + w, z1 = WingZ0 + h;
        Box(shell, new Vector3(WingX0 + w / 2, -0.05f, WingZ0 + h / 2), new Vector3(w + 0.2f, 0.1f, h + 0.2f));
        Box(shell, new Vector3(WingX0 + w / 2, WallH + 0.05f, WingZ0 + h / 2), new Vector3(w + 0.2f, 0.1f, h + 0.2f));

        int first = rooms.Count;
        int Id(int col, int row) => row * WingCols + col;
        for (int row = 0; row < WingRows; row++)
            for (int col = 0; col < WingCols; col++)
                AddRoom($"wing {col},{row}", WingX0 + col * WingCell, WingZ0 + row * WingCell, WingX0 + (col + 1) * WingCell, WingZ0 + (row + 1) * WingCell);
        wingRooms = WingCols * WingRows;

        // Maze: a random spanning tree from the room next to the house, plus a few extra openings
        int entryRow = Mathf.FloorToInt((1f - WingZ0) / WingCell);
        var open = new HashSet<int>();                 // edge key = smaller id * 1000 + larger id
        int Key(int a, int b) => Mathf.Min(a, b) * 1000 + Mathf.Max(a, b);
        var seen = new bool[wingRooms];
        var stack = new Stack<int>();
        stack.Push(Id(0, entryRow)); seen[Id(0, entryRow)] = true;
        while (stack.Count > 0)
        {
            int cur = stack.Peek(), cc = cur % WingCols, cr = cur / WingCols;
            var next = new List<int>();
            if (cc > 0 && !seen[cur - 1]) next.Add(cur - 1);
            if (cc < WingCols - 1 && !seen[cur + 1]) next.Add(cur + 1);
            if (cr > 0 && !seen[cur - WingCols]) next.Add(cur - WingCols);
            if (cr < WingRows - 1 && !seen[cur + WingCols]) next.Add(cur + WingCols);
            if (next.Count == 0) { stack.Pop(); continue; }
            int n = next[wingRng.Next(next.Count)];
            open.Add(Key(cur, n)); seen[n] = true; stack.Push(n);
        }

        // Outer walls (the house already covers x = 9 between z = -7 and 7)
        float exitZ = WingZ0 + WingCell / 2;
        WallX(shell, WingZ0, WingX0, x1);
        WallX(shell, z1, WingX0, x1);
        WallZ(shell, x1, WingZ0, z1, exitZ);
        WallZ(shell, WingX0, WingZ0, -7f);
        WallZ(shell, WingX0, 7f, z1);

        // Walls between rooms, west/east...
        for (int row = 0; row < WingRows; row++)
            for (int col = 1; col < WingCols; col++)
            {
                int a = Id(col - 1, row), b = Id(col, row);
                float x = WingX0 + col * WingCell, z0 = WingZ0 + row * WingCell, mid = z0 + WingCell / 2;
                bool gap = open.Contains(Key(a, b)) || Chance(ExtraLoopChance);
                if (gap) WallZ(shell, x, z0, z0 + WingCell, mid); else WallZ(shell, x, z0, z0 + WingCell);
                if (gap) Link(Doorway(mid, x, false), new Vector3(x, 0, mid), Vector3.right, first + a, first + b);
            }
        // ...and south/north
        for (int row = 1; row < WingRows; row++)
            for (int col = 0; col < WingCols; col++)
            {
                int a = Id(col, row - 1), b = Id(col, row);
                float z = WingZ0 + row * WingCell, x0 = WingX0 + col * WingCell, mid = x0 + WingCell / 2;
                bool gap = open.Contains(Key(a, b)) || Chance(ExtraLoopChance);
                if (gap) WallX(shell, z, x0, x0 + WingCell, mid); else WallX(shell, z, x0, x0 + WingCell);
                if (gap) Link(Doorway(mid, z, true), new Vector3(mid, 0, z), Vector3.forward, first + a, first + b);
            }

        // The house's old front door now leads into the wing
        Link(houseDoor, new Vector3(WingX0, 0, 1f), Vector3.right, 2, first + Id(0, entryRow));

        // The way out
        houseExit = MakeDoor(exitZ, x1, false, true);
        Box(shell, new Vector3(x1 + 0.9f, -0.05f, exitZ), new Vector3(1.6f, 0.1f, 2.6f));   // step outside
        OutsideX = x1 + 0.4f;

        for (int row = 0; row < WingRows; row++)
            for (int col = 0; col < WingCols; col++)
                FurnishWingRoom(WingX0 + col * WingCell, WingZ0 + row * WingCell);
    }

    // A door (maybe left open) or just an archway; returns the door or null
    Door Doorway(float c, float fixedCoord, bool alongX)
    {
        if (!Chance(DoorChance)) return null;
        var d = MakeDoor(c, fixedCoord, alongX);
        wingDoors++;
        if (Chance(StartOpenChance))
        {
            Vector3 side = alongX ? new Vector3(c, 0, fixedCoord + (Chance(0.5f) ? 1 : -1)) : new Vector3(fixedCoord + (Chance(0.5f) ? 1 : -1), 0, c);
            d.Toggle(side);
        }
        return d;
    }

    static readonly string[] SmallThings = { "mug", "book", "bottle", "tin can", "box", "jar" };

    // Furniture: a centre piece and a couple of things in the corners (doorways are mid-wall, so corners are clear)
    void FurnishWingRoom(float x0, float z0)
    {
        Vector3 mid = new Vector3(x0 + WingCell / 2 + R(-0.4f, 0.4f), 0, z0 + WingCell / 2 + R(-0.4f, 0.4f));
        switch (wingRng.Next(6))
        {
            case 0: // dining: table, chairs, things on it
            {
                float yaw = Chance(0.5f) ? 0 : 90;
                var t = Group("Table", mid, yaw);
                Furnish(t, 14f);
                Box(t, new Vector3(0, 0.75f, 0), new Vector3(1.8f, 0.06f, 1.0f));
                foreach (var lx in new[] { -0.8f, 0.8f }) foreach (var lz in new[] { -0.42f, 0.42f })
                    Box(t, new Vector3(lx, 0.36f, lz), new Vector3(0.07f, 0.72f, 0.07f));
                for (int i = 0; i < 4; i++)
                {
                    if (!Chance(0.75f)) continue;
                    float side = i < 2 ? -1 : 1, along = i % 2 == 0 ? -0.45f : 0.45f;
                    var cp = t.TransformPoint(new Vector3(along, 0, side * 0.75f));
                    BuildChair(Group("Chair", cp, yaw + (side > 0 ? 180 : 0) + R(-15, 15)));
                }
                for (int i = 0, n = wingRng.Next(1, 4); i < n; i++)
                    SmallThing(t.TransformPoint(new Vector3(R(-0.7f, 0.7f), 0.85f, R(-0.35f, 0.35f))));
                break;
            }
            case 1: // bedroom
            {
                var b = Group("Bed", new Vector3(x0 + 1.3f, 0, z0 + WingCell / 2 + R(-1.5f, 1.5f)), 90);
                Furnish(b, 50f, stable: true);
                Box(b, new Vector3(0, 0.2f, 0), new Vector3(1.4f, 0.4f, 2.0f));
                Box(b, new Vector3(0, 0.5f, 0), new Vector3(1.3f, 0.2f, 1.9f));
                Box(b, new Vector3(0, 0.65f, -0.98f), new Vector3(1.4f, 1.3f, 0.08f));
                Dress(b, "mattress");
                break;
            }
            case 2: // office: desk and a chair
            {
                var d = Group("Desk", mid, R(0, 360));
                Furnish(d, 20f);
                Box(d, new Vector3(0, 0.74f, 0), new Vector3(1.4f, 0.05f, 0.7f));
                Box(d, new Vector3(-0.62f, 0.36f, 0), new Vector3(0.12f, 0.72f, 0.66f));
                Box(d, new Vector3(0.62f, 0.36f, 0), new Vector3(0.12f, 0.72f, 0.66f));
                BuildChair(Group("Chair", d.TransformPoint(new Vector3(0, 0, -0.65f)), d.eulerAngles.y + R(-20, 20)));
                SmallThing(d.TransformPoint(new Vector3(R(-0.5f, 0.5f), 0.82f, R(-0.2f, 0.2f))));
                break;
            }
            case 3: // storage: crates
            {
                for (int i = 0, n = wingRng.Next(3, 6); i < n; i++)
                {
                    float s = R(0.45f, 0.8f);
                    SpawnProp("crate", PrimitiveType.Cube, mid + new Vector3(R(-1.6f, 1.6f), s / 2 + 0.01f, R(-1.6f, 1.6f)), Vector3.one * s, 4f + s * 10f, new Vector3(0, R(0, 90), 0));
                }
                break;
            }
            case 4: // pillars in an empty hall: good for hiding behind
            {
                foreach (var dx in new[] { -1.3f, 1.3f }) foreach (var dz in new[] { -1.3f, 1.3f })
                    Box(null, new Vector3(x0 + WingCell / 2 + dx, WallH / 2, z0 + WingCell / 2 + dz), new Vector3(0.45f, WallH, 0.45f));
                break;
            }
            default: break;   // empty: only echoes
        }

        // One or two things in the corners
        var corners = new List<Vector3>
        {
            new Vector3(x0 + 0.95f, 0, z0 + 0.95f), new Vector3(x0 + WingCell - 0.95f, 0, z0 + 0.95f),
            new Vector3(x0 + 0.95f, 0, z0 + WingCell - 0.95f), new Vector3(x0 + WingCell - 0.95f, 0, z0 + WingCell - 0.95f),
        };
        for (int i = 0, n = wingRng.Next(1, 3); i < n; i++)
        {
            int k = wingRng.Next(corners.Count);
            Vector3 c = corners[k]; corners.RemoveAt(k);
            // Face into the room
            float yaw = Mathf.Atan2((x0 + WingCell / 2) - c.x, (z0 + WingCell / 2) - c.z) * Mathf.Rad2Deg;
            switch (wingRng.Next(4))
            {
                case 0:
                {
                    var cab = Group("Cabinet", c, yaw);
                    Furnish(cab, 25f, stable: true);
                    Box(cab, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.2f, 0.5f));
                    SmallThing(cab.TransformPoint(new Vector3(R(-0.3f, 0.3f), 1.28f, 0)));
                    break;
                }
                case 1:
                {
                    var wr = Group("Wardrobe", c, yaw);
                    Furnish(wr, 55f, stable: true);
                    Box(wr, new Vector3(0, 1.0f, 0), new Vector3(1.1f, 2.0f, 0.6f));
                    break;
                }
                case 2:
                {
                    var lamp = Group("Floor Lamp", c, 0);
                    Furnish(lamp, 5f);
                    Cyl(lamp, new Vector3(0, 0.02f, 0), new Vector3(0.35f, 0.02f, 0.35f));
                    Cyl(lamp, new Vector3(0, 0.8f, 0), new Vector3(0.04f, 0.8f, 0.04f));
                    Cyl(lamp, new Vector3(0, 1.62f, 0), new Vector3(0.4f, 0.14f, 0.4f));
                    break;
                }
                default:
                    SpawnProp("box", PrimitiveType.Cube, c + Vector3.up * 0.21f, Vector3.one * 0.4f, 1.5f, new Vector3(0, R(0, 90), 0));
                    SpawnProp("box", PrimitiveType.Cube, c + new Vector3(0.05f, 0.62f, 0), Vector3.one * 0.38f, 1.5f, new Vector3(0, R(0, 90), 0));
                    break;
            }
            wingFurniture++;
        }

        // Something small lying on the floor to trip over or throw
        if (Chance(0.6f)) SmallThing(new Vector3(x0 + R(1.5f, WingCell - 1.5f), 0.1f, z0 + R(1.5f, WingCell - 1.5f)));
    }

    void SmallThing(Vector3 at)
    {
        string name = SmallThings[wingRng.Next(SmallThings.Length)];
        switch (name)
        {
            case "book": SpawnProp(name, PrimitiveType.Cube, at, new Vector3(0.22f, 0.04f, 0.3f), 0.5f, new Vector3(0, R(0, 180), 0)); break;
            case "box": SpawnProp(name, PrimitiveType.Cube, at + Vector3.up * 0.06f, Vector3.one * 0.2f, 0.6f, new Vector3(0, R(0, 90), 0)); break;
            case "bottle": SpawnProp(name, PrimitiveType.Cylinder, at + Vector3.up * 0.06f, new Vector3(0.07f, 0.12f, 0.07f), 0.4f); break;
            default: SpawnProp(name, PrimitiveType.Cylinder, at, new Vector3(0.09f, 0.05f, 0.09f), 0.3f); break;
        }
    }
}
