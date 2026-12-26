using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChaiTycoon
{
    /// <summary>
    /// Merges props that never move or change (the yard's environment, walls, trees, bushes, grass, rocks...) into
    /// one mesh per material, so they cost a handful of draw calls instead of one each in every pass (main view,
    /// shadow cascades, the SSAO normals prepass). The source objects keep their transforms and colliders (NavGrid
    /// and the decor overlap checks use those); only their MeshRenderer and MeshFilter go.
    /// </summary>
    public static class StaticMerge
    {
        const int MaxVerts = 65000;     // per merged mesh: keeps 16-bit indices
        // Props are merged per ground cell, not across the whole yard: one yard-wide mesh would be drawn in full in
        // every pass (off-screen trees, both shadow cascades), where small cells still let Unity cull what isn't seen.
        // (12 m cells were tried with shadows off: 13 fewer draws but ~85K more triangles drawn off-screen.)
        const float CellSize = 6f;
        // Objects bigger than this (the environment's ground) stay on their own: merging them would stretch a cell's
        // bounds over the whole yard and defeat its culling.
        const float MaxPartSize = 2 * CellSize;

        struct Part
        {
            public Mesh mesh;
            public int sub;
            public Matrix4x4 m;
            public int verts;
        }

        /// <summary>Off: leave every prop as its own renderer (to compare draw calls and triangles with and without).</summary>
        public static bool Enabled = true;

        /// <summary>Merges the given objects' renderers under <paramref name="root"/>. Returns the number of merged renderers made.</summary>
        public static int Merge(Transform root, List<GameObject> sources, string name)
        {
            if (!Enabled) return 0;
            // shadows off (Game.SetupRendering runs first): casting or not makes no difference, so grass and the
            // props around it share a mesh instead of splitting every cell in two
            bool noShadows = QualitySettings.shadows == ShadowQuality.Disable;
            var groups = new Dictionary<(Material mat, ShadowCastingMode cast, bool receive, int cx, int cz), List<Part>>();
            var strip = new List<GameObject>();
            var toRoot = root.worldToLocalMatrix;
            foreach (var go in sources)
            {
                if (!go) continue;
                var mr = go.GetComponent<MeshRenderer>();
                var mf = go.GetComponent<MeshFilter>();
                if (!mr || !mf || !mr.enabled || !mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                var b = mr.bounds;
                if (b.size.x > MaxPartSize || b.size.z > MaxPartSize) continue;
                int cx = Mathf.FloorToInt(b.center.x / CellSize), cz = Mathf.FloorToInt(b.center.z / CellSize);
                var mesh = mf.sharedMesh;
                var mats = mr.sharedMaterials;
                var m = toRoot * go.transform.localToWorldMatrix;
                bool any = false;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!mats[s]) continue;
                    var key = noShadows ? (mats[s], ShadowCastingMode.Off, false, cx, cz)
                                        : (mats[s], mr.shadowCastingMode, mr.receiveShadows, cx, cz);
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Part>();
                    int verts = mesh.subMeshCount == 1 ? mesh.vertexCount : mesh.GetSubMesh(s).vertexCount;
                    list.Add(new Part { mesh = mesh, sub = s, m = m, verts = verts });
                    any = true;
                }
                if (any) strip.Add(go);
            }

            int made = 0;
            var batch = new List<CombineInstance>();
            foreach (var kv in groups)
            {
                var parts = kv.Value;
                int verts = 0, chunk = 0;
                batch.Clear();
                for (int i = 0; i <= parts.Count; i++)
                {
                    bool flush = i == parts.Count || (batch.Count > 0 && verts + parts[i].verts > MaxVerts);
                    if (flush && batch.Count > 0)
                    {
                        var k = kv.Key;
                        Build(root, $"{name}_{k.mat.name}_{k.cx}_{k.cz}_{chunk++}", batch, verts, k.mat, k.cast, k.receive);
                        made++;
                        batch.Clear();
                        verts = 0;
                    }
                    if (i == parts.Count) break;
                    batch.Add(new CombineInstance { mesh = parts[i].mesh, subMeshIndex = parts[i].sub, transform = parts[i].m });
                    verts += parts[i].verts;
                }
            }

            foreach (var go in strip)
            {
                var mr = go.GetComponent<MeshRenderer>();
                mr.enabled = false;                      // gone this frame already
                Object.Destroy(mr);
                Object.Destroy(go.GetComponent<MeshFilter>());
            }
            return made;
        }

        static void Build(Transform root, string name, List<CombineInstance> parts, int verts, Material mat, ShadowCastingMode cast, bool receive)
        {
            var mesh = new Mesh { name = name };
            if (verts > MaxVerts) mesh.indexFormat = IndexFormat.UInt32;   // a single prop bigger than a chunk
            mesh.CombineMeshes(parts.ToArray(), true, true, false);
            mesh.UploadMeshData(true);                                       // never touched again: free the CPU copy

            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = cast;
            mr.receiveShadows = receive;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        }
    }
}
