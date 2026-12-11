using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Shared helpers for the art builders that cut renderer counts (mobile phase 1): animated parts drawn by one
/// <see cref="MergedPartsMesh"/>, and static parts baked into one mesh asset. Mesh assets keep their GUIDs on re-run.
/// </summary>
public static class MergedPartsBuild
{
    /// <summary>Removes the part's renderer but keeps its MeshFilter (the merged mesh reads it).</summary>
    public static void StripRenderer(Transform part)
    {
        var renderer = part.GetComponent<MeshRenderer>();
        if (renderer != null)
        {
            Object.DestroyImmediate(renderer, true);
        }
    }

    /// <summary>
    /// Makes <paramref name="host"/> draw <paramref name="parts"/> with one renderer: strips the parts' renderers,
    /// wires MergedPartsMesh and stores the current pose as the edit-mode mesh at <paramref name="assetPath"/>.
    /// </summary>
    public static MeshRenderer ConfigureMerged(Transform host, Transform[] parts, Material material, string assetPath,
        ShadowCastingMode shadows = ShadowCastingMode.Off, bool receiveShadows = true)
    {
        foreach (Transform part in parts)
        {
            if (part == host)
            {
                Debug.LogError("MergedPartsBuild: the host cannot be one of its parts.");
                return null;
            }

            StripRenderer(part);
        }

        var filter = host.GetComponent<MeshFilter>();
        if (filter == null)
        {
            filter = host.gameObject.AddComponent<MeshFilter>();
        }

        var renderer = host.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            renderer = host.gameObject.AddComponent<MeshRenderer>();
        }

        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadows;
        renderer.receiveShadows = receiveShadows;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        var merged = host.GetComponent<MergedPartsMesh>();
        if (merged == null)
        {
            merged = host.gameObject.AddComponent<MergedPartsMesh>();
        }

        var serialized = new SerializedObject(merged);
        SerializedProperty array = serialized.FindProperty("parts");
        array.arraySize = parts.Length;
        for (int i = 0; i < parts.Length; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();

        Mesh baked = merged.BakeCurrentPose(System.IO.Path.GetFileNameWithoutExtension(assetPath));
        filter.sharedMesh = baked != null ? StoreMesh(baked, assetPath) : null;
        return renderer;
    }

    /// <summary>Static parts (pose relative to <paramref name="space"/>) baked into one single-material mesh asset.</summary>
    public static Mesh BakeStatic(Transform space, IList<MeshFilter> filters, string assetPath)
    {
        var combine = new CombineInstance[filters.Count];
        int vertexCount = 0;
        for (int i = 0; i < filters.Count; i++)
        {
            combine[i] = new CombineInstance
            {
                mesh = filters[i].sharedMesh,
                subMeshIndex = 0,
                transform = space.worldToLocalMatrix * filters[i].transform.localToWorldMatrix
            };
            vertexCount += filters[i].sharedMesh.vertexCount;
        }

        var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(assetPath) };
        mesh.indexFormat = vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.CombineMeshes(combine, true, true);
        mesh.RecalculateBounds();
        return StoreMesh(mesh, assetPath);
    }

    /// <summary>Writes a mesh into its asset and keeps the GUID; re-sets the data so loaded GPU buffers refresh.</summary>
    public static Mesh StoreMesh(Mesh mesh, string path)
    {
        EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        existing.SetVertices(existing.vertices);
        for (int sub = 0; sub < existing.subMeshCount; sub++)
        {
            existing.SetTriangles(existing.GetTriangles(sub), sub, false);
        }

        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        return existing;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
