using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 가시 함정. 닿으면 즉시 리스폰. 오브젝트 원점이 가시가 깔리는 바닥면이며, 가시는 단일 메시로 한 번에 생성합니다.
/// - 발판 위 가시 구간: 작은 size (예: 2 x 1.2)
/// - 스테이지 바닥(낙하 구간): 큰 size + 바닥 슬랩 (PF_Hazard_SpikeFloor)
/// </summary>
public class HSpikeHazard : HStageObject
{
    [Header("[가시 설정]")]
    [Tooltip("가시가 깔리는 영역 (X: 가로, Y: 세로(Z축 깊이))")]
    public Vector2 size = new Vector2(2f, 1.2f);
    [Tooltip("가시 사이 간격(m)")]
    public float spacing = 0.5f;
    public float spikeHeight = 0.7f;
    [Tooltip("가시 아래에 어두운 바닥 슬랩을 깔지 여부(스테이지 바닥용)")]
    public bool hasBaseSlab = false;

    private static readonly Color SteelColor = new Color(0.72f, 0.74f, 0.8f, 1f);
    private static readonly Color GlowColor = new Color(0.35f, 0.04f, 0.03f, 1f);

    private void Awake()
    {
        BuildSpikes();

        var trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float triggerHeight = spikeHeight * 0.9f;
        trigger.size = new Vector3(size.x, triggerHeight, size.y);
        trigger.center = new Vector3(0f, triggerHeight * 0.5f + 0.05f, 0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryKill(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryKill(other);
    }

    private void TryKill(Collider other)
    {
        if (TryGetPlayer(other, out var player))
            KillPlayer(player, "가시에 찔렸습니다");
    }

    private void BuildSpikes()
    {
        var spikeObj = new GameObject("Spikes", typeof(MeshFilter), typeof(MeshRenderer));
        spikeObj.transform.SetParent(transform, false);
        spikeObj.GetComponent<MeshFilter>().sharedMesh = BuildSpikeMesh();

        var rend = spikeObj.GetComponent<MeshRenderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;
        Paint(rend, SteelColor, GlowColor);

        if (hasBaseSlab)
        {
            var slab = CreatePart(PrimitiveType.Cube, "BaseSlab", transform, new Vector3(0f, -0.25f, 0f), new Vector3(size.x, 0.5f, size.y), false);
            Paint(slab, new Color(0.08f, 0.06f, 0.06f, 1f), Color.black);
        }
    }

    private Mesh BuildSpikeMesh()
    {
        float cell = Mathf.Max(0.2f, spacing);
        int countX = Mathf.Max(1, Mathf.FloorToInt(size.x / cell));
        int countZ = Mathf.Max(1, Mathf.FloorToInt(size.y / cell));
        float startX = -(countX - 1) * cell * 0.5f;
        float startZ = -(countZ - 1) * cell * 0.5f;
        float half = cell * 0.4f;

        var vertices = new List<Vector3>(countX * countZ * 12);
        var triangles = new List<int>(countX * countZ * 12);

        for (int i = 0; i < countX; i++)
        {
            for (int j = 0; j < countZ; j++)
            {
                float cx = startX + i * cell;
                float cz = startZ + j * cell;
                var p0 = new Vector3(cx - half, 0f, cz - half);
                var p1 = new Vector3(cx + half, 0f, cz - half);
                var p2 = new Vector3(cx + half, 0f, cz + half);
                var p3 = new Vector3(cx - half, 0f, cz + half);
                var apex = new Vector3(cx, spikeHeight, cz);

                AddFace(vertices, triangles, p0, apex, p1);
                AddFace(vertices, triangles, p1, apex, p2);
                AddFace(vertices, triangles, p2, apex, p3);
                AddFace(vertices, triangles, p3, apex, p0);
            }
        }

        var mesh = new Mesh { name = "SpikeMesh" };
        if (vertices.Count > 60000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddFace(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
    {
        int index = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        triangles.Add(index);
        triangles.Add(index + 1);
        triangles.Add(index + 2);
    }
}
