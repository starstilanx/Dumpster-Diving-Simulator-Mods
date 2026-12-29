using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace DDS_PrefabLoader.Loaders
{
    /// <summary>
    /// Pure C# Binary (v7100-7700+) and ASCII Autodesk FBX runtime loader.
    /// Zero native dependencies; parses GlobalSettings, Geometry, Model hierarchy,
    /// Material slots, Texture links, UVs, Normals, and multi-submesh polygons directly into Unity coordinates.
    /// </summary>
    public static class FbxModelLoader
    {
        private const string BinaryMagic = "Kaydara FBX Binary  \0";

        private sealed class FbxNode
        {
            public string Name;
            public readonly List<object> Properties = new List<object>();
            public readonly List<FbxNode> Children = new List<FbxNode>();

            public FbxNode Child(string name)
            {
                for (int i = 0; i < Children.Count; i++)
                {
                    if (string.Equals(Children[i].Name, name, StringComparison.Ordinal))
                        return Children[i];
                }
                return null;
            }

            public IEnumerable<FbxNode> ChildrenNamed(string name)
            {
                for (int i = 0; i < Children.Count; i++)
                {
                    if (string.Equals(Children[i].Name, name, StringComparison.Ordinal))
                        yield return Children[i];
                }
            }

            public long PropLong(int index, long fallback = 0)
            {
                if (index < 0 || index >= Properties.Count) return fallback;
                object p = Properties[index];
                if (p is long l) return l;
                if (p is int i) return i;
                if (p is short s) return s;
                if (p is double d) return (long)d;
                if (p is float f) return (long)f;
                return fallback;
            }

            public double PropDouble(int index, double fallback = 0)
            {
                if (index < 0 || index >= Properties.Count) return fallback;
                object p = Properties[index];
                if (p is double d) return d;
                if (p is float f) return f;
                if (p is int i) return i;
                if (p is long l) return l;
                if (p is short s) return s;
                return fallback;
            }

            public string PropString(int index, string fallback = "")
            {
                if (index < 0 || index >= Properties.Count) return fallback;
                return Properties[index]?.ToString() ?? fallback;
            }
        }

        private sealed class FbxModelInfo
        {
            public long Id;
            public string Name;
            public Vector3 LclTranslation = Vector3.zero;
            public Vector3 LclRotation = Vector3.zero;
            public Vector3 PreRotation = Vector3.zero;
            public Vector3 PostRotation = Vector3.zero;
            public Vector3 LclScaling = Vector3.one;
            public Vector3 GeometricTranslation = Vector3.zero;
            public Vector3 GeometricRotation = Vector3.zero;
            public Vector3 GeometricScaling = Vector3.one;
            public long ParentId;
            public readonly List<long> MaterialIds = new List<long>();
            public long GeometryId;
        }

        private sealed class FbxGeomInfo
        {
            public long Id;
            public string Name;
            public double[] Vertices;
            public int[] PolyVertexIndex;
            public double[] Normals;
            public int[] NormalIndex;
            public string NormalMapping = "";
            public string NormalRef = "";
            public double[] UVs;
            public int[] UVIndex;
            public string UVMapping = "";
            public string UVRef = "";
            public int[] MatIndices;
            public string MatMapping = "";
        }

        public static ParsedModelScene Load(string fbxPath, string packFolder)
        {
            var scene = new ParsedModelScene
            {
                SourcePath = fbxPath,
                SourceFormat = "FBX",
                PackFolder = packFolder
            };

            byte[] data = File.ReadAllBytes(fbxPath);
            FbxNode root = IsBinaryFbx(data) ? ParseBinary(data) : ParseAscii(Encoding.UTF8.GetString(data));
            if (root == null) return scene;

            // Global settings
            float unitScaleFactor = 1.0f; // FBX default = 1 cm per unit
            int upAxis = 1;               // 0=X, 1=Y, 2=Z
            int upAxisSign = 1;

            var globalSettings = root.Child("GlobalSettings");
            var gsProps = globalSettings?.Child("Properties70");
            if (gsProps != null)
            {
                foreach (var p in gsProps.ChildrenNamed("P"))
                {
                    string pname = p.PropString(0);
                    if (pname == "UnitScaleFactor")
                        unitScaleFactor = (float)p.PropDouble(4, 1.0);
                    else if (pname == "UpAxis")
                        upAxis = (int)p.PropLong(4, 1);
                    else if (pname == "UpAxisSign")
                        upAxisSign = (int)p.PropLong(4, 1);
                }
            }

            // FBX UnitScaleFactor is in cm; convert to meters
            float toMeters = unitScaleFactor * 0.01f;
            if (toMeters <= 0.00001f) toMeters = 0.01f;

            var geometries = new Dictionary<long, FbxGeomInfo>();
            var models = new Dictionary<long, FbxModelInfo>();
            var materials = new Dictionary<long, ParsedMaterialData>();
            var textureFileById = new Dictionary<long, string>();
            var videoFileById = new Dictionary<long, string>();

            var objectsNode = root.Child("Objects");
            if (objectsNode != null)
            {
                foreach (var child in objectsNode.Children)
                {
                    switch (child.Name)
                    {
                        case "Geometry":
                            var g = ParseGeometry(child);
                            if (g != null) geometries[g.Id] = g;
                            break;
                        case "Model":
                            var m = ParseModel(child);
                            if (m != null) models[m.Id] = m;
                            break;
                        case "Material":
                            var mat = ParseMaterial(child, out long matId);
                            if (mat != null)
                            {
                                materials[matId] = mat;
                                if (!scene.Materials.ContainsKey(mat.Name))
                                    scene.Materials[mat.Name] = mat;
                            }
                            break;
                        case "Texture":
                        {
                            long tid = child.PropLong(0);
                            string rel = child.Child("RelativeFilename")?.PropString(0);
                            string full = child.Child("FileName")?.PropString(0);
                            string chosen = !string.IsNullOrWhiteSpace(rel) ? rel : full;
                            if (!string.IsNullOrWhiteSpace(chosen))
                                textureFileById[tid] = CleanTextureName(chosen);
                            break;
                        }
                        case "Video":
                        {
                            long vid = child.PropLong(0);
                            string rel = child.Child("RelativeFilename")?.PropString(0);
                            string full = child.Child("FileName")?.PropString(0);
                            string chosen = !string.IsNullOrWhiteSpace(rel) ? rel : full;
                            if (!string.IsNullOrWhiteSpace(chosen))
                                videoFileById[vid] = CleanTextureName(chosen);
                            break;
                        }
                    }
                }
            }

            // Connections
            var connsNode = root.Child("Connections");
            if (connsNode != null)
            {
                // First pass: Video -> Texture
                foreach (var c in connsNode.ChildrenNamed("C"))
                {
                    long srcId = c.PropLong(1);
                    long dstId = c.PropLong(2);
                    if (videoFileById.TryGetValue(srcId, out string vfile) && !textureFileById.ContainsKey(dstId))
                    {
                        textureFileById[dstId] = vfile;
                    }
                }

                // Second pass: Geometry/Model/Material/Texture links
                foreach (var c in connsNode.ChildrenNamed("C"))
                {
                    string ctype = c.PropString(0);
                    long srcId = c.PropLong(1);
                    long dstId = c.PropLong(2);
                    string propName = c.Properties.Count >= 4 ? c.PropString(3) : "";

                    if (geometries.ContainsKey(srcId) && models.TryGetValue(dstId, out var dstModel))
                    {
                        dstModel.GeometryId = srcId;
                    }
                    else if (models.TryGetValue(srcId, out var childModel) && models.ContainsKey(dstId))
                    {
                        childModel.ParentId = dstId;
                    }
                    else if (materials.ContainsKey(srcId) && models.TryGetValue(dstId, out var matDstModel))
                    {
                        matDstModel.MaterialIds.Add(srcId);
                    }
                    else if (textureFileById.TryGetValue(srcId, out string texFile) && materials.TryGetValue(dstId, out var dstMat))
                    {
                        AssignTextureHint(dstMat, propName, texFile);
                    }
                }
            }

            // Compute world transforms for all models in FBX space
            var worldCache = new Dictionary<long, Matrix4x4>();
            Matrix4x4 GetWorldMatrix(long modelId, int depth)
            {
                if (modelId == 0 || depth > 64) return Matrix4x4.identity;
                if (worldCache.TryGetValue(modelId, out var cached)) return cached;
                if (!models.TryGetValue(modelId, out var mi)) return Matrix4x4.identity;

                Matrix4x4 local = BuildFbxLocalMatrix(mi.LclTranslation, mi.PreRotation, mi.LclRotation, mi.PostRotation, mi.LclScaling);
                Matrix4x4 world = (mi.ParentId != 0 && models.ContainsKey(mi.ParentId))
                    ? GetWorldMatrix(mi.ParentId, depth + 1) * local
                    : local;
                worldCache[modelId] = world;
                return world;
            }

            // Build ParsedMeshNode for every model that has geometry
            foreach (var kv in models)
            {
                var mi = kv.Value;
                if (mi.GeometryId == 0 || !geometries.TryGetValue(mi.GeometryId, out var geom))
                    continue;
                if (geom.Vertices == null || geom.Vertices.Length < 9 || geom.PolyVertexIndex == null || geom.PolyVertexIndex.Length < 3)
                    continue;

                Matrix4x4 modelWorld = GetWorldMatrix(mi.Id, 0);
                Matrix4x4 geomMatrix = BuildFbxLocalMatrix(mi.GeometricTranslation, Vector3.zero, mi.GeometricRotation, Vector3.zero, mi.GeometricScaling);
                Matrix4x4 fullFbxMatrix = modelWorld * geomMatrix;

                var node = BuildMeshNode(mi, geom, fullFbxMatrix, toMeters, upAxis, upAxisSign, materials);
                if (node != null && node.SubMeshes.Count > 0)
                {
                    scene.Nodes.Add(node);
                }
            }

            // Fallback: if file had standalone Geometry nodes not wired to any Model
            if (scene.Nodes.Count == 0 && geometries.Count > 0)
            {
                foreach (var kv in geometries)
                {
                    var dummy = new FbxModelInfo { Id = kv.Key, Name = kv.Value.Name, GeometryId = kv.Key };
                    foreach (var matKv in materials) dummy.MaterialIds.Add(matKv.Key);
                    var node = BuildMeshNode(dummy, kv.Value, Matrix4x4.identity, toMeters, upAxis, upAxisSign, materials);
                    if (node != null && node.SubMeshes.Count > 0)
                        scene.Nodes.Add(node);
                }
            }

            return scene;
        }

        private static ParsedMeshNode BuildMeshNode(
            FbxModelInfo model,
            FbxGeomInfo geom,
            Matrix4x4 fbxMatrix,
            float toMeters,
            int upAxis,
            int upAxisSign,
            Dictionary<long, ParsedMaterialData> materials)
        {
            int controlPointCount = geom.Vertices.Length / 3;
            int[] pvi = geom.PolyVertexIndex;

            // Pre-transform control points to Unity space (meters, Y-up, left-handed)
            var unityControlPts = new Vector3[controlPointCount];
            for (int i = 0; i < controlPointCount; i++)
            {
                var p = new Vector3(
                    (float)geom.Vertices[i * 3],
                    (float)geom.Vertices[i * 3 + 1],
                    (float)geom.Vertices[i * 3 + 2]);
                Vector3 wp = fbxMatrix.MultiplyPoint3x4(p);
                unityControlPts[i] = FbxPointToUnity(wp, toMeters, upAxis, upAxisSign);
            }

            // Normal transform matrix: pure C# 3x3 cofactor matrix (proportional to inverse-transpose, safe for non-uniform scale)
            Matrix4x4 normMat = ComputeNormalMatrix(fbxMatrix);
            bool hasNormals = geom.Normals != null && geom.Normals.Length >= 3;
            bool hasUvs = geom.UVs != null && geom.UVs.Length >= 2;

            var outVerts = new List<Vector3>(pvi.Length);
            var outNorms = new List<Vector3>(pvi.Length);
            var outUvs = new List<Vector2>(pvi.Length);
            var subMeshMap = new Dictionary<int, List<int>>();

            var polyVerts = new List<int>(16);
            int polyIndex = 0;

            for (int pv = 0; pv < pvi.Length; pv++)
            {
                int raw = pvi[pv];
                bool isEnd = raw < 0;
                int cpIdx = isEnd ? (~raw) : raw;
                if (cpIdx < 0 || cpIdx >= controlPointCount)
                {
                    if (isEnd) { polyVerts.Clear(); polyIndex++; }
                    continue;
                }

                int outIdx = outVerts.Count;
                outVerts.Add(unityControlPts[cpIdx]);

                if (hasNormals)
                {
                    Vector3 fn = ReadFbxVec3(geom.Normals, geom.NormalIndex, geom.NormalMapping, geom.NormalRef, cpIdx, pv, polyIndex);
                    Vector3 wn = normMat.MultiplyVector(fn);
                    Vector3 un = FbxPointToUnity(wn, 1f, upAxis, upAxisSign);
                    outNorms.Add(un.sqrMagnitude > 1e-8f ? un.normalized : Vector3.up);
                }

                if (hasUvs)
                {
                    Vector2 uv = ReadFbxVec2(geom.UVs, geom.UVIndex, geom.UVMapping, geom.UVRef, cpIdx, pv, polyIndex);
                    outUvs.Add(uv);
                }

                polyVerts.Add(outIdx);

                if (isEnd)
                {
                    if (polyVerts.Count >= 3)
                    {
                        int matSlot = 0;
                        if (geom.MatIndices != null && geom.MatIndices.Length > 0)
                        {
                            if (geom.MatMapping == "ByPolygon" && polyIndex < geom.MatIndices.Length)
                                matSlot = geom.MatIndices[polyIndex];
                            else
                                matSlot = geom.MatIndices[0];
                        }

                        if (!subMeshMap.TryGetValue(matSlot, out var tris))
                        {
                            tris = new List<int>(256);
                            subMeshMap[matSlot] = tris;
                        }

                        // Flip winding because FbxPointToUnity mirrors handedness (det = -1)
                        int v0 = polyVerts[0];
                        for (int k = 1; k < polyVerts.Count - 1; k++)
                        {
                            tris.Add(v0);
                            tris.Add(polyVerts[k + 1]);
                            tris.Add(polyVerts[k]);
                        }
                    }

                    polyVerts.Clear();
                    polyIndex++;
                }
            }

            if (outVerts.Count == 0 || subMeshMap.Count == 0) return null;

            var node = new ParsedMeshNode
            {
                Name = string.IsNullOrWhiteSpace(model.Name) ? geom.Name : model.Name,
                Vertices = outVerts.ToArray(),
                Normals = hasNormals ? outNorms.ToArray() : Array.Empty<Vector3>(),
                UVs = hasUvs ? outUvs.ToArray() : Array.Empty<Vector2>(),
                VerticesInRootSpace = true,
                LocalToRoot = Matrix4x4.identity
            };

            var sortedSlots = new List<int>(subMeshMap.Keys);
            sortedSlots.Sort();
            foreach (int slot in sortedSlots)
            {
                string matName = "Default";
                if (slot >= 0 && slot < model.MaterialIds.Count && materials.TryGetValue(model.MaterialIds[slot], out var mdata))
                {
                    matName = mdata.Name;
                }
                else if (model.MaterialIds.Count > 0 && materials.TryGetValue(model.MaterialIds[0], out var fallbackMat))
                {
                    matName = fallbackMat.Name;
                }

                node.SubMeshes.Add(new ParsedSubMesh
                {
                    MaterialName = matName,
                    Triangles = subMeshMap[slot]
                });
            }

            return node;
        }

        private static Matrix4x4 ComputeNormalMatrix(Matrix4x4 m)
        {
            // Cofactor matrix of upper-left 3x3 = det(M) * (M^-1)^T.
            // Works cleanly for uniform & non-uniform scale and never throws on singular matrices.
            float a = m.m00, b = m.m01, c = m.m02;
            float d = m.m10, e = m.m11, f = m.m12;
            float g = m.m20, h = m.m21, i = m.m22;

            float c00 = e * i - f * h;
            float c01 = -(d * i - f * g);
            float c02 = d * h - e * g;

            float c10 = -(b * i - c * h);
            float c11 = a * i - c * g;
            float c12 = -(a * h - b * g);

            float c20 = b * f - c * e;
            float c21 = -(a * f - c * d);
            float c22 = a * e - b * d;

            float det = a * c00 + b * c01 + c * c02;
            float sign = det < 0f ? -1f : 1f;

            Matrix4x4 r = Matrix4x4.identity;
            r.m00 = c00 * sign; r.m01 = c01 * sign; r.m02 = c02 * sign;
            r.m10 = c10 * sign; r.m11 = c11 * sign; r.m12 = c12 * sign;
            r.m20 = c20 * sign; r.m21 = c21 * sign; r.m22 = c22 * sign;
            return r;
        }

        private static Vector3 FbxPointToUnity(Vector3 p, float scale, int upAxis, int upAxisSign)
        {
            p *= scale;
            if (upAxis == 2)
            {
                // Right-handed Z-up -> Left-handed Y-up (det = -1)
                return new Vector3(p.x, p.z * upAxisSign, p.y);
            }
            // Right-handed Y-up -> Left-handed Y-up (det = -1)
            return new Vector3(-p.x, p.y * upAxisSign, p.z);
        }

        private static Matrix4x4 BuildFbxLocalMatrix(Vector3 t, Vector3 preRot, Vector3 rot, Vector3 postRot, Vector3 s)
        {
            Matrix4x4 mt = Matrix4x4.Translate(t);
            Matrix4x4 mPre = EulerXyzMatrix(preRot);
            Matrix4x4 mRot = EulerXyzMatrix(rot);
            Matrix4x4 mPost = EulerXyzMatrix(postRot);
            Matrix4x4 ms = Matrix4x4.Scale(s);
            return mt * mPre * mRot * mPost * ms;
        }

        private static Matrix4x4 EulerXyzMatrix(Vector3 deg)
        {
            if (deg.sqrMagnitude < 1e-10f) return Matrix4x4.identity;
            float rx = deg.x * Mathf.Deg2Rad;
            float ry = deg.y * Mathf.Deg2Rad;
            float rz = deg.z * Mathf.Deg2Rad;

            float cx = Mathf.Cos(rx), sx = Mathf.Sin(rx);
            float cy = Mathf.Cos(ry), sy = Mathf.Sin(ry);
            float cz = Mathf.Cos(rz), sz = Mathf.Sin(rz);

            Matrix4x4 mx = Matrix4x4.identity;
            mx.m11 = cx; mx.m12 = -sx;
            mx.m21 = sx; mx.m22 = cx;

            Matrix4x4 my = Matrix4x4.identity;
            my.m00 = cy; my.m02 = sy;
            my.m20 = -sy; my.m22 = cy;

            Matrix4x4 mz = Matrix4x4.identity;
            mz.m00 = cz; mz.m01 = -sz;
            mz.m10 = sz; mz.m11 = cz;

            // FBX eEulerXYZ applies X, then Y, then Z: M = Rz * Ry * Rx
            return mz * my * mx;
        }

        private static Vector3 ReadFbxVec3(double[] data, int[] indices, string mapping, string refMode, int cpIdx, int pvIdx, int polyIdx)
        {
            int idx = ResolveElementIndex(indices, mapping, refMode, cpIdx, pvIdx, polyIdx);
            int off = idx * 3;
            if (off < 0 || off + 2 >= data.Length) return Vector3.up;
            return new Vector3((float)data[off], (float)data[off + 1], (float)data[off + 2]);
        }

        private static Vector2 ReadFbxVec2(double[] data, int[] indices, string mapping, string refMode, int cpIdx, int pvIdx, int polyIdx)
        {
            int idx = ResolveElementIndex(indices, mapping, refMode, cpIdx, pvIdx, polyIdx);
            int off = idx * 2;
            if (off < 0 || off + 1 >= data.Length) return Vector2.zero;
            return new Vector2((float)data[off], (float)data[off + 1]);
        }

        private static int ResolveElementIndex(int[] indices, string mapping, string refMode, int cpIdx, int pvIdx, int polyIdx)
        {
            int elemIdx;
            switch (mapping)
            {
                case "ByControlPoint": elemIdx = cpIdx; break;
                case "ByPolygon": elemIdx = polyIdx; break;
                case "AllSame": elemIdx = 0; break;
                default: elemIdx = pvIdx; break; // ByPolygonVertex
            }

            if (refMode == "IndexToDirect" && indices != null && indices.Length > 0)
            {
                if (elemIdx >= 0 && elemIdx < indices.Length)
                    return indices[elemIdx];
                return -1;
            }
            return elemIdx;
        }

        private static FbxGeomInfo ParseGeometry(FbxNode node)
        {
            if (node.PropString(2) != "Mesh") return null;

            var g = new FbxGeomInfo
            {
                Id = node.PropLong(0),
                Name = CleanFbxName(node.PropString(1))
            };

            var vertsNode = node.Child("Vertices");
            if (vertsNode != null && vertsNode.Properties.Count > 0)
                g.Vertices = ToDoubleArray(vertsNode.Properties[0]);

            var pviNode = node.Child("PolygonVertexIndex");
            if (pviNode != null && pviNode.Properties.Count > 0)
                g.PolyVertexIndex = ToIntArray(pviNode.Properties[0]);

            var normLayer = node.Child("LayerElementNormal");
            if (normLayer != null)
            {
                g.NormalMapping = normLayer.Child("MappingInformationType")?.PropString(0) ?? "";
                g.NormalRef = normLayer.Child("ReferenceInformationType")?.PropString(0) ?? "";
                var nArr = normLayer.Child("Normals");
                if (nArr != null && nArr.Properties.Count > 0) g.Normals = ToDoubleArray(nArr.Properties[0]);
                var nIdx = normLayer.Child("NormalsIndex");
                if (nIdx != null && nIdx.Properties.Count > 0) g.NormalIndex = ToIntArray(nIdx.Properties[0]);
            }

            var uvLayer = node.Child("LayerElementUV");
            if (uvLayer != null)
            {
                g.UVMapping = uvLayer.Child("MappingInformationType")?.PropString(0) ?? "";
                g.UVRef = uvLayer.Child("ReferenceInformationType")?.PropString(0) ?? "";
                var uvArr = uvLayer.Child("UV");
                if (uvArr != null && uvArr.Properties.Count > 0) g.UVs = ToDoubleArray(uvArr.Properties[0]);
                var uvIdx = uvLayer.Child("UVIndex");
                if (uvIdx != null && uvIdx.Properties.Count > 0) g.UVIndex = ToIntArray(uvIdx.Properties[0]);
            }

            var matLayer = node.Child("LayerElementMaterial");
            if (matLayer != null)
            {
                g.MatMapping = matLayer.Child("MappingInformationType")?.PropString(0) ?? "";
                var mArr = matLayer.Child("Materials");
                if (mArr != null && mArr.Properties.Count > 0) g.MatIndices = ToIntArray(mArr.Properties[0]);
            }

            return g;
        }

        private static FbxModelInfo ParseModel(FbxNode node)
        {
            var m = new FbxModelInfo
            {
                Id = node.PropLong(0),
                Name = CleanFbxName(node.PropString(1))
            };

            var props = node.Child("Properties70");
            if (props != null)
            {
                foreach (var p in props.ChildrenNamed("P"))
                {
                    string pname = p.PropString(0);
                    switch (pname)
                    {
                        case "Lcl Translation": m.LclTranslation = ReadP70Vec3(p); break;
                        case "Lcl Rotation": m.LclRotation = ReadP70Vec3(p); break;
                        case "PreRotation": m.PreRotation = ReadP70Vec3(p); break;
                        case "PostRotation": m.PostRotation = ReadP70Vec3(p); break;
                        case "Lcl Scaling": m.LclScaling = ReadP70Vec3(p, Vector3.one); break;
                        case "GeometricTranslation": m.GeometricTranslation = ReadP70Vec3(p); break;
                        case "GeometricRotation": m.GeometricRotation = ReadP70Vec3(p); break;
                        case "GeometricScaling": m.GeometricScaling = ReadP70Vec3(p, Vector3.one); break;
                    }
                }
            }
            return m;
        }

        private static ParsedMaterialData ParseMaterial(FbxNode node, out long id)
        {
            id = node.PropLong(0);
            string name = CleanFbxName(node.PropString(1));
            if (string.IsNullOrWhiteSpace(name)) name = "Material_" + id;

            var mat = new ParsedMaterialData { Name = name };
            if (name.IndexOf("transparent", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                mat.IsTransparent = true;
            }

            var props = node.Child("Properties70");
            if (props != null)
            {
                foreach (var p in props.ChildrenNamed("P"))
                {
                    string pname = p.PropString(0);
                    if (pname == "DiffuseColor" || pname == "BaseColor")
                    {
                        var c = ReadP70Vec3(p, Vector3.one);
                        // Avoid pitch black fallback unless intentional
                        if (c.x + c.y + c.z > 0.01f)
                            mat.BaseColor = new Color(Mathf.Clamp01(c.x), Mathf.Clamp01(c.y), Mathf.Clamp01(c.z), mat.BaseColor.a);
                    }
                    else if (pname == "Opacity" || pname == "TransparencyFactor")
                    {
                        float val = (float)p.PropDouble(4, 1.0);
                        if (pname == "TransparencyFactor" && val > 0.05f && val < 0.99f)
                        {
                            mat.BaseColor.a = Mathf.Clamp01(1f - val);
                            mat.IsTransparent = true;
                        }
                        else if (pname == "Opacity" && val < 0.98f)
                        {
                            mat.BaseColor.a = Mathf.Clamp01(val);
                            mat.IsTransparent = true;
                        }
                    }
                    else if (pname == "Metallic" || pname == "Metalness")
                    {
                        mat.Metallic = Mathf.Clamp01((float)p.PropDouble(4, 0.0));
                    }
                    else if (pname == "Roughness")
                    {
                        mat.Roughness = Mathf.Clamp01((float)p.PropDouble(4, 0.65));
                    }
                }
            }

            return mat;
        }

        private static void AssignTextureHint(ParsedMaterialData mat, string propName, string texFile)
        {
            string p = (propName ?? "").ToLowerInvariant();
            string f = (texFile ?? "").ToLowerInvariant();

            if (p.Contains("normal") || p.Contains("bump") || f.Contains("_normal") || f.Contains("_nopengl") || f.EndsWith("_n.png") || f.EndsWith("_n.jpg"))
                mat.NormalTextureHint ??= texFile;
            else if (p.Contains("emiss") || f.Contains("emiss"))
                mat.EmissionTextureHint ??= texFile;
            else if (p.Contains("metal") || f.Contains("metal"))
                mat.MetallicTextureHint ??= texFile;
            else if (p.Contains("rough") || p.Contains("shini") || f.Contains("rough") || f.EndsWith("_r.png"))
                mat.RoughnessTextureHint ??= texFile;
            else if (p.Contains("ao") || p.Contains("occlu") || f.Contains("_ao"))
                mat.AoTextureHint ??= texFile;
            else if (p.Contains("transpar") || p.Contains("opac") || f.Contains("alpha"))
            {
                mat.OpacityTextureHint ??= texFile;
                if (mat.Name.IndexOf("transparent", StringComparison.OrdinalIgnoreCase) >= 0)
                    mat.IsTransparent = true;
            }
            else if (p.Contains("diffuse") || p.Contains("basecolor") || p.Contains("color") || string.IsNullOrEmpty(mat.DiffuseTextureHint))
            {
                mat.DiffuseTextureHint = texFile;
            }
        }

        private static Vector3 ReadP70Vec3(FbxNode p, Vector3? fallback = null)
        {
            if (p.Properties.Count >= 7)
            {
                return new Vector3(
                    (float)p.PropDouble(4),
                    (float)p.PropDouble(5),
                    (float)p.PropDouble(6));
            }
            return fallback ?? Vector3.zero;
        }

        private static string CleanFbxName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            // FBX binary separates name and class by "\x00\x01"
            int nullIdx = raw.IndexOf('\0');
            if (nullIdx >= 0) raw = raw.Substring(0, nullIdx);
            // FBX ASCII uses "Model::Name"
            int dblColon = raw.IndexOf("::", StringComparison.Ordinal);
            if (dblColon >= 0) raw = raw.Substring(dblColon + 2);
            return raw.Trim();
        }

        private static string CleanTextureName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            raw = raw.Replace('\\', '/');
            int slash = raw.LastIndexOf('/');
            return slash >= 0 ? raw.Substring(slash + 1) : raw;
        }

        private static double[] ToDoubleArray(object prop)
        {
            if (prop is double[] da) return da;
            if (prop is float[] fa)
            {
                var r = new double[fa.Length];
                for (int i = 0; i < fa.Length; i++) r[i] = fa[i];
                return r;
            }
            if (prop is List<double> ld) return ld.ToArray();
            return null;
        }

        private static int[] ToIntArray(object prop)
        {
            if (prop is int[] ia) return ia;
            if (prop is long[] la)
            {
                var r = new int[la.Length];
                for (int i = 0; i < la.Length; i++) r[i] = (int)la[i];
                return r;
            }
            if (prop is List<int> li) return li.ToArray();
            return null;
        }

        // ==================== Binary FBX Parser ====================

        private static bool IsBinaryFbx(byte[] data)
        {
            if (data == null || data.Length < 27) return false;
            for (int i = 0; i < BinaryMagic.Length; i++)
            {
                if (data[i] != (byte)BinaryMagic[i]) return false;
            }
            return true;
        }

        private static FbxNode ParseBinary(byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var br = new BinaryReader(ms);

            ms.Position = 23;
            uint version = br.ReadUInt32();
            bool is64Bit = version >= 7500;

            var root = new FbxNode { Name = "Root" };
            while (ms.Position < ms.Length)
            {
                var node = ReadBinaryNode(br, is64Bit);
                if (node == null) break;
                root.Children.Add(node);
            }
            return root;
        }

        private static FbxNode ReadBinaryNode(BinaryReader br, bool is64Bit)
        {
            long endOffset = is64Bit ? (long)br.ReadUInt64() : br.ReadUInt32();
            long numProperties = is64Bit ? (long)br.ReadUInt64() : br.ReadUInt32();
            long propertyListLen = is64Bit ? (long)br.ReadUInt64() : br.ReadUInt32();
            byte nameLen = br.ReadByte();

            if (endOffset == 0 && numProperties == 0 && propertyListLen == 0 && nameLen == 0)
                return null;

            string name = nameLen > 0 ? Encoding.ASCII.GetString(br.ReadBytes(nameLen)) : "";
            var node = new FbxNode { Name = name };

            long propsEnd = br.BaseStream.Position + propertyListLen;
            for (long i = 0; i < numProperties; i++)
            {
                node.Properties.Add(ReadBinaryProperty(br));
            }
            if (br.BaseStream.Position < propsEnd)
                br.BaseStream.Position = propsEnd;

            int nullRecordSize = is64Bit ? 25 : 13;
            while (br.BaseStream.Position + nullRecordSize <= endOffset)
            {
                var child = ReadBinaryNode(br, is64Bit);
                if (child == null) break;
                node.Children.Add(child);
            }

            if (br.BaseStream.Position != endOffset && endOffset <= br.BaseStream.Length)
                br.BaseStream.Position = endOffset;

            return node;
        }

        private static object ReadBinaryProperty(BinaryReader br)
        {
            char typeCode = (char)br.ReadByte();
            switch (typeCode)
            {
                case 'Y': return br.ReadInt16();
                case 'C': return br.ReadByte() != 0;
                case 'I': return br.ReadInt32();
                case 'F': return br.ReadSingle();
                case 'D': return br.ReadDouble();
                case 'L': return br.ReadInt64();
                case 'S':
                {
                    int len = br.ReadInt32();
                    return len > 0 ? Encoding.UTF8.GetString(br.ReadBytes(len)) : "";
                }
                case 'R':
                {
                    int len = br.ReadInt32();
                    return len > 0 ? br.ReadBytes(len) : Array.Empty<byte>();
                }
                case 'f': return ReadBinaryArray<float>(br, 4);
                case 'd': return ReadBinaryArray<double>(br, 8);
                case 'i': return ReadBinaryArray<int>(br, 4);
                case 'l': return ReadBinaryArray<long>(br, 8);
                case 'b': return ReadBinaryArray<byte>(br, 1);
                default:
                    throw new InvalidDataException($"Unknown FBX property type '{typeCode}' at offset {br.BaseStream.Position}");
            }
        }

        private static T[] ReadBinaryArray<T>(BinaryReader br, int elemSize) where T : struct
        {
            int arrayLen = br.ReadInt32();
            int encoding = br.ReadInt32();
            int compLen = br.ReadInt32();

            byte[] rawBytes;
            if (encoding == 0)
            {
                rawBytes = br.ReadBytes(arrayLen * elemSize);
            }
            else if (encoding == 1)
            {
                byte[] comp = br.ReadBytes(compLen);
                rawBytes = DecompressZlib(comp, arrayLen * elemSize);
            }
            else
            {
                throw new InvalidDataException($"Unsupported FBX array encoding {encoding}");
            }

            var result = new T[arrayLen];
            Buffer.BlockCopy(rawBytes, 0, result, 0, Math.Min(rawBytes.Length, arrayLen * elemSize));
            return result;
        }

        private static byte[] DecompressZlib(byte[] comp, int expectedLen)
        {
            // Zlib stream has 2-byte header (CMF, FLG) before raw deflate payload
            int offset = (comp.Length >= 2) ? 2 : 0;
            int length = Math.Max(0, comp.Length - offset);
            using var input = new MemoryStream(comp, offset, length);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            var output = new byte[expectedLen];
            int total = 0;
            while (total < expectedLen)
            {
                int n = deflate.Read(output, total, expectedLen - total);
                if (n <= 0) break;
                total += n;
            }
            return output;
        }

        // ==================== ASCII FBX Parser ====================

        private static FbxNode ParseAscii(string text)
        {
            var root = new FbxNode { Name = "Root" };
            var stack = new Stack<FbxNode>();
            stack.Push(root);

            int pos = 0;
            int len = text.Length;

            void SkipWsAndComments()
            {
                while (pos < len)
                {
                    char c = text[pos];
                    if (char.IsWhiteSpace(c)) { pos++; continue; }
                    if (c == ';')
                    {
                        while (pos < len && text[pos] != '\n') pos++;
                        continue;
                    }
                    break;
                }
            }

            string ReadIdent()
            {
                int start = pos;
                while (pos < len && (char.IsLetterOrDigit(text[pos]) || text[pos] == '_' || text[pos] == '-'))
                    pos++;
                return text.Substring(start, pos - start);
            }

            while (pos < len)
            {
                SkipWsAndComments();
                if (pos >= len) break;

                if (text[pos] == '}')
                {
                    pos++;
                    if (stack.Count > 1) stack.Pop();
                    continue;
                }

                string name = ReadIdent();
                if (string.IsNullOrEmpty(name)) { pos++; continue; }

                SkipWsAndComments();
                if (pos < len && text[pos] == ':') pos++;

                var node = new FbxNode { Name = name };
                stack.Peek().Children.Add(node);

                // Read properties until '{' or newline (or next key)
                while (pos < len)
                {
                    while (pos < len && (text[pos] == ' ' || text[pos] == '\t' || text[pos] == ',')) pos++;
                    if (pos >= len || text[pos] == '\r' || text[pos] == '\n') break;
                    if (text[pos] == '{')
                    {
                        pos++;
                        stack.Push(node);
                        break;
                    }
                    if (text[pos] == ';')
                    {
                        while (pos < len && text[pos] != '\n') pos++;
                        break;
                    }
                    if (text[pos] == '"')
                    {
                        pos++;
                        int s = pos;
                        while (pos < len && text[pos] != '"') pos++;
                        node.Properties.Add(text.Substring(s, pos - s));
                        if (pos < len && text[pos] == '"') pos++;
                    }
                    else if (text[pos] == '*')
                    {
                        // Array header like *123 { a: 1,2,3 }
                        pos++;
                        int s = pos;
                        while (pos < len && char.IsDigit(text[pos])) pos++;
                        int count = int.TryParse(text.Substring(s, pos - s), out int cnt) ? cnt : 0;
                        SkipWsAndComments();
                        if (pos < len && text[pos] == '{')
                        {
                            pos++;
                            int braceStart = pos;
                            int depth = 1;
                            while (pos < len && depth > 0)
                            {
                                if (text[pos] == '{') depth++;
                                else if (text[pos] == '}') depth--;
                                pos++;
                            }
                            string inner = text.Substring(braceStart, Math.Max(0, pos - braceStart - 1));
                            int colon = inner.IndexOf(':');
                            if (colon >= 0) inner = inner.Substring(colon + 1);
                            node.Properties.Add(ParseAsciiNumberArray(inner, node.Name, count));
                        }
                        break;
                    }
                    else
                    {
                        int s = pos;
                        while (pos < len && text[pos] != ',' && text[pos] != '{' && text[pos] != '\r' && text[pos] != '\n' && text[pos] != ';')
                            pos++;
                        string tok = text.Substring(s, pos - s).Trim();
                        if (long.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lv))
                            node.Properties.Add(lv);
                        else if (double.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv))
                            node.Properties.Add(dv);
                        else
                            node.Properties.Add(tok);
                    }
                }
            }

            return root;
        }

        private static object ParseAsciiNumberArray(string raw, string nodeName, int capacity)
        {
            bool isInt = nodeName == "PolygonVertexIndex" || nodeName == "Materials" ||
                         nodeName.EndsWith("Index", StringComparison.Ordinal);

            string[] parts = raw.Split(new[] { ',', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (isInt)
            {
                var arr = new int[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out arr[i]);
                return arr;
            }
            else
            {
                var arr = new double[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out arr[i]);
                return arr;
            }
        }
    }
}
