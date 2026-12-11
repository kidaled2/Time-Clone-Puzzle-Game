using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Draws several animated parts that share one material with a single renderer. Each part keeps its own
/// Transform and MeshFilter (no renderer), so the scripts that move, scale or hide parts work unchanged; this
/// component bakes the parts into one dynamic mesh in its own local space whenever a part's pose changes.
/// A part whose GameObject is inactive is hidden. The MeshFilter holds a baked edit-mode copy of the rest pose
/// (written by the art builders) and is swapped for a runtime mesh on Awake. Buffers are allocated once, so
/// rebuilding allocates nothing.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class MergedPartsMesh : MonoBehaviour
{
    [SerializeField] private Transform[] parts = new Transform[0];

    private Mesh mesh;
    private Vector3[] sourceVertices;
    private Vector3[] sourceNormals;
    private Vector3[] vertices;
    private Vector3[] normals;
    private int[] partStart;
    private int[] partCount;
    private Matrix4x4[] lastPose;
    private bool[] lastVisible;
    private bool initialized;

    public Transform[] Parts => parts;

    private void Awake()
    {
        Initialize();
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
    }

    private void LateUpdate()
    {
        if (initialized)
        {
            Rebuild(false);
        }
    }

    /// <summary>Builds the runtime mesh from the parts and assigns it to the MeshFilter.</summary>
    public void Initialize()
    {
        Mesh built = CreateMesh(true);
        if (built == null)
        {
            return;
        }

        mesh = built;
        mesh.hideFlags = HideFlags.DontSave;
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        initialized = true;
    }

    /// <summary>
    /// Bakes the parts' current pose into a new mesh (used by the builders for the edit-mode copy).
    /// Returns null if a part has no readable mesh.
    /// </summary>
    public Mesh BakeCurrentPose(string meshName)
    {
        Mesh baked = CreateMesh(false);
        if (baked != null)
        {
            baked.name = meshName;
        }

        return baked;
    }

    private Mesh CreateMesh(bool keepBuffers)
    {
        if (parts == null || parts.Length == 0)
        {
            return null;
        }

        int vertexTotal = 0;
        int indexTotal = 0;
        bool allUv = true;
        var sources = new Mesh[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            MeshFilter filter = parts[i] != null ? parts[i].GetComponent<MeshFilter>() : null;
            Mesh source = filter != null ? filter.sharedMesh : null;
            if (source == null || !source.isReadable)
            {
                Debug.LogWarning($"MergedPartsMesh on {name}: part {i} has no readable mesh.", this);
                return null;
            }

            sources[i] = source;
            vertexTotal += source.vertexCount;
            indexTotal += (int)source.GetIndexCount(0);
            allUv &= source.uv.Length == source.vertexCount;
        }

        sourceVertices = new Vector3[vertexTotal];
        sourceNormals = new Vector3[vertexTotal];
        vertices = new Vector3[vertexTotal];
        normals = new Vector3[vertexTotal];
        partStart = new int[parts.Length];
        partCount = new int[parts.Length];
        lastPose = new Matrix4x4[parts.Length];
        lastVisible = new bool[parts.Length];
        var uvs = allUv ? new Vector2[vertexTotal] : null;
        var indices = new int[indexTotal];
        int vertexOffset = 0;
        int indexOffset = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            Mesh source = sources[i];
            Vector3[] v = source.vertices;
            Vector3[] n = source.normals;
            System.Array.Copy(v, 0, sourceVertices, vertexOffset, v.Length);
            if (n.Length == v.Length)
            {
                System.Array.Copy(n, 0, sourceNormals, vertexOffset, n.Length);
            }

            if (uvs != null)
            {
                System.Array.Copy(source.uv, 0, uvs, vertexOffset, v.Length);
            }

            int[] tris = source.GetTriangles(0);
            for (int k = 0; k < tris.Length; k++)
            {
                indices[indexOffset + k] = tris[k] + vertexOffset;
            }

            partStart[i] = vertexOffset;
            partCount[i] = v.Length;
            vertexOffset += v.Length;
            indexOffset += tris.Length;
        }

        var result = new Mesh { name = name + "_Merged" };
        result.indexFormat = vertexTotal > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        for (int i = 0; i < parts.Length; i++)
        {
            WritePart(i);
        }

        result.SetVertices(vertices);
        result.SetNormals(normals);
        if (uvs != null)
        {
            result.SetUVs(0, uvs);
        }

        result.SetIndices(indices, MeshTopology.Triangles, 0);
        result.RecalculateBounds();
        if (!keepBuffers)
        {
            sourceVertices = null;
            sourceNormals = null;
            vertices = null;
            normals = null;
        }

        return result;
    }

    private void Rebuild(bool force)
    {
        bool changed = force;
        for (int i = 0; i < parts.Length; i++)
        {
            Transform part = parts[i];
            bool visible = part != null && part.gameObject.activeInHierarchy;
            Matrix4x4 pose = visible ? transform.worldToLocalMatrix * part.localToWorldMatrix : Matrix4x4.zero;
            if (visible == lastVisible[i] && pose == lastPose[i])
            {
                continue;
            }

            WritePart(i);
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.RecalculateBounds();
    }

    private void WritePart(int index)
    {
        Transform part = parts[index];
        bool visible = part != null && part.gameObject.activeInHierarchy;
        Matrix4x4 pose = visible ? transform.worldToLocalMatrix * part.localToWorldMatrix : Matrix4x4.zero;
        lastPose[index] = pose;
        lastVisible[index] = visible;
        int start = partStart[index];
        int end = start + partCount[index];
        if (!visible || Mathf.Approximately(pose.determinant, 0f))
        {
            for (int v = start; v < end; v++)
            {
                vertices[v] = Vector3.zero;
                normals[v] = Vector3.up;
            }

            return;
        }

        Matrix4x4 normalMatrix = pose.inverse.transpose;
        for (int v = start; v < end; v++)
        {
            vertices[v] = pose.MultiplyPoint3x4(sourceVertices[v]);
            normals[v] = normalMatrix.MultiplyVector(sourceNormals[v]).normalized;
        }
    }
}
