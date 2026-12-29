using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace DDS_PrefabLoader.Loaders
{
    /// <summary>
    /// Pure C# Wavefront .OBJ + .MTL runtime loader.
    /// Supports positions, normals, UVs, arbitrary n-gon fan triangulation, negative indices,
    /// multi-object/group splitting, URL-encoded mtllib paths, and right-to-left-handed Unity conversion.
    /// </summary>
    public static class ObjModelLoader
    {
        private struct VertexKey : IEquatable<VertexKey>
        {
            public int V;
            public int Vt;
            public int Vn;

            public bool Equals(VertexKey other) => V == other.V && Vt == other.Vt && Vn == other.Vn;
            public override bool Equals(object obj) => obj is VertexKey other && Equals(other);
            public override int GetHashCode() => (V * 397) ^ (Vt * 31) ^ Vn;
        }

        private sealed class ObjectBuilder
        {
            public string Name;
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Norms = new List<Vector3>();
            public readonly List<Vector2> UVs = new List<Vector2>();
            public readonly Dictionary<VertexKey, int> Lookup = new Dictionary<VertexKey, int>();
            public readonly Dictionary<string, List<int>> SubMeshes = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            public bool HasNormals;
            public bool HasUVs;
        }

        public static ParsedModelScene Load(string objPath, string packFolder)
        {
            var scene = new ParsedModelScene
            {
                SourcePath = objPath,
                SourceFormat = "OBJ",
                PackFolder = packFolder
            };

            string dir = Path.GetDirectoryName(objPath) ?? "";
            string defaultName = Path.GetFileNameWithoutExtension(objPath);

            var rawPos = new List<Vector3>(4096);
            var rawNorm = new List<Vector3>(4096);
            var rawUv = new List<Vector2>(4096);

            var builders = new List<ObjectBuilder>();
            var builderByName = new Dictionary<string, ObjectBuilder>(StringComparer.OrdinalIgnoreCase);

            ObjectBuilder GetOrCreateBuilder(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) name = defaultName;
                if (!builderByName.TryGetValue(name, out var b))
                {
                    b = new ObjectBuilder { Name = name };
                    builderByName[name] = b;
                    builders.Add(b);
                }
                return b;
            }

            ObjectBuilder current = null;
            string currentMat = "Default";
            var faceCornerBuffer = new List<int>(16);

            using (var reader = new StreamReader(objPath))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;

                    int sp = FindWhitespace(line, 0);
                    string cmd = sp < 0 ? line : line.Substring(0, sp);
                    string rest = sp < 0 ? "" : line.Substring(sp).Trim();

                    switch (cmd)
                    {
                        case "v":
                        {
                            if (TryParseVec3(rest, out var p))
                            {
                                // OBJ is right-handed Y-up; flip X for Unity left-handed Y-up
                                rawPos.Add(new Vector3(-p.x, p.y, p.z));
                            }
                            break;
                        }
                        case "vn":
                        {
                            if (TryParseVec3(rest, out var n))
                            {
                                rawNorm.Add(new Vector3(-n.x, n.y, n.z).normalized);
                            }
                            break;
                        }
                        case "vt":
                        {
                            if (TryParseVec2(rest, out var uv))
                            {
                                rawUv.Add(uv);
                            }
                            break;
                        }
                        case "o":
                        case "g":
                        {
                            if (!string.IsNullOrWhiteSpace(rest))
                            {
                                current = GetOrCreateBuilder(rest);
                            }
                            break;
                        }
                        case "usemtl":
                        {
                            currentMat = string.IsNullOrWhiteSpace(rest) ? "Default" : rest;
                            if (!scene.Materials.ContainsKey(currentMat))
                            {
                                scene.Materials[currentMat] = new ParsedMaterialData { Name = currentMat };
                            }
                            break;
                        }
                        case "mtllib":
                        {
                            if (!string.IsNullOrWhiteSpace(rest))
                            {
                                LoadMtlFile(dir, rest, scene);
                            }
                            break;
                        }
                        case "f":
                        {
                            if (current == null) current = GetOrCreateBuilder(defaultName);
                            ParseFace(rest, rawPos, rawUv, rawNorm, current, currentMat, faceCornerBuffer);
                            break;
                        }
                    }
                }
            }

            // Fallback: if no mtllib loaded, check for same-named .mtl
            if (scene.Materials.Count <= 1)
            {
                string guessMtl = Path.ChangeExtension(objPath, ".mtl");
                if (File.Exists(guessMtl))
                {
                    LoadMtlDirect(guessMtl, scene);
                }
            }

            foreach (var b in builders)
            {
                if (b.Verts.Count == 0 || b.SubMeshes.Count == 0) continue;

                var node = new ParsedMeshNode
                {
                    Name = b.Name,
                    Vertices = b.Verts.ToArray(),
                    Normals = b.HasNormals ? b.Norms.ToArray() : Array.Empty<Vector3>(),
                    UVs = b.HasUVs ? b.UVs.ToArray() : Array.Empty<Vector2>(),
                    VerticesInRootSpace = true,
                    LocalToRoot = Matrix4x4.identity
                };

                foreach (var kv in b.SubMeshes)
                {
                    if (kv.Value.Count >= 3)
                    {
                        node.SubMeshes.Add(new ParsedSubMesh
                        {
                            MaterialName = kv.Key,
                            Triangles = kv.Value
                        });
                    }
                }

                if (node.SubMeshes.Count > 0)
                {
                    scene.Nodes.Add(node);
                }
            }

            return scene;
        }

        private static void ParseFace(
            string rest,
            List<Vector3> rawPos,
            List<Vector2> rawUv,
            List<Vector3> rawNorm,
            ObjectBuilder b,
            string matName,
            List<int> corners)
        {
            corners.Clear();
            string[] tokens = rest.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 3) return;

            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                int vi = 0, vti = 0, vni = 0;

                int s1 = tok.IndexOf('/');
                if (s1 < 0)
                {
                    int.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out vi);
                }
                else
                {
                    int.TryParse(tok.Substring(0, s1), NumberStyles.Integer, CultureInfo.InvariantCulture, out vi);
                    int s2 = tok.IndexOf('/', s1 + 1);
                    if (s2 < 0)
                    {
                        int.TryParse(tok.Substring(s1 + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out vti);
                    }
                    else
                    {
                        if (s2 > s1 + 1)
                            int.TryParse(tok.Substring(s1 + 1, s2 - s1 - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out vti);
                        if (s2 + 1 < tok.Length)
                            int.TryParse(tok.Substring(s2 + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out vni);
                    }
                }

                int pIdx = ResolveIndex(vi, rawPos.Count);
                if (pIdx < 0) continue;

                int uvIdx = ResolveIndex(vti, rawUv.Count);
                int nIdx = ResolveIndex(vni, rawNorm.Count);

                var key = new VertexKey { V = pIdx, Vt = uvIdx, Vn = nIdx };
                if (!b.Lookup.TryGetValue(key, out int outIdx))
                {
                    outIdx = b.Verts.Count;
                    b.Lookup[key] = outIdx;
                    b.Verts.Add(rawPos[pIdx]);
                    if (uvIdx >= 0)
                    {
                        b.UVs.Add(rawUv[uvIdx]);
                        b.HasUVs = true;
                    }
                    else
                    {
                        b.UVs.Add(Vector2.zero);
                    }
                    if (nIdx >= 0)
                    {
                        b.Norms.Add(rawNorm[nIdx]);
                        b.HasNormals = true;
                    }
                    else
                    {
                        b.Norms.Add(Vector3.up);
                    }
                }

                corners.Add(outIdx);
            }

            if (corners.Count < 3) return;

            if (!b.SubMeshes.TryGetValue(matName, out var tris))
            {
                tris = new List<int>(256);
                b.SubMeshes[matName] = tris;
            }

            // Flip winding order (0, i+1, i) because we mirrored X from right-handed to left-handed
            int c0 = corners[0];
            for (int i = 1; i < corners.Count - 1; i++)
            {
                tris.Add(c0);
                tris.Add(corners[i + 1]);
                tris.Add(corners[i]);
            }
        }

        private static void LoadMtlFile(string dir, string mtllibRaw, ParsedModelScene scene)
        {
            string decoded = Uri.UnescapeDataString(mtllibRaw.Trim());
            string candidate = Path.Combine(dir, decoded);
            if (!File.Exists(candidate))
            {
                candidate = Path.Combine(dir, mtllibRaw.Trim());
            }
            if (File.Exists(candidate))
            {
                LoadMtlDirect(candidate, scene);
            }
        }

        private static void LoadMtlDirect(string mtlPath, ParsedModelScene scene)
        {
            ParsedMaterialData current = null;
            using var reader = new StreamReader(mtlPath);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                int sp = FindWhitespace(line, 0);
                string cmd = sp < 0 ? line : line.Substring(0, sp);
                string rest = sp < 0 ? "" : line.Substring(sp).Trim();

                switch (cmd.ToLowerInvariant())
                {
                    case "newmtl":
                        if (!scene.Materials.TryGetValue(rest, out current))
                        {
                            current = new ParsedMaterialData { Name = rest };
                            scene.Materials[rest] = current;
                        }
                        break;
                    case "kd":
                        if (current != null && TryParseVec3(rest, out var kd))
                            current.BaseColor = new Color(Mathf.Clamp01(kd.x), Mathf.Clamp01(kd.y), Mathf.Clamp01(kd.z), current.BaseColor.a);
                        break;
                    case "d":
                        if (current != null && TryParseFloat(rest, out float alpha))
                        {
                            current.BaseColor.a = Mathf.Clamp01(alpha);
                            if (alpha < 0.99f) current.IsTransparent = true;
                        }
                        break;
                    case "pm":
                        if (current != null && TryParseFloat(rest, out float pm))
                            current.Metallic = Mathf.Clamp01(pm);
                        break;
                    case "pr":
                        if (current != null && TryParseFloat(rest, out float pr))
                            current.Roughness = Mathf.Clamp01(pr);
                        break;
                    case "map_kd":
                        if (current != null) current.DiffuseTextureHint = ExtractMapFilename(rest);
                        break;
                    case "map_bump":
                    case "bump":
                    case "norm":
                        if (current != null) current.NormalTextureHint = ExtractMapFilename(rest);
                        break;
                    case "map_pm":
                    case "map_refl":
                        if (current != null) current.MetallicTextureHint = ExtractMapFilename(rest);
                        break;
                    case "map_pr":
                    case "map_ns":
                        if (current != null) current.RoughnessTextureHint = ExtractMapFilename(rest);
                        break;
                    case "map_ke":
                        if (current != null) current.EmissionTextureHint = ExtractMapFilename(rest);
                        break;
                    case "map_d":
                        if (current != null)
                        {
                            current.OpacityTextureHint = ExtractMapFilename(rest);
                            current.IsTransparent = true;
                        }
                        break;
                }
            }
        }

        private static string ExtractMapFilename(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            // Skip MTL flags like -bm 1.0 or -s 1 1 1
            string[] parts = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                if (!parts[i].StartsWith("-"))
                    return Uri.UnescapeDataString(parts[i]);
            }
            return Uri.UnescapeDataString(raw);
        }

        private static int ResolveIndex(int idx, int count)
        {
            if (idx == 0) return -1;
            int r = idx > 0 ? idx - 1 : count + idx;
            return (r >= 0 && r < count) ? r : -1;
        }

        private static int FindWhitespace(string s, int start)
        {
            for (int i = start; i < s.Length; i++)
            {
                if (char.IsWhiteSpace(s[i])) return i;
            }
            return -1;
        }

        private static bool TryParseFloat(string s, out float value)
        {
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseVec2(string s, out Vector2 v)
        {
            string[] p = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 2 && TryParseFloat(p[0], out float x) && TryParseFloat(p[1], out float y))
            {
                v = new Vector2(x, y);
                return true;
            }
            v = Vector2.zero;
            return false;
        }

        private static bool TryParseVec3(string s, out Vector3 v)
        {
            string[] p = s.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 3 && TryParseFloat(p[0], out float x) && TryParseFloat(p[1], out float y) && TryParseFloat(p[2], out float z))
            {
                v = new Vector3(x, y, z);
                return true;
            }
            v = Vector3.zero;
            return false;
        }
    }
}
