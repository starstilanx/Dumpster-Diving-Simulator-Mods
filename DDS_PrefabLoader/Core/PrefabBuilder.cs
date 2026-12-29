using System;
using System.Collections.Generic;
using System.Reflection;
using DDS_PrefabLoader.Catalog;
using DDS_PrefabLoader.Loaders;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace DDS_PrefabLoader.Core
{
    /// <summary>
    /// Converts parsed 3D mesh nodes + a ModelDefinition into a fully configured, inactive Unity
    /// prefab template (GarbageItem or HeavyItem + optional CollectionItem) ready for DDS systems.
    /// </summary>
    public static class PrefabBuilder
    {
        private static readonly FieldInfo _heavyDisplayName = AccessTools.Field(typeof(HeavyItem), "displayName");
        private static readonly FieldInfo _heavyMass = AccessTools.Field(typeof(HeavyItem), "mass");
        private static readonly FieldInfo _heavyValue = AccessTools.Field(typeof(HeavyItem), "value");
        private static readonly FieldInfo _heavyDekor = AccessTools.Field(typeof(HeavyItem), "dekor");
        private static readonly FieldInfo _heavyAutoComp = AccessTools.Field(typeof(HeavyItem), "autoComposition");
        private static readonly FieldInfo _heavyComp = AccessTools.Field(typeof(HeavyItem), "composition");

        public static GameObject BuildPrefabTemplate(
            Transform templateContainer,
            ParsedModelScene scene,
            List<ParsedMeshNode> memberNodes,
            ModelDefinition def,
            out Vector3 sortedDimensionsMeters)
        {
            sortedDimensionsMeters = Vector3.one * 0.25f;
            if (memberNodes == null || memberNodes.Count == 0) return null;

            Quaternion extraRot = Quaternion.Euler(def.RotationOffsetEuler);

            // 1. Compute combined raw bounds after extraRot
            Vector3 rawMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 rawMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            int totalVerts = 0;

            foreach (var node in memberNodes)
            {
                if (node.Vertices == null) continue;
                for (int i = 0; i < node.Vertices.Length; i++)
                {
                    Vector3 p = node.VerticesInRootSpace ? node.Vertices[i] : node.LocalToRoot.MultiplyPoint3x4(node.Vertices[i]);
                    p = extraRot * p;
                    if (p.x < rawMin.x) rawMin.x = p.x;
                    if (p.y < rawMin.y) rawMin.y = p.y;
                    if (p.z < rawMin.z) rawMin.z = p.z;
                    if (p.x > rawMax.x) rawMax.x = p.x;
                    if (p.y > rawMax.y) rawMax.y = p.y;
                    if (p.z > rawMax.z) rawMax.z = p.z;
                    totalVerts++;
                }
            }

            if (totalVerts < 3) return null;

            Vector3 rawSize = rawMax - rawMin;
            float maxExtent = Mathf.Max(rawSize.x, Mathf.Max(rawSize.y, rawSize.z));
            if (maxExtent < 1e-5f) return null;

            // 2. Compute scale factor
            float scale = def.ScaleMultiplier > 0f ? def.ScaleMultiplier : 1f;
            if (def.TargetMaxSizeMeters > 0.005f)
            {
                scale = def.TargetMaxSizeMeters / maxExtent;
            }
            else
            {
                // Auto-sanitize absurd scales (e.g. cm or mm exported raw)
                if (maxExtent > 10f) scale *= (def.Kind == PrefabKind.HeavyItem ? 1.1f : 0.32f) / maxExtent;
                else if (maxExtent < 0.02f) scale *= 0.20f / maxExtent;
            }

            // Pivot: HeavyItems sit on bottom-center (Y=0 at ground); GarbageItems center on geometric center
            Vector3 pivot = def.Kind == PrefabKind.HeavyItem
                ? new Vector3((rawMin.x + rawMax.x) * 0.5f, rawMin.y, (rawMin.z + rawMax.z) * 0.5f)
                : (rawMin + rawMax) * 0.5f;

            Vector3 finalSize = rawSize * scale;
            float[] dims = { finalSize.x, finalSize.y, finalSize.z };
            Array.Sort(dims);
            sortedDimensionsMeters = new Vector3(dims[0], dims[1], dims[2]);

            // 3. Create inactive template GameObject
            var rootGo = new GameObject(def.Id);
            rootGo.SetActive(false);
            if (templateContainer != null)
                rootGo.transform.SetParent(templateContainer, false);

            // Build one child visual mesh per ParsedMeshNode (keeps clean submeshes & materials)
            for (int n = 0; n < memberNodes.Count; n++)
            {
                var pNode = memberNodes[n];
                var mesh = BuildUnityMesh(pNode, extraRot, pivot, scale, out Material[] mats, scene);
                if (mesh == null) continue;

                GameObject targetGo;
                if (memberNodes.Count == 1)
                {
                    targetGo = rootGo;
                }
                else
                {
                    targetGo = new GameObject(string.IsNullOrWhiteSpace(pNode.Name) ? $"Part_{n}" : pNode.Name);
                    targetGo.transform.SetParent(rootGo.transform, false);
                }

                var mf = targetGo.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                var mr = targetGo.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }

            // 4. Add tight BoxCollider matching normalized bounds
            var box = rootGo.AddComponent<BoxCollider>();
            box.size = new Vector3(
                Mathf.Max(0.025f, finalSize.x),
                Mathf.Max(0.025f, finalSize.y),
                Mathf.Max(0.025f, finalSize.z));
            box.center = def.Kind == PrefabKind.HeavyItem
                ? new Vector3(0f, finalSize.y * 0.5f, 0f)
                : Vector3.zero;

            // 5. Add Rigidbody & DDS item component
            var rb = rootGo.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.15f, def.MassKg);

            var compList = BuildMaterialParts(def);

            if (def.Kind == PrefabKind.HeavyItem)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                var cargo = rootGo.AddComponent<VehicleCargo>();
                var heavy = rootGo.AddComponent<HeavyItem>();
                _heavyDisplayName?.SetValue(heavy, def.DisplayName);
                _heavyMass?.SetValue(heavy, Mathf.Max(0.5f, def.MassKg));
                _heavyValue?.SetValue(heavy, Mathf.Max(1, def.BaseValue));
                _heavyDekor?.SetValue(heavy, false);
                _heavyAutoComp?.SetValue(heavy, false);
                _heavyComp?.SetValue(heavy, compList);

                if (def.CollectionStars > 0)
                {
                    var colItem = rootGo.AddComponent<CollectionItem>();
                    colItem.stars = Mathf.Clamp(def.CollectionStars, 1, 5);
                    colItem.hiddenValue = Mathf.Max(def.BaseValue, def.CollectionHiddenValue);
                    colItem.lore = def.CollectionLore ?? "";
                }
            }
            else
            {
                rb.isKinematic = true;
                rb.useGravity = true;

                var gi = rootGo.AddComponent<GarbageItem>();
                gi.displayName = def.DisplayName;
                gi.baseValue = Mathf.Max(1, def.BaseValue);
                gi.rarity = def.Rarity;
                gi.isTrash = false;
                gi.fixedValue = false;
                gi.autoComposition = false;
                gi.composition = compList;
                gi.despawnSeconds = 90f;
                gi.carryOffset = new Vector3(0.28f, -0.30f, 0.65f);
            }

            return rootGo;
        }

        private static Mesh BuildUnityMesh(
            ParsedMeshNode node,
            Quaternion extraRot,
            Vector3 pivot,
            float scale,
            out Material[] materials,
            ParsedModelScene scene)
        {
            materials = Array.Empty<Material>();
            if (node.Vertices == null || node.Vertices.Length < 3 || node.SubMeshes.Count == 0)
                return null;

            int vCount = node.Vertices.Length;
            var verts = new Vector3[vCount];
            for (int i = 0; i < vCount; i++)
            {
                Vector3 p = node.VerticesInRootSpace ? node.Vertices[i] : node.LocalToRoot.MultiplyPoint3x4(node.Vertices[i]);
                p = extraRot * p;
                verts[i] = (p - pivot) * scale;
            }

            var mesh = new Mesh();
            mesh.name = "Mesh_" + node.Name;
            if (vCount > 65000)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.vertices = verts;

            bool hasNormals = node.Normals != null && node.Normals.Length == vCount;
            if (hasNormals)
            {
                var norms = new Vector3[vCount];
                for (int i = 0; i < vCount; i++)
                {
                    Vector3 nr = extraRot * node.Normals[i];
                    norms[i] = nr.sqrMagnitude > 1e-8f ? nr.normalized : Vector3.up;
                }
                mesh.normals = norms;
            }

            if (node.UVs != null && node.UVs.Length == vCount)
            {
                mesh.uv = node.UVs;
            }

            mesh.subMeshCount = node.SubMeshes.Count;
            materials = new Material[node.SubMeshes.Count];

            for (int s = 0; s < node.SubMeshes.Count; s++)
            {
                var sub = node.SubMeshes[s];
                mesh.SetTriangles(sub.Triangles, s, calculateBounds: false);

                scene.Materials.TryGetValue(sub.MaterialName, out var matData);
                materials[s] = MaterialResolver.ResolveMaterial(scene.PackFolder, matData, sub.MaterialName);
            }

            if (!hasNormals)
                mesh.RecalculateNormals();

            mesh.RecalculateBounds();
            if (node.UVs != null && node.UVs.Length == vCount)
                mesh.RecalculateTangents();

            return mesh;
        }

        private static List<MaterialPart> BuildMaterialParts(ModelDefinition def)
        {
            var list = new List<MaterialPart>();
            if (def.ScrapComposition != null && def.ScrapComposition.Count > 0)
            {
                foreach (var kv in def.ScrapComposition)
                {
                    if (kv.Percent > 0f)
                        list.Add(new MaterialPart(kv.Material, kv.Percent));
                }
            }

            if (list.Count == 0)
            {
                list.Add(new MaterialPart(ScrapMaterial.Karisik, 100f));
            }
            return list;
        }
    }
}
