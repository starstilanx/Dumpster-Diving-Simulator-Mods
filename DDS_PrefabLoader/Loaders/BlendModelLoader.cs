using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DDS_PrefabLoader.Loaders
{
    /// <summary>
    /// Runtime .BLEND loader with a dual pipeline:
    /// 1) Automatic Blender CLI bridge + persistent disk cache (supports Blender 2.8-5.x including
    ///    zstd-compressed files, modifiers, multi-material slots, and packed textures).
    /// 2) Pure C# SDNA fallback parser for uncompressed & gzip-compressed .blend files when Blender
    ///    is not installed on the machine.
    /// </summary>
    public static class BlendModelLoader
    {
        private const string ExportScript = @"
import bpy, os, sys
argv = sys.argv[sys.argv.index('--') + 1:]
blend_path, out_obj, tex_dir = argv[0], argv[1], argv[2]
bpy.ops.wm.open_mainfile(filepath=blend_path)
os.makedirs(tex_dir, exist_ok=True)
for img in bpy.data.images:
    try:
        if img.type == 'IMAGE' and (img.packed_file is not None or img.filepath.lower().endswith(('.tga', '.tif', '.tiff'))):
            base = os.path.splitext(os.path.basename(img.filepath or img.name))[0] or img.name
            out_png = os.path.join(tex_dir, base + '.png')
            img.filepath_raw = out_png
            img.file_format = 'PNG'
            img.save()
            img.filepath = out_png
    except Exception:
        pass
if hasattr(bpy.ops.wm, 'obj_export'):
    bpy.ops.wm.obj_export(
        filepath=out_obj,
        export_uv=True,
        export_normals=True,
        export_materials=True,
        apply_modifiers=True,
        forward_axis='NEGATIVE_Z',
        up_axis='Y'
    )
else:
    bpy.ops.export_scene.obj(
        filepath=out_obj,
        use_normals=True,
        use_uvs=True,
        use_materials=True,
        use_mesh_modifiers=True,
        axis_forward='-Z',
        axis_up='Y'
    )
";

        public static ParsedModelScene Load(string blendPath, string packFolder, string cacheRoot, string configuredBlenderPath = "")
        {
            // Strategy 1: If Blender is available (or already cached), use cached OBJ conversion for 100% fidelity
            string hash = ComputeFileStampHash(blendPath);
            string cacheDir = Path.Combine(cacheRoot, hash);
            string cachedObj = Path.Combine(cacheDir, Path.GetFileNameWithoutExtension(blendPath) + ".obj");

            if (!File.Exists(cachedObj))
            {
                string blenderExe = ResolveBlenderExecutable(configuredBlenderPath);
                if (!string.IsNullOrEmpty(blenderExe))
                {
                    TryConvertWithBlender(blenderExe, blendPath, cacheDir, cachedObj);
                }
            }

            if (File.Exists(cachedObj))
            {
                var scene = ObjModelLoader.Load(cachedObj, packFolder);
                scene.SourcePath = blendPath;
                scene.SourceFormat = "BLEND";
                return scene;
            }

            // Strategy 2: Pure C# SDNA fallback for uncompressed / gzip .blend files
            return ParseBlendPureCSharp(blendPath, packFolder);
        }

        public static string ResolveBlenderExecutable(string configuredPath)
        {
            if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
                return configuredPath;

            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string bfDir = Path.Combine(programFiles, "Blender Foundation");
            if (Directory.Exists(bfDir))
            {
                string[] dirs = Directory.GetDirectories(bfDir, "Blender*");
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                for (int i = dirs.Length - 1; i >= 0; i--)
                {
                    string exe = Path.Combine(dirs[i], "blender.exe");
                    if (File.Exists(exe)) return exe;
                }
            }

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                string exe = Path.Combine(dir.Trim(), "blender.exe");
                if (File.Exists(exe)) return exe;
            }

            return null;
        }

        private static bool TryConvertWithBlender(string blenderExe, string blendPath, string cacheDir, string outObjPath)
        {
            try
            {
                Directory.CreateDirectory(cacheDir);
                string scriptPath = Path.Combine(cacheDir, "_export.py");
                string texDir = Path.Combine(cacheDir, "textures");
                File.WriteAllText(scriptPath, ExportScript, Encoding.UTF8);

                var psi = new ProcessStartInfo
                {
                    FileName = blenderExe,
                    Arguments = $"--background --factory-startup --python \"{scriptPath}\" -- \"{blendPath}\" \"{outObjPath}\" \"{texDir}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var proc = Process.Start(psi);
                if (proc == null) return false;
                if (!proc.WaitForExit(60000))
                {
                    try { proc.Kill(); } catch { }
                    return false;
                }

                return File.Exists(outObjPath);
            }
            catch (Exception ex)
            {
                PrefabLoaderPlugin.Log?.LogWarning($"[BlendModelLoader] Blender CLI export failed for '{blendPath}': {ex.Message}");
                return false;
            }
        }

        private static string ComputeFileStampHash(string filePath)
        {
            var fi = new FileInfo(filePath);
            string key = $"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
            using var sha = SHA256.Create();
            byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
            var sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        // ==================== Pure C# SDNA .blend Parser (Fallback) ====================

        private sealed class BlendBlock
        {
            public string Code;
            public int Size;
            public ulong OldAddress;
            public int SdnaIndex;
            public int Count;
            public int DataOffset;
        }

        private sealed class DnaField
        {
            public string TypeName;
            public string FieldName;
            public int Offset;
            public int Size;
        }

        private sealed class DnaStruct
        {
            public string Name;
            public int Size;
            public readonly Dictionary<string, DnaField> Fields = new Dictionary<string, DnaField>(StringComparer.Ordinal);
        }

        private static ParsedModelScene ParseBlendPureCSharp(string blendPath, string packFolder)
        {
            var scene = new ParsedModelScene
            {
                SourcePath = blendPath,
                SourceFormat = "BLEND",
                PackFolder = packFolder
            };

            byte[] raw = File.ReadAllBytes(blendPath);
            if (raw.Length < 12) return scene;

            // Handle gzip-compressed .blend
            if (raw[0] == 0x1F && raw[1] == 0x8B)
            {
                using var ms = new MemoryStream(raw);
                using var gz = new GZipStream(ms, CompressionMode.Decompress);
                using var outMs = new MemoryStream();
                gz.CopyTo(outMs);
                raw = outMs.ToArray();
            }

            // Zstd magic: 0x28 0xB5 0x2F 0xFD -> requires Blender CLI
            if (raw.Length >= 4 && raw[0] == 0x28 && raw[1] == 0xB5 && raw[2] == 0x2F && raw[3] == 0xFD)
            {
                PrefabLoaderPlugin.Log?.LogWarning($"[BlendModelLoader] '{Path.GetFileName(blendPath)}' uses Zstandard compression. Install Blender or set BlenderExecutablePath in config to auto-load it.");
                return scene;
            }

            if (raw.Length < 12 || Encoding.ASCII.GetString(raw, 0, 7) != "BLENDER")
                return scene;

            int ptrSize = raw[7] == '-' ? 8 : 4;
            bool bigEndian = raw[8] == 'V';
            if (bigEndian) return scene; // Little-endian x86/x64 standard

            // Scan blocks
            var blocks = new List<BlendBlock>();
            var blockByAddr = new Dictionary<ulong, BlendBlock>();
            BlendBlock dnaBlock = null;

            int pos = 12;
            int hdrSize = 4 + 4 + ptrSize + 4 + 4;
            while (pos + hdrSize <= raw.Length)
            {
                string code = Encoding.ASCII.GetString(raw, pos, 4).TrimEnd('\0');
                int size = BitConverter.ToInt32(raw, pos + 4);
                ulong addr = ptrSize == 8 ? BitConverter.ToUInt64(raw, pos + 8) : BitConverter.ToUInt32(raw, pos + 8);
                int sdnaIdx = BitConverter.ToInt32(raw, pos + 8 + ptrSize);
                int count = BitConverter.ToInt32(raw, pos + 12 + ptrSize);
                int dataOff = pos + hdrSize;

                if (code == "ENDB") break;
                if (size < 0 || dataOff + size > raw.Length) break;

                var blk = new BlendBlock
                {
                    Code = code,
                    Size = size,
                    OldAddress = addr,
                    SdnaIndex = sdnaIdx,
                    Count = count,
                    DataOffset = dataOff
                };
                blocks.Add(blk);
                if (addr != 0) blockByAddr[addr] = blk;
                if (code == "DNA1") dnaBlock = blk;

                pos = dataOff + size;
            }

            if (dnaBlock == null) return scene;
            var structs = ParseSdna(raw, dnaBlock.DataOffset, dnaBlock.Size, ptrSize);
            if (structs.Count == 0) return scene;

            // Read Mesh ('ME') blocks (supports classic MVert/MPoly/MLoop layout)
            foreach (var blk in blocks)
            {
                if (blk.Code != "ME") continue;
                if (blk.SdnaIndex < 0 || blk.SdnaIndex >= structs.Count) continue;

                var meshStruct = structs[blk.SdnaIndex];
                string meshName = ReadCString(raw, blk.DataOffset + 2 * ptrSize + 2, 64);
                if (string.IsNullOrWhiteSpace(meshName)) meshName = "BlendMesh_" + blk.OldAddress.ToString("x");
                if (meshName.StartsWith("ME")) meshName = meshName.Substring(2);

                ulong mvertPtr = ReadFieldPtr(raw, blk.DataOffset, meshStruct, "*mvert", ptrSize);
                ulong mpolyPtr = ReadFieldPtr(raw, blk.DataOffset, meshStruct, "*mpoly", ptrSize);
                ulong mloopPtr = ReadFieldPtr(raw, blk.DataOffset, meshStruct, "*mloop", ptrSize);
                int totVert = ReadFieldInt(raw, blk.DataOffset, meshStruct, "totvert");
                int totPoly = ReadFieldInt(raw, blk.DataOffset, meshStruct, "totpoly");

                if (mvertPtr == 0 || mpolyPtr == 0 || mloopPtr == 0 || totVert < 3 || totPoly < 1)
                    continue;
                if (!blockByAddr.TryGetValue(mvertPtr, out var vertBlk) ||
                    !blockByAddr.TryGetValue(mpolyPtr, out var polyBlk) ||
                    !blockByAddr.TryGetValue(mloopPtr, out var loopBlk))
                    continue;

                var mvertStruct = structs[vertBlk.SdnaIndex];
                var mpolyStruct = structs[polyBlk.SdnaIndex];
                var mloopStruct = structs[loopBlk.SdnaIndex];

                if (!mvertStruct.Fields.TryGetValue("co", out var coField) ||
                    !mpolyStruct.Fields.TryGetValue("loopstart", out var lsField) ||
                    !mpolyStruct.Fields.TryGetValue("totloop", out var tlField) ||
                    !mloopStruct.Fields.TryGetValue("v", out var lvField))
                    continue;

                var verts = new Vector3[totVert];
                for (int i = 0; i < totVert; i++)
                {
                    int off = vertBlk.DataOffset + i * mvertStruct.Size + coField.Offset;
                    if (off + 12 > raw.Length) break;
                    float x = BitConverter.ToSingle(raw, off);
                    float y = BitConverter.ToSingle(raw, off + 4);
                    float z = BitConverter.ToSingle(raw, off + 8);
                    // Blender Z-up right-handed -> Unity Y-up left-handed
                    verts[i] = new Vector3(x, z, y);
                }

                var tris = new List<int>(totPoly * 6);
                for (int i = 0; i < totPoly; i++)
                {
                    int pOff = polyBlk.DataOffset + i * mpolyStruct.Size;
                    if (pOff + mpolyStruct.Size > raw.Length) break;
                    int loopStart = BitConverter.ToInt32(raw, pOff + lsField.Offset);
                    int totLoop = BitConverter.ToInt32(raw, pOff + tlField.Offset);
                    if (totLoop < 3) continue;

                    int v0 = BitConverter.ToInt32(raw, loopBlk.DataOffset + loopStart * mloopStruct.Size + lvField.Offset);
                    for (int k = 1; k < totLoop - 1; k++)
                    {
                        int v1 = BitConverter.ToInt32(raw, loopBlk.DataOffset + (loopStart + k) * mloopStruct.Size + lvField.Offset);
                        int v2 = BitConverter.ToInt32(raw, loopBlk.DataOffset + (loopStart + k + 1) * mloopStruct.Size + lvField.Offset);
                        if (v0 >= 0 && v0 < totVert && v1 >= 0 && v1 < totVert && v2 >= 0 && v2 < totVert)
                        {
                            tris.Add(v0);
                            tris.Add(v2);
                            tris.Add(v1);
                        }
                    }
                }

                if (tris.Count >= 3)
                {
                    var node = new ParsedMeshNode
                    {
                        Name = meshName,
                        Vertices = verts,
                        Normals = Array.Empty<Vector3>(),
                        UVs = Array.Empty<Vector2>(),
                        VerticesInRootSpace = true,
                        LocalToRoot = Matrix4x4.identity
                    };
                    node.SubMeshes.Add(new ParsedSubMesh { MaterialName = meshName, Triangles = tris });
                    scene.Nodes.Add(node);
                    if (!scene.Materials.ContainsKey(meshName))
                        scene.Materials[meshName] = new ParsedMaterialData { Name = meshName };
                }
            }

            return scene;
        }

        private static List<DnaStruct> ParseSdna(byte[] raw, int start, int length, int ptrSize)
        {
            var result = new List<DnaStruct>();
            int pos = start;
            int end = start + length;

            string ReadTag()
            {
                string t = Encoding.ASCII.GetString(raw, pos, 4);
                pos += 4;
                return t;
            }
            void Align4() { pos = (pos + 3) & ~3; }

            if (pos + 8 > end || ReadTag() != "SDNA") return result;

            var names = new List<string>();
            var types = new List<string>();
            var typeLens = new List<int>();

            if (ReadTag() != "NAME") return result;
            int nameCount = BitConverter.ToInt32(raw, pos); pos += 4;
            for (int i = 0; i < nameCount; i++)
            {
                int s = pos;
                while (pos < end && raw[pos] != 0) pos++;
                names.Add(Encoding.ASCII.GetString(raw, s, pos - s));
                pos++;
            }
            Align4();

            if (ReadTag() != "TYPE") return result;
            int typeCount = BitConverter.ToInt32(raw, pos); pos += 4;
            for (int i = 0; i < typeCount; i++)
            {
                int s = pos;
                while (pos < end && raw[pos] != 0) pos++;
                types.Add(Encoding.ASCII.GetString(raw, s, pos - s));
                pos++;
            }
            Align4();

            if (ReadTag() != "TLEN") return result;
            for (int i = 0; i < typeCount; i++)
            {
                typeLens.Add(BitConverter.ToInt16(raw, pos));
                pos += 2;
            }
            Align4();

            if (ReadTag() != "STRC") return result;
            int structCount = BitConverter.ToInt32(raw, pos); pos += 4;
            for (int i = 0; i < structCount; i++)
            {
                int sTypeIdx = BitConverter.ToInt16(raw, pos); pos += 2;
                int fieldCount = BitConverter.ToInt16(raw, pos); pos += 2;

                var st = new DnaStruct { Name = types[sTypeIdx] };
                int offset = 0;
                for (int f = 0; f < fieldCount; f++)
                {
                    int fTypeIdx = BitConverter.ToInt16(raw, pos); pos += 2;
                    int fNameIdx = BitConverter.ToInt16(raw, pos); pos += 2;
                    string fname = names[fNameIdx];
                    string tname = types[fTypeIdx];

                    int elemSize = fname.StartsWith("*") || fname.Contains("(*") ? ptrSize : typeLens[fTypeIdx];
                    int arrayMult = ParseArrayMultiplier(fname);
                    int fieldSize = elemSize * arrayMult;

                    string cleanKey = StripArrayBrackets(fname);
                    st.Fields[cleanKey] = new DnaField
                    {
                        TypeName = tname,
                        FieldName = fname,
                        Offset = offset,
                        Size = fieldSize
                    };
                    offset += fieldSize;
                }
                st.Size = offset;
                result.Add(st);
            }

            return result;
        }

        private static int ParseArrayMultiplier(string fname)
        {
            int mult = 1;
            int idx = 0;
            while ((idx = fname.IndexOf('[', idx)) >= 0)
            {
                int close = fname.IndexOf(']', idx);
                if (close < 0) break;
                if (int.TryParse(fname.Substring(idx + 1, close - idx - 1), out int n) && n > 0)
                    mult *= n;
                idx = close + 1;
            }
            return mult;
        }

        private static string StripArrayBrackets(string fname)
        {
            int idx = fname.IndexOf('[');
            return idx >= 0 ? fname.Substring(0, idx) : fname;
        }

        private static ulong ReadFieldPtr(byte[] raw, int baseOff, DnaStruct st, string key, int ptrSize)
        {
            if (!st.Fields.TryGetValue(key, out var f)) return 0;
            int off = baseOff + f.Offset;
            if (off + ptrSize > raw.Length) return 0;
            return ptrSize == 8 ? BitConverter.ToUInt64(raw, off) : BitConverter.ToUInt32(raw, off);
        }

        private static int ReadFieldInt(byte[] raw, int baseOff, DnaStruct st, string key)
        {
            if (!st.Fields.TryGetValue(key, out var f)) return 0;
            int off = baseOff + f.Offset;
            if (off + 4 > raw.Length) return 0;
            return BitConverter.ToInt32(raw, off);
        }

        private static string ReadCString(byte[] raw, int offset, int maxLen)
        {
            if (offset < 0 || offset >= raw.Length) return "";
            int end = Math.Min(raw.Length, offset + maxLen);
            int cur = offset;
            while (cur < end && raw[cur] != 0) cur++;
            return Encoding.ASCII.GetString(raw, offset, cur - offset);
        }
    }
}
