using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_PrefabLoader.Loaders
{
    /// <summary>
    /// Format-agnostic material description extracted from OBJ/MTL, FBX, or BLEND files.
    /// </summary>
    public sealed class ParsedMaterialData
    {
        public string Name = "Default";
        public Color BaseColor = Color.white;
        public float Metallic = 0f;
        public float Roughness = 0.65f;
        public bool IsTransparent;
        public string DiffuseTextureHint;
        public string NormalTextureHint;
        public string MetallicTextureHint;
        public string RoughnessTextureHint;
        public string AoTextureHint;
        public string EmissionTextureHint;
        public string OpacityTextureHint;
    }

    /// <summary>
    /// Format-agnostic submesh (indices + material name).
    /// </summary>
    public sealed class ParsedSubMesh
    {
        public string MaterialName = "Default";
        public List<int> Triangles = new List<int>();
    }

    /// <summary>
    /// Format-agnostic single mesh object in Unity coordinates (Y-up, left-handed, meters).
    /// </summary>
    public sealed class ParsedMeshNode
    {
        public string Name = "Mesh";
        public Vector3[] Vertices = Array.Empty<Vector3>();
        public Vector3[] Normals = Array.Empty<Vector3>();
        public Vector2[] UVs = Array.Empty<Vector2>();
        public List<ParsedSubMesh> SubMeshes = new List<ParsedSubMesh>();

        /// <summary>
        /// World-space transform matrix baked into vertices already when true;
        /// otherwise LocalToRoot is applied when building the GameObject.
        /// </summary>
        public Matrix4x4 LocalToRoot = Matrix4x4.identity;
        public bool VerticesInRootSpace = true;

        public Bounds ComputeBounds()
        {
            if (Vertices == null || Vertices.Length == 0)
                return new Bounds(Vector3.zero, Vector3.zero);

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int i = 0; i < Vertices.Length; i++)
            {
                Vector3 p = VerticesInRootSpace ? Vertices[i] : LocalToRoot.MultiplyPoint3x4(Vertices[i]);
                if (p.x < min.x) min.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x;
                if (p.y > max.y) max.y = p.y;
                if (p.z > max.z) max.z = p.z;
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }
    }

    /// <summary>
    /// Complete parsed 3D scene loaded from a .obj, .fbx, or .blend file.
    /// </summary>
    public sealed class ParsedModelScene
    {
        public string SourcePath;
        public string SourceFormat; // "OBJ", "FBX", "BLEND"
        public string PackFolder;
        public List<ParsedMeshNode> Nodes = new List<ParsedMeshNode>();
        public Dictionary<string, ParsedMaterialData> Materials = new Dictionary<string, ParsedMaterialData>(StringComparer.OrdinalIgnoreCase);
    }
}
