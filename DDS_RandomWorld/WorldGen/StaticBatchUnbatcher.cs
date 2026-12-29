using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DDS_RandomWorld.WorldGen
{
    /// <summary>
    /// Unbatches static-batched MeshRenderers so buildings can be relocated cleanly at runtime.
    /// Uses 3 strategies in order:
    /// 1) Sibling MeshCollider original local mesh (fastest, zero copy)
    /// 2) CPU-readable combined mesh submesh extraction
    /// 3) Unity 6 GPU GraphicsBuffer readback (cached once per Combined Mesh!) for non-readable combined meshes
    /// </summary>
    public static class StaticBatchUnbatcher
    {
        public struct Stats
        {
            public int TotalRenderers;
            public int NativeMovable;
            public int UnbatchedFromCollider;
            public int UnbatchedFromReadable;
            public int UnbatchedFromGpu;
            public int FallbackWorldOffset;
        }

        private sealed class CachedGpuMesh
        {
            public bool Valid;
            public Vector3[] Positions;
            public Vector3[] Normals;
            public Vector2[] Uv0;
            public Vector2[] Uv1;
            public int[] Indices;
            public SubMeshDescriptor[] SubMeshes;
        }

        private static readonly Dictionary<int, CachedGpuMesh> _gpuCache = new Dictionary<int, CachedGpuMesh>();

        public static void ClearCache()
        {
            _gpuCache.Clear();
        }

        public static Stats PrepareForRelocation(GameObject root)
        {
            var stats = new Stats();
            if (root == null) return stats;

            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            stats.TotalRenderers = renderers.Length;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;

                mr.lightmapIndex = -1;
                mr.realtimeLightmapIndex = -1;

                if (!mr.isPartOfStaticBatch)
                {
                    stats.NativeMovable++;
                    continue;
                }

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null)
                {
                    stats.FallbackWorldOffset++;
                    continue;
                }

                // Strategy 1: Sibling MeshCollider has original unbatched local-space mesh
                MeshCollider mc = mr.GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh != null && !IsCombinedMesh(mc.sharedMesh))
                {
                    mf.sharedMesh = mc.sharedMesh;
                    RecreateMeshRenderer(mr);
                    stats.UnbatchedFromCollider++;
                    continue;
                }

                Mesh combined = mf.sharedMesh;
                if (combined == null)
                {
                    stats.FallbackWorldOffset++;
                    continue;
                }

                int subCount = mr.sharedMaterials != null && mr.sharedMaterials.Length > 0 ? mr.sharedMaterials.Length : 1;

                // Strategy 2 & 3: Extract from cached CPU/GPU data of this Combined Mesh
                CachedGpuMesh cached = GetOrReadMeshData(combined, out bool wasReadable);
                if (cached != null && cached.Valid)
                {
                    Mesh localMesh = SliceSubmeshToLocal(cached, mr.subMeshStartIndex, subCount, mr.transform);
                    if (localMesh != null)
                    {
                        mf.sharedMesh = localMesh;
                        RecreateMeshRenderer(mr);
                        if (wasReadable) stats.UnbatchedFromReadable++;
                        else stats.UnbatchedFromGpu++;
                        continue;
                    }
                }

                stats.FallbackWorldOffset++;
            }

            return stats;
        }

        public static bool IsCombinedMesh(Mesh m)
        {
            if (m == null) return false;
            string n = m.name;
            return !string.IsNullOrEmpty(n) && n.IndexOf("Combined Mesh", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static CachedGpuMesh GetOrReadMeshData(Mesh mesh, out bool wasReadable)
        {
            wasReadable = mesh.isReadable;
            int id = mesh.GetInstanceID();
            if (_gpuCache.TryGetValue(id, out var existing))
            {
                return existing;
            }

            var entry = new CachedGpuMesh();
            _gpuCache[id] = entry;

            try
            {
                int subCount = mesh.subMeshCount;
                entry.SubMeshes = new SubMeshDescriptor[subCount];
                for (int s = 0; s < subCount; s++)
                {
                    entry.SubMeshes[s] = mesh.GetSubMesh(s);
                }

                if (mesh.isReadable)
                {
                    entry.Positions = mesh.vertices;
                    entry.Normals = mesh.normals;
                    entry.Uv0 = mesh.uv;
                    entry.Uv1 = mesh.uv2;

                    // Flatten all submesh indices into one buffer matching SubMeshDescriptor.indexStart
                    int totalIndices = 0;
                    for (int s = 0; s < subCount; s++)
                        totalIndices = Mathf.Max(totalIndices, entry.SubMeshes[s].indexStart + entry.SubMeshes[s].indexCount);
                    entry.Indices = new int[totalIndices];
                    for (int s = 0; s < subCount; s++)
                    {
                        int[] tris = mesh.GetTriangles(s);
                        Array.Copy(tris, 0, entry.Indices, entry.SubMeshes[s].indexStart, Mathf.Min(tris.Length, entry.SubMeshes[s].indexCount));
                    }

                    entry.Valid = entry.Positions != null && entry.Positions.Length > 0;
                    return entry;
                }

                // Unity 6 GPU buffer readback (works even when isReadable == false!)
                int vertCount = mesh.vertexCount;
                if (vertCount <= 0) return entry;

                // Read vertex streams into byte arrays
                int streamCount = mesh.vertexBufferCount;
                byte[][] streams = new byte[streamCount][];
                int[] strides = new int[streamCount];

                for (int st = 0; st < streamCount; st++)
                {
                    strides[st] = mesh.GetVertexBufferStride(st);
                    if (strides[st] <= 0) continue;

                    using (GraphicsBuffer vb = mesh.GetVertexBuffer(st))
                    {
                        if (vb == null) continue;
                        int byteLen = vb.count * vb.stride;
                        byte[] raw = new byte[byteLen];
                        vb.GetData(raw);
                        streams[st] = raw;
                    }
                }

                entry.Positions = ReadVector3Attr(mesh, VertexAttribute.Position, vertCount, streams, strides);
                if (entry.Positions == null) return entry;

                entry.Normals = ReadVector3Attr(mesh, VertexAttribute.Normal, vertCount, streams, strides);
                entry.Uv0 = ReadVector2Attr(mesh, VertexAttribute.TexCoord0, vertCount, streams, strides);
                entry.Uv1 = ReadVector2Attr(mesh, VertexAttribute.TexCoord1, vertCount, streams, strides);

                // Read index buffer
                using (GraphicsBuffer ib = mesh.GetIndexBuffer())
                {
                    if (ib == null) return entry;
                    if (mesh.indexFormat == IndexFormat.UInt16)
                    {
                        ushort[] raw16 = new ushort[ib.count];
                        ib.GetData(raw16);
                        entry.Indices = new int[raw16.Length];
                        for (int i = 0; i < raw16.Length; i++) entry.Indices[i] = raw16[i];
                    }
                    else
                    {
                        uint[] raw32 = new uint[ib.count];
                        ib.GetData(raw32);
                        entry.Indices = new int[raw32.Length];
                        for (int i = 0; i < raw32.Length; i++) entry.Indices[i] = (int)raw32[i];
                    }
                }

                entry.Valid = entry.Indices != null && entry.Indices.Length > 0;
                RandomWorldPlugin.Log?.LogInfo($"[StaticBatchUnbatcher] GPU-cached '{mesh.name}': verts={vertCount}, indices={entry.Indices.Length}, submeshes={subCount}");
            }
            catch (Exception ex)
            {
                RandomWorldPlugin.Log?.LogWarning($"[StaticBatchUnbatcher] GPU readback failed for '{mesh.name}': {ex.Message}");
                entry.Valid = false;
            }

            return entry;
        }

        private static Mesh SliceSubmeshToLocal(CachedGpuMesh src, int subMeshStart, int subMeshCount, Transform tr)
        {
            if (src.SubMeshes == null || subMeshStart < 0 || subMeshStart >= src.SubMeshes.Length) return null;
            int count = Mathf.Clamp(subMeshCount, 1, src.SubMeshes.Length - subMeshStart);

            var indexMap = new Dictionary<int, int>(256);
            var newVerts = new List<Vector3>(256);
            bool hasNormals = src.Normals != null && src.Normals.Length == src.Positions.Length;
            bool hasUv0 = src.Uv0 != null && src.Uv0.Length == src.Positions.Length;
            bool hasUv1 = src.Uv1 != null && src.Uv1.Length == src.Positions.Length;

            var newNormals = hasNormals ? new List<Vector3>(256) : null;
            var newUv0 = hasUv0 ? new List<Vector2>(256) : null;
            var newUv1 = hasUv1 ? new List<Vector2>(256) : null;

            Matrix4x4 worldToLocal = tr.worldToLocalMatrix;
            var subTris = new List<int[]>(count);

            for (int s = 0; s < count; s++)
            {
                SubMeshDescriptor desc = src.SubMeshes[subMeshStart + s];
                int idxStart = desc.indexStart;
                int idxCount = desc.indexCount;
                int baseVert = desc.baseVertex;

                if (idxStart < 0 || idxCount <= 0 || idxStart + idxCount > src.Indices.Length)
                {
                    subTris.Add(Array.Empty<int>());
                    continue;
                }

                int[] remapped = new int[idxCount];
                for (int i = 0; i < idxCount; i++)
                {
                    int oldIdx = src.Indices[idxStart + i] + baseVert;
                    if (oldIdx < 0 || oldIdx >= src.Positions.Length) oldIdx = 0;

                    if (!indexMap.TryGetValue(oldIdx, out int newIdx))
                    {
                        newIdx = newVerts.Count;
                        indexMap[oldIdx] = newIdx;
                        newVerts.Add(worldToLocal.MultiplyPoint3x4(src.Positions[oldIdx]));
                        if (hasNormals) newNormals.Add(worldToLocal.MultiplyVector(src.Normals[oldIdx]).normalized);
                        if (hasUv0) newUv0.Add(src.Uv0[oldIdx]);
                        if (hasUv1) newUv1.Add(src.Uv1[oldIdx]);
                    }
                    remapped[i] = newIdx;
                }
                subTris.Add(remapped);
            }

            if (newVerts.Count == 0) return null;

            Mesh m = new Mesh { name = $"Unbatched_{tr.name}" };
            if (newVerts.Count > 65000) m.indexFormat = IndexFormat.UInt32;

            m.SetVertices(newVerts);
            if (hasNormals) m.SetNormals(newNormals);
            if (hasUv0) m.SetUVs(0, newUv0);
            if (hasUv1) m.SetUVs(1, newUv1);

            m.subMeshCount = count;
            for (int s = 0; s < count; s++)
            {
                m.SetTriangles(subTris[s], s);
            }

            if (!hasNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Vector3[] ReadVector3Attr(Mesh mesh, VertexAttribute attr, int vertCount, byte[][] streams, int[] strides)
        {
            if (!mesh.HasVertexAttribute(attr)) return null;
            int stream = mesh.GetVertexAttributeStream(attr);
            if (stream < 0 || stream >= streams.Length || streams[stream] == null) return null;

            int offset = mesh.GetVertexAttributeOffset(attr);
            int stride = strides[stream];
            VertexAttributeFormat fmt = mesh.GetVertexAttributeFormat(attr);
            int dim = mesh.GetVertexAttributeDimension(attr);
            if (dim < 3) return null;

            byte[] raw = streams[stream];
            Vector3[] result = new Vector3[vertCount];

            if (fmt == VertexAttributeFormat.Float32)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    int pos = i * stride + offset;
                    if (pos + 12 > raw.Length) break;
                    result[i] = new Vector3(
                        BitConverter.ToSingle(raw, pos),
                        BitConverter.ToSingle(raw, pos + 4),
                        BitConverter.ToSingle(raw, pos + 8));
                }
                return result;
            }
            if (fmt == VertexAttributeFormat.Float16)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    int pos = i * stride + offset;
                    if (pos + 6 > raw.Length) break;
                    result[i] = new Vector3(
                        Mathf.HalfToFloat(BitConverter.ToUInt16(raw, pos)),
                        Mathf.HalfToFloat(BitConverter.ToUInt16(raw, pos + 2)),
                        Mathf.HalfToFloat(BitConverter.ToUInt16(raw, pos + 4)));
                }
                return result;
            }
            if (fmt == VertexAttributeFormat.SNorm8)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    int pos = i * stride + offset;
                    if (pos + 3 > raw.Length) break;
                    result[i] = new Vector3(
                        ((sbyte)raw[pos]) / 127f,
                        ((sbyte)raw[pos + 1]) / 127f,
                        ((sbyte)raw[pos + 2]) / 127f);
                }
                return result;
            }
            return null;
        }

        private static Vector2[] ReadVector2Attr(Mesh mesh, VertexAttribute attr, int vertCount, byte[][] streams, int[] strides)
        {
            if (!mesh.HasVertexAttribute(attr)) return null;
            int stream = mesh.GetVertexAttributeStream(attr);
            if (stream < 0 || stream >= streams.Length || streams[stream] == null) return null;

            int offset = mesh.GetVertexAttributeOffset(attr);
            int stride = strides[stream];
            VertexAttributeFormat fmt = mesh.GetVertexAttributeFormat(attr);
            int dim = mesh.GetVertexAttributeDimension(attr);
            if (dim < 2) return null;

            byte[] raw = streams[stream];
            Vector2[] result = new Vector2[vertCount];

            if (fmt == VertexAttributeFormat.Float32)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    int pos = i * stride + offset;
                    if (pos + 8 > raw.Length) break;
                    result[i] = new Vector2(
                        BitConverter.ToSingle(raw, pos),
                        BitConverter.ToSingle(raw, pos + 4));
                }
                return result;
            }
            if (fmt == VertexAttributeFormat.Float16)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    int pos = i * stride + offset;
                    if (pos + 4 > raw.Length) break;
                    result[i] = new Vector2(
                        Mathf.HalfToFloat(BitConverter.ToUInt16(raw, pos)),
                        Mathf.HalfToFloat(BitConverter.ToUInt16(raw, pos + 2)));
                }
                return result;
            }
            return null;
        }

        private static void RecreateMeshRenderer(MeshRenderer oldMr)
        {
            GameObject go = oldMr.gameObject;
            var mats = oldMr.sharedMaterials;
            var shadowCasting = oldMr.shadowCastingMode;
            var receiveShadows = oldMr.receiveShadows;
            var lightProbes = oldMr.lightProbeUsage;
            var reflProbes = oldMr.reflectionProbeUsage;
            bool enabled = oldMr.enabled;

            UnityEngine.Object.DestroyImmediate(oldMr);

            MeshRenderer newMr = go.AddComponent<MeshRenderer>();
            newMr.sharedMaterials = mats;
            newMr.shadowCastingMode = shadowCasting;
            newMr.receiveShadows = receiveShadows;
            newMr.lightProbeUsage = lightProbes;
            newMr.reflectionProbeUsage = reflProbes;
            newMr.lightmapIndex = -1;
            newMr.realtimeLightmapIndex = -1;
            newMr.enabled = enabled;
        }
    }
}
