using System.Collections.Generic;
using UnityEngine;

namespace LavaGalli.EditorTools
{
    /// <summary>
    /// Rounded-edge boxes. Sharp cubes look like placeholder blocks; bevelled edges catch the
    /// light and make everything read as a finished, toy-like low-poly model.
    /// </summary>
    public static partial class LevelBuilder
    {
        // Meshes are embedded in each scene, so the cache is cleared before building every scene.
        static readonly Dictionary<string, Mesh> RoundedCache = new Dictionary<string, Mesh>();

        /// <summary>Smallest box side that gets bevelled automatically (thin trims stay sharp).</summary>
        const float AutoRoundMinSide = 0.1f;

        static bool TryRoundedBox(Vector3 size, float round, out Mesh mesh)
        {
            mesh = null;
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            float minSide = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            float r = round >= 0f ? round : (minSide < AutoRoundMinSide ? 0f : Mathf.Min(0.07f, minSide * 0.18f));
            r = Mathf.Min(r, minSide * 0.45f);
            if (r < 0.005f) return false;

            float maxSide = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            int segments = maxSide < 5f ? 2 : 1;   // big buildings need fewer rings

            string key = $"{size.x:0.###}_{size.y:0.###}_{size.z:0.###}_{r:0.###}_{segments}";
            if (RoundedCache.TryGetValue(key, out mesh) && mesh != null) return true;
            mesh = BuildRoundedBox(size, r, segments);
            mesh.name = "RoundedBox_" + key;
            RoundedCache[key] = mesh;
            return true;
        }

        static Mesh BuildRoundedBox(Vector3 size, float r, int k)
        {
            Vector3 h = size * 0.5f;
            Vector3 inner = h - Vector3.one * r;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // (normal, u axis, v axis): side faces map v to height so wall textures stay upright
            var faces = new[]
            {
                (Vector3.right,   Vector3.back,    Vector3.up),
                (Vector3.left,    Vector3.forward, Vector3.up),
                (Vector3.forward, Vector3.right,   Vector3.up),
                (Vector3.back,    Vector3.left,    Vector3.up),
                (Vector3.up,      Vector3.right,   Vector3.forward),
                (Vector3.down,    Vector3.right,   Vector3.back),
            };

            foreach (var (n, u, v) in faces)
            {
                float hn = Vector3.Scale(Abs(n), h).magnitude;
                float hu = Vector3.Scale(Abs(u), h).magnitude;
                float hv = Vector3.Scale(Abs(v), h).magnitude;
                var cu = AxisPoints(hu, r, k);
                var cv = AxisPoints(hv, r, k);
                int start = verts.Count;

                foreach (float b in cv)
                foreach (float a in cu)
                {
                    Vector3 p = n * hn + u * a + v * b;
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - q;
                    Vector3 normal = d.sqrMagnitude > 1e-10f ? d.normalized : n;
                    verts.Add(q + normal * r);
                    normals.Add(normal);
                    uvs.Add(new Vector2((a + hu) / (2f * hu), (b + hv) / (2f * hv)));
                }

                int cols = cu.Count;
                // pick the winding that faces outwards (Unity: front = cross(b-a, c-a))
                Vector3 p00 = n * hn + u * cu[0] + v * cv[0], p10 = n * hn + u * cu[1] + v * cv[0], p11 = n * hn + u * cu[1] + v * cv[1];
                bool flip = Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), n) < 0f;
                for (int y = 0; y < cv.Count - 1; y++)
                for (int x = 0; x < cols - 1; x++)
                {
                    int i00 = start + y * cols + x, i10 = i00 + 1, i01 = i00 + cols, i11 = i01 + 1;
                    if (!flip) tris.AddRange(new[] { i00, i10, i11, i00, i11, i01 });
                    else tris.AddRange(new[] { i00, i11, i10, i00, i01, i11 });
                }
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A sphere-like blob made from a once-subdivided icosahedron (42 vertices instead of Unity's 515).
        /// Used for foliage, where hundreds of spheres would otherwise bloat the merged meshes.
        /// </summary>
        static GameObject Blob(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = Prim(PrimitiveType.Sphere, name, parent, localPos, scale, mat);
            if (!RoundedCache.TryGetValue("ico", out var ico) || ico == null) RoundedCache["ico"] = ico = BuildIcoSphere();
            go.GetComponent<MeshFilter>().sharedMesh = ico;
            return go;
        }

        static Mesh BuildIcoSphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            var faces = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                verts.Add((verts[a] + verts[b]) * 0.5f);
                return mid[key] = verts.Count - 1;
            }
            var tris = new List<int>();
            for (int f = 0; f < faces.Count; f += 3)
            {
                int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                tris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 n = verts[i].normalized;
                verts[i] = n * 0.5f;   // same size as Unity's sphere primitive
                normals.Add(n);
                uvs.Add(new Vector2(0.5f + Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI), 0.5f + Mathf.Asin(n.y) / Mathf.PI));
            }
            // make sure triangles face outwards
            Vector3 p0 = verts[tris[0]], p1 = verts[tris[1]], p2 = verts[tris[2]];
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), p0 + p1 + p2) < 0f)
                for (int i = 0; i < tris.Count; i += 3) (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);

            var mesh = new Mesh { name = "IcoSphere" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Grid positions along one face axis: k+1 rings in each rounded corner.</summary>
        static List<float> AxisPoints(float half, float r, int k)
        {
            var list = new List<float>();
            for (int i = 0; i <= k; i++) list.Add(-half + r * i / k);
            for (int i = k; i >= 0; i--) list.Add(half - r * i / k);
            return list;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
