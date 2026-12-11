using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Additive ribbon trail behind a moving actor. The four strips (glow, core and two streaks) share one
/// dynamic mesh and renderer, so a moving actor costs one draw call.
/// </summary>
[DisallowMultipleComponent]
public class PlayerMovementTrailController : MonoBehaviour
{
    private const int MaxPoints = 48;
    private const int RibbonCount = 4;
    [Header("Movement Trail")]
    [SerializeField, Min(0.02f)] private float ribbonLifetime = 0.3f;
    [SerializeField, Min(0.01f)] private float ribbonWidth = 0.4f;
    [SerializeField, Min(0.001f)] private float pointSpacing = 0.025f;
    [SerializeField] private float ribbonHeight = 0.3f;
    [SerializeField, Min(0.1f)] private float teleportClearDistance = 1.25f;

    private readonly List<Vector3> points = new List<Vector3>(MaxPoints);
    private readonly List<float> pointTimes = new List<float>(MaxPoints);
    private Ribbon[] ribbons;
    private Mesh trailMesh;
    private MeshRenderer trailRenderer;
    private readonly Vector3[] vertices = new Vector3[RibbonCount * MaxPoints * 2];
    private readonly Color[] colors = new Color[RibbonCount * MaxPoints * 2];
    private readonly Vector2[] uvs = new Vector2[RibbonCount * MaxPoints * 2];
    private readonly int[] triangles = new int[RibbonCount * (MaxPoints - 1) * 6];
    private Material ribbonMaterial;
    private Camera viewCamera;
    private Vector3 lastPosition;
    private bool wasMoving;
    private Color trailColor = Color.cyan;

    private sealed class Ribbon
    {
        public float Lifetime;
        public float Width;
        public Vector2 Offset;
        public float Whiteness;
        public float Opacity;
    }

    private float settleUntil;

    private void Awake()
    {
        foreach (TrailRenderer oldTrail in GetComponentsInChildren<TrailRenderer>(true))
        {
            oldTrail.emitting = false;
            oldTrail.Clear();
            oldTrail.enabled = false;
        }

        Shader shader = Resources.Load<Shader>("MovementTrail");
        if (shader == null)
        {
            return;
        }

        viewCamera = Camera.main;
        ribbonMaterial = new Material(shader);
        var root = new GameObject("MovementTrailFX", typeof(MeshFilter), typeof(MeshRenderer));
        root.transform.SetParent(transform, false);
        trailMesh = new Mesh { name = "MovementTrail" };
        trailMesh.MarkDynamic();
        root.GetComponent<MeshFilter>().sharedMesh = trailMesh;
        trailRenderer = root.GetComponent<MeshRenderer>();
        trailRenderer.sharedMaterial = ribbonMaterial;
        trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
        trailRenderer.receiveShadows = false;
        trailRenderer.lightProbeUsage = LightProbeUsage.Off;
        trailRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        trailRenderer.enabled = false;

        // Blending is additive, so strip order does not change the look. The glow, the longest-lived strip
        // in the pure actor colour, is written last.
        ribbons = new[]
        {
            CreateRibbon(0.85f, 0.25f, new Vector2(0f, 0.01f), 0.15f, 1f),
            CreateRibbon(0.72f, 0.15f, new Vector2(0.09f, 0.14f), 0f, 0.8f),
            CreateRibbon(0.62f, 0.1f, new Vector2(-0.11f, -0.08f), 0f, 0.8f),
            CreateRibbon(1f, 1f, Vector2.zero, 0f, 0.65f)
        };

        Transform body = transform.Find("Character_Root/Body");
        if (body != null && body.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial != null)
        {
            SetColor(renderer.sharedMaterial.color);
        }
    }

    private Ribbon CreateRibbon(float lifetime, float width, Vector2 offset, float whiteness, float opacity)
    {
        return new Ribbon
        {
            Lifetime = ribbonLifetime * lifetime,
            Width = ribbonWidth * width,
            Offset = offset,
            Whiteness = whiteness,
            Opacity = opacity
        };
    }

    private void OnEnable()
    {
        ClearTrail();
    }

    private void LateUpdate()
    {
        Vector3 current = transform.position;
        if (Time.time < settleUntil)
        {
            // After a clear (teleport), an interpolated rigidbody can still report poses between the old and
            // new cell for a physics step or two; skip them so no streak is drawn across the jump.
            lastPosition = current;
            return;
        }

        if ((current - lastPosition).sqrMagnitude > teleportClearDistance * teleportClearDistance)
        {
            ClearTrail();
            return;
        }

        if (ribbons == null || Time.timeScale <= 0f || Time.deltaTime <= 0f)
        {
            lastPosition = current;
            return;
        }

        bool moving = (current - lastPosition).sqrMagnitude > 0.000001f;
        if (moving)
        {
            if (!wasMoving)
            {
                AddPoint(lastPosition);
            }

            if (points.Count == 0 || (current - points[points.Count - 1]).sqrMagnitude >= pointSpacing * pointSpacing)
            {
                AddPoint(current);
            }
        }

        int expired = 0;
        while (expired < points.Count && Time.time - pointTimes[expired] >= ribbonLifetime)
        {
            expired++;
        }

        if (expired > 0)
        {
            points.RemoveRange(0, expired);
            pointTimes.RemoveRange(0, expired);
        }

        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        BuildTrail();

        wasMoving = moving;
        lastPosition = current;
    }

    private void AddPoint(Vector3 position)
    {
        if (points.Count == MaxPoints)
        {
            points.RemoveAt(0);
            pointTimes.RemoveAt(0);
        }

        points.Add(position);
        pointTimes.Add(Time.time);
    }

    private void BuildTrail()
    {
        int vertexCount = 0;
        int indexCount = 0;
        if (viewCamera != null)
        {
            Matrix4x4 toLocal = trailRenderer.transform.worldToLocalMatrix;
            for (int r = 0; r < ribbons.Length; r++)
            {
                AppendRibbon(ribbons[r], toLocal, ref vertexCount, ref indexCount);
            }
        }

        trailRenderer.enabled = indexCount > 0;
        trailMesh.Clear();
        if (indexCount == 0)
        {
            return;
        }

        trailMesh.SetVertices(vertices, 0, vertexCount);
        trailMesh.SetColors(colors, 0, vertexCount);
        trailMesh.SetUVs(0, uvs, 0, vertexCount);
        trailMesh.SetTriangles(triangles, 0, indexCount, 0);
    }

    private void AppendRibbon(Ribbon ribbon, Matrix4x4 toLocal, ref int vertexCount, ref int indexCount)
    {
        int first = 0;
        while (first < points.Count && Time.time - pointTimes[first] >= ribbon.Lifetime)
        {
            first++;
        }

        int count = points.Count - first;
        if (count < 2)
        {
            return;
        }

        int baseVertex = vertexCount;
        for (int i = 0; i < count; i++)
        {
            int index = first + i;
            Vector3 tangent = points[Mathf.Min(index + 1, points.Count - 1)] - points[Mathf.Max(index - 1, first)];
            Vector3 right = Vector3.Cross(tangent.normalized, viewCamera.transform.forward).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, tangent.normalized);
            Vector3 center = points[index] + Vector3.up * (ribbonHeight + ribbon.Offset.y) + side * ribbon.Offset.x;
            float freshness = Mathf.Clamp01(1f - (Time.time - pointTimes[index]) / ribbon.Lifetime);
            float halfWidth = ribbon.Width * freshness * 0.5f;
            int v = baseVertex + i * 2;
            vertices[v] = toLocal.MultiplyPoint3x4(center - right * halfWidth);
            vertices[v + 1] = toLocal.MultiplyPoint3x4(center + right * halfWidth);
            Color color = Color.Lerp(trailColor, Color.white, ribbon.Whiteness);
            color.a = ribbon.Opacity * freshness;
            colors[v] = color;
            colors[v + 1] = color;
            uvs[v] = new Vector2(freshness, 0f);
            uvs[v + 1] = new Vector2(freshness, 1f);
        }

        for (int i = 0; i < count - 1; i++)
        {
            int vertex = baseVertex + i * 2;
            triangles[indexCount++] = vertex;
            triangles[indexCount++] = vertex + 1;
            triangles[indexCount++] = vertex + 2;
            triangles[indexCount++] = vertex + 2;
            triangles[indexCount++] = vertex + 1;
            triangles[indexCount++] = vertex + 3;
        }

        vertexCount += count * 2;
    }

    public void SetColor(Color color)
    {
        trailColor = new Color(color.r, color.g, color.b, 1f);
    }

    public void ClearTrail()
    {
        settleUntil = Time.time + Time.fixedDeltaTime * 2f;
        lastPosition = transform.position;
        wasMoving = false;
        points.Clear();
        pointTimes.Clear();
        if (trailRenderer != null)
        {
            trailRenderer.enabled = false;
            trailMesh.Clear();
        }
    }

    private void OnDisable()
    {
        ClearTrail();
    }

    private void OnDestroy()
    {
        if (trailMesh != null)
        {
            Destroy(trailMesh);
        }

        Destroy(ribbonMaterial);
    }
}
