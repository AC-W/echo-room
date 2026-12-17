using System.Collections.Generic;
using UnityEngine;

// Smooth organic shapes for creatures, built in code: a "loft" sweeps an ellipse along a
// curve, getting wider or narrower as it goes (bodies, necks, legs, tails, heads).
// UVs are constant so the echo shader draws no seams, only the soft fill and silhouette rim.
public static class ProcMesh
{
    public const int Ring = 14;

    /// Sweep ellipses (half-width x, half-height y) along `centers`. Ends are closed with a point.
    public static Mesh Loft(IList<Vector3> centers, IList<Vector2> radii, int ring = Ring)
    {
        var m = new Mesh { name = "loft" };
        Fill(m, centers, radii, ring);
        return m;
    }

    /// Rebuild an existing loft mesh in place (for things that bend every frame, like a tail).
    public static void Fill(Mesh m, IList<Vector3> centers, IList<Vector2> radii, int ring = Ring)
    {
        int n = centers.Count;
        var verts = new Vector3[n * ring + 2];
        var tris = new List<int>((n - 1) * ring * 6 + ring * 6);

        for (int i = 0; i < n; i++)
        {
            Vector3 t = (centers[Mathf.Min(i + 1, n - 1)] - centers[Mathf.Max(i - 1, 0)]).normalized;
            Vector3 refUp = Mathf.Abs(t.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, t).normalized;
            Vector3 up = Vector3.Cross(t, right).normalized;
            for (int k = 0; k < ring; k++)
            {
                float a = k * Mathf.PI * 2f / ring;
                verts[i * ring + k] = centers[i] + right * Mathf.Cos(a) * radii[i].x + up * Mathf.Sin(a) * radii[i].y;
            }
        }
        // End points, pushed out a little past the last rings so the ends are rounded
        Vector3 t0 = (centers[0] - centers[1]).normalized, t1 = (centers[n - 1] - centers[n - 2]).normalized;
        int s = n * ring, e = n * ring + 1;
        verts[s] = centers[0] + t0 * Mathf.Min(radii[0].x, radii[0].y) * 0.6f;
        verts[e] = centers[n - 1] + t1 * Mathf.Min(radii[n - 1].x, radii[n - 1].y) * 0.6f;

        for (int i = 0; i < n - 1; i++)
            for (int k = 0; k < ring; k++)
            {
                int a = i * ring + k, b = i * ring + (k + 1) % ring, c = a + ring, d = b + ring;
                // clockwise seen from outside (Unity's front face)
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        for (int k = 0; k < ring; k++)
        {
            tris.Add(s); tris.Add((k + 1) % ring); tris.Add(k);
            int last = (n - 1) * ring;
            tris.Add(e); tris.Add(last + k); tris.Add(last + (k + 1) % ring);
        }

        m.Clear();
        m.vertices = verts;
        m.uv = new Vector2[verts.Length].Fill(new Vector2(0.5f, 0.5f));
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
    }

    /// Smooth path through points (Catmull-Rom), `perSpan` samples between each pair.
    public static List<Vector3> Smooth(IList<Vector3> pts, int perSpan = 4)
    {
        var o = new List<Vector3>();
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
            for (int j = 0; j < perSpan; j++)
            {
                float t = j / (float)perSpan, t2 = t * t, t3 = t2 * t;
                o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
            }
        }
        o.Add(pts[pts.Count - 1]);
        return o;
    }

    /// Radii interpolated (smoothly) to match a smoothed path.
    public static List<Vector2> SmoothRadii(IList<Vector2> r, int perSpan = 4)
    {
        var o = new List<Vector2>();
        for (int i = 0; i < r.Count - 1; i++)
            for (int j = 0; j < perSpan; j++)
                o.Add(Vector2.Lerp(r[i], r[i + 1], Mathf.SmoothStep(0f, 1f, j / (float)perSpan)));
        o.Add(r[r.Count - 1]);
        return o;
    }

    /// A child object showing `mesh` with `mat`, no collider.
    public static Transform Show(string name, Transform parent, Mesh mesh, Material mat, int layer, Vector3 localPos = default)
    {
        var go = new GameObject(name);
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// Convenience: smoothed loft through control points.
    public static Mesh SmoothLoft(Vector3[] pts, Vector2[] radii, int perSpan = 4, int ring = Ring) =>
        Loft(Smooth(pts, perSpan), SmoothRadii(radii, perSpan), ring);

    static T[] Fill<T>(this T[] a, T v) { for (int i = 0; i < a.Length; i++) a[i] = v; return a; }
}
