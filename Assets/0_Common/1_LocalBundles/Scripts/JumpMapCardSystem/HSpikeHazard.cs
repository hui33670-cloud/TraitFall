using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 고품질 던전 가시 함정(Spike Trap). 닿으면 즉시 리스폰.
/// - 스테이지 바닥(SpikeFloor): 용암 아래 보이지 않는 즉사 트리거만 유지
/// - 발판 상단 가시 구간: 단조 흑철 트랩 베이스 프레임 + 8각 피스톤 소켓 링 + 8면체 연마 강철 칼날 + 핏빛 예리한 창끝으로 구성
/// </summary>
public class HSpikeHazard : HStageObject, IForestPurifiable
{
    [Header("[가시 설정]")]
    [Tooltip("가시가 깔리는 영역 (X: 가로, Y: 세로(Z축 깊이))")]
    public Vector2 size = new Vector2(2f, 1.2f);
    [Tooltip("가시 사이 간격(m)")]
    public float spacing = 0.5f;
    public float spikeHeight = 0.7f;
    [Tooltip("가시 아래에 어두운 바닥 슬랩을 깔지 여부(스테이지 바닥용)")]
    public bool hasBaseSlab = false;

    private static readonly Color IronPlateColor = new Color(0.16f, 0.17f, 0.20f, 1f);
    private static readonly Color IronPlateEmission = new Color(0.02f, 0.02f, 0.03f, 1f);
    private static readonly Color SteelBladeColor = new Color(0.90f, 0.94f, 0.98f, 1f);
    private static readonly Color SteelBladeEmission = new Color(0.12f, 0.15f, 0.20f, 1f);
    private static readonly Color CrimsonTipColor = new Color(0.96f, 0.15f, 0.10f, 1f);
    private static readonly Color CrimsonTipEmission = new Color(0.90f, 0.12f, 0.08f, 1f);

    private static Material _ironBaseMaterial;
    private static Material _steelBladeMaterial;
    private static Material _crimsonTipMaterial;

    private const float BindRetryInterval = 0.2f;
    private PuzzleInteractableObject _ridePlatform;
    private Collider _rideCollider;
    private Vector3 _startPos;
    private Quaternion _startRot;
    private bool _hasStartPose;
    private bool _hasRidePlatform;
    private float _bindSearchTimer;
    private float _nextBindRetryTime;
    private bool _hasLastPlatPose;
    private Vector3 _lastPlatPos;
    private Quaternion _lastPlatRot;
    private Vector3 _lastPlatScale;
    private Vector3 _initialPlatformScale = Vector3.one;
    private Quaternion _initialPlatformRot = Quaternion.identity;
    private Quaternion _initialRelRot = Quaternion.identity;
    private Vector3 _localOffsetFromPlatform;
    private float _surfaceTopOffset;
    private bool _isPurified;

    /// <summary>이 가시 함정이 위에 놓여 연동되는 하단 발판 (SpikeFloor는 null).</summary>
    public PuzzleInteractableObject RidePlatform => _ridePlatform;
    public bool IsPurified => _isPurified;

    public bool TryPurify(Vector3 sourcePos)
    {
        if (IsFloorKillZone() || _isPurified) return false;
        _isPurified = true;
        ApplyPurifiedVisualState();
        return true;
    }

    public void RestoreFromPurify()
    {
        if (!_isPurified) return;
        _isPurified = false;
        ApplyPurifiedVisualState();
    }

    private void ApplyPurifiedVisualState()
    {
        var box = GetComponent<BoxCollider>();
        if (box != null && !IsFloorKillZone())
            box.enabled = !_isPurified;

        for (int i = 0; i < transform.childCount; i++)
        {
            var ch = transform.GetChild(i);
            if (ch != null)
                ch.gameObject.SetActive(!_isPurified);
        }
    }

    protected override void EnsureBaseMaterials()
    {
#if UNITY_EDITOR
        if (_ironBaseMaterial == null)
            _ironBaseMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_Hazard_SpikeIronBase.mat");
        if (_steelBladeMaterial == null)
            _steelBladeMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_Hazard_SpikeBlade.mat");
        if (_crimsonTipMaterial == null)
            _crimsonTipMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_Hazard_Spike.mat");
#endif
        if (_ironBaseMaterial == null || _steelBladeMaterial == null || _crimsonTipMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (_ironBaseMaterial == null && shader != null)
            {
                _ironBaseMaterial = new Material(shader) { name = "M_SpikeIronBase_Clean" };
                _ironBaseMaterial.SetColor("_BaseColor", IronPlateColor);
                _ironBaseMaterial.SetFloat("_Metallic", 0.85f);
                _ironBaseMaterial.SetFloat("_Smoothness", 0.45f);
            }
            if (_steelBladeMaterial == null && shader != null)
            {
                _steelBladeMaterial = new Material(shader) { name = "M_SpikeBlade_Steel" };
                _steelBladeMaterial.SetColor("_BaseColor", SteelBladeColor);
                _steelBladeMaterial.SetFloat("_Metallic", 0.95f);
                _steelBladeMaterial.SetFloat("_Smoothness", 0.85f);
            }
            if (_crimsonTipMaterial == null && shader != null)
            {
                _crimsonTipMaterial = new Material(shader) { name = "M_SpikeTip_Crimson" };
                _crimsonTipMaterial.SetColor("_BaseColor", CrimsonTipColor);
                _crimsonTipMaterial.EnableKeyword("_EMISSION");
                _crimsonTipMaterial.SetColor("_EmissionColor", CrimsonTipEmission * 1.6f);
                _crimsonTipMaterial.SetFloat("_Metallic", 0.4f);
                _crimsonTipMaterial.SetFloat("_Smoothness", 0.75f);
            }
        }
        solidMaterial = _steelBladeMaterial;
    }

    private Mesh _runtimeBaseMesh;
    private Mesh _runtimeBladeMesh;
    private Mesh _runtimeTipMesh;

    private void Awake()
    {
        BuildSpikes();

        var existingTrigger = GetComponent<BoxCollider>();
        var trigger = existingTrigger != null ? existingTrigger : gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        float triggerHeight = spikeHeight * 0.9f;
        trigger.size = new Vector3(size.x, triggerHeight, size.y);
        trigger.center = new Vector3(0f, triggerHeight * 0.5f + 0.05f, 0f);
    }

    private void OnEnable()
    {
        EnsureStartPose();
        _nextBindRetryTime = 0f;
        _hasLastPlatPose = false;
        if (!_hasRidePlatform)
            _bindSearchTimer = 0f;
    }

    private void Start()
    {
        EnsureStartPose();
        TryBindRidePlatform();
    }

    private void LateUpdate()
    {
        if (IsFloorKillZone()) return;

        EnsureStartPose();
        if (!_hasRidePlatform && _bindSearchTimer < 2f)
        {
            _bindSearchTimer += Time.deltaTime;
            if (_bindSearchTimer >= _nextBindRetryTime)
            {
                _nextBindRetryTime = _bindSearchTimer + BindRetryInterval;
                TryBindRidePlatform();
            }
        }

        UpdateSpikeTransform();
    }

    public override void ResetObject()
    {
        base.ResetObject();
        if (IsFloorKillZone()) return;

        _isPurified = false;
        ApplyPurifiedVisualState();
        EnsureStartPose();
        _nextBindRetryTime = 0f;
        _hasLastPlatPose = false;
        transform.SetPositionAndRotation(_startPos, _startRot);
        if (!_hasRidePlatform)
            TryBindRidePlatform();
        UpdateSpikeTransform();
    }

    private bool IsFloorKillZone()
    {
        return hasBaseSlab || gameObject.name.Contains("SpikeFloor");
    }

    private void EnsureStartPose()
    {
        if (_hasStartPose) return;
        _startPos = transform.position;
        _startRot = transform.rotation;
        _hasStartPose = true;
    }

    private void OnDestroy()
    {
        DestroyRuntimeMeshes();
    }

    private void DestroyRuntimeMeshes()
    {
        DestroyRuntimeMesh(ref _runtimeBaseMesh);
        DestroyRuntimeMesh(ref _runtimeBladeMesh);
        DestroyRuntimeMesh(ref _runtimeTipMesh);
    }

    private static void DestroyRuntimeMesh(ref Mesh mesh)
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
        mesh = null;
    }

    private void TryBindRidePlatform()
    {
        if (_hasRidePlatform || IsFloorKillZone()) return;

        EnsureStartPose();
        PuzzleInteractableObject foundPlat = null;
        Collider foundCol = null;

        if (Physics.Raycast(_startPos + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.8f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var p = hit.collider.GetComponent<PuzzleInteractableObject>() ?? hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            if (p != null)
            {
                foundPlat = p;
                foundCol = p.GetComponent<Collider>() ?? hit.collider;
            }
        }

        if (foundPlat == null)
        {
            float bestDist = float.MaxValue;
            foreach (var plat in PuzzleInteractableObject.AllPlatforms)
            {
                if (plat == null || !plat.gameObject.activeInHierarchy) continue;
                var col = plat.GetComponent<Collider>();
                if (col == null) continue;
                Bounds b = col.bounds;
                if (_startPos.x < b.min.x - 0.25f || _startPos.x > b.max.x + 0.25f ||
                    _startPos.z < b.min.z - 0.25f || _startPos.z > b.max.z + 0.25f)
                    continue;
                float gapY = Mathf.Abs(_startPos.y - b.max.y);
                if (gapY > 0.8f) continue;

                float dist = Vector2.Distance(new Vector2(_startPos.x, _startPos.z), new Vector2(b.center.x, b.center.z)) + gapY;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    foundPlat = plat;
                    foundCol = col;
                }
            }
        }

        if (foundPlat == null) return;

        _ridePlatform = foundPlat;
        _rideCollider = foundCol ?? foundPlat.GetComponent<Collider>();

        Transform platTr = _ridePlatform.transform;
        _initialPlatformRot = platTr.rotation;
        _initialPlatformScale = platTr.localScale;
        _initialRelRot = Quaternion.Inverse(_initialPlatformRot) * _startRot;

        Vector3 horizDiff = _startPos - platTr.position;
        horizDiff.y = 0f;
        _localOffsetFromPlatform = Quaternion.Inverse(_initialPlatformRot) * horizDiff;

        float topY = GetPlatformTopY(platTr, _rideCollider);
        _surfaceTopOffset = _startPos.y - topY;
        _hasLastPlatPose = false;
        _hasRidePlatform = true;
    }

    private void UpdateSpikeTransform()
    {
        if (!_hasRidePlatform || _ridePlatform == null) return;

        Transform platTr = _ridePlatform.transform;
        Vector3 curPos = platTr.position;
        Quaternion platRot = platTr.rotation;
        Vector3 curScale = platTr.localScale;

        if (_hasLastPlatPose &&
            (curPos - _lastPlatPos).sqrMagnitude <= 1e-8f &&
            (curScale - _lastPlatScale).sqrMagnitude <= 1e-8f &&
            Quaternion.Angle(platRot, _lastPlatRot) <= 0.001f)
        {
            return;
        }

        Vector3 scaleRatio = new Vector3(
            Mathf.Abs(_initialPlatformScale.x) > 0.0001f ? curScale.x / _initialPlatformScale.x : 1f,
            1f,
            Mathf.Abs(_initialPlatformScale.z) > 0.0001f ? curScale.z / _initialPlatformScale.z : 1f);

        Vector3 scaledLocal = Vector3.Scale(_localOffsetFromPlatform, scaleRatio);
        Vector3 anchor = curPos + platRot * scaledLocal;
        anchor.y = GetPlatformTopY(platTr, _rideCollider) + _surfaceTopOffset;

        transform.SetPositionAndRotation(anchor, platRot * _initialRelRot);
        _lastPlatPos = curPos;
        _lastPlatRot = platRot;
        _lastPlatScale = curScale;
        _hasLastPlatPose = true;
    }

    private static float GetPlatformTopY(Transform platTr, Collider col)
    {
        if (col is BoxCollider bc)
        {
            return platTr.TransformPoint(bc.center).y + bc.size.y * 0.5f * Mathf.Abs(platTr.lossyScale.y);
        }
        if (col != null)
        {
            Physics.SyncTransforms();
            return col.bounds.max.y;
        }
        return platTr.position.y + Mathf.Abs(platTr.lossyScale.y) * 0.5f;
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
        if (_isPurified && !IsFloorKillZone()) return;
        if (TryGetPlayer(other, out var player))
        {
            bool isLavaFloor = hasBaseSlab || gameObject.name.Contains("SpikeFloor") || gameObject.name.IndexOf("Lava", System.StringComparison.OrdinalIgnoreCase) >= 0;
            HPlatformerPlayer.EDeathCause cause = isLavaFloor ? HPlatformerPlayer.EDeathCause.Lava : HPlatformerPlayer.EDeathCause.Spike;
            string reason = isLavaFloor ? "용암에 빠졌습니다" : "가시에 찔렸습니다";
            KillPlayer(player, reason, cause, transform.position);
        }
    }

    public void BuildSpikes()
    {
        EnsureBaseMaterials();
        DestroyRuntimeMeshes();
        // 기존 자식 메쉬 정리 (중복 생성 방지)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(ch);
            else DestroyImmediate(ch);
        }

        // 스테이지 바닥 낙하 구간(SpikeFloor)은 용암 아래에서 가시가 보이지 않도록 렌더러 생성을 생략합니다.
        if (hasBaseSlab || gameObject.name.Contains("SpikeFloor"))
        {
            return;
        }

        BuildHighDetailSpikeTrap(out Mesh ironBaseMesh, out Mesh steelBladeMesh, out Mesh crimsonTipMesh);
        _runtimeBaseMesh = ironBaseMesh;
        _runtimeBladeMesh = steelBladeMesh;
        _runtimeTipMesh = crimsonTipMesh;

        // 1. 단조 흑철 트랩 베이스 프레임 & 8각 소켓 링
        var baseObj = new GameObject("TrapIronBase", typeof(MeshFilter), typeof(MeshRenderer));
        baseObj.transform.SetParent(transform, false);
        baseObj.GetComponent<MeshFilter>().sharedMesh = ironBaseMesh;
        var baseRend = baseObj.GetComponent<MeshRenderer>();
        baseRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        baseRend.sharedMaterial = _ironBaseMaterial ?? solidMaterial;

        // 2. 8면체 연마 강철 스파이크 몸체
        var bladeObj = new GameObject("Spikes", typeof(MeshFilter), typeof(MeshRenderer));
        bladeObj.transform.SetParent(transform, false);
        bladeObj.GetComponent<MeshFilter>().sharedMesh = steelBladeMesh;
        var bladeRend = bladeObj.GetComponent<MeshRenderer>();
        bladeRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        bladeRend.sharedMaterial = _steelBladeMaterial ?? solidMaterial;

        // 3. 예리한 핏빛 강철 창끝 포인트
        var tipObj = new GameObject("SpikeTips", typeof(MeshFilter), typeof(MeshRenderer));
        tipObj.transform.SetParent(transform, false);
        tipObj.GetComponent<MeshFilter>().sharedMesh = crimsonTipMesh;
        var tipRend = tipObj.GetComponent<MeshRenderer>();
        tipRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tipRend.sharedMaterial = _crimsonTipMaterial ?? solidMaterial;
    }

    private void BuildHighDetailSpikeTrap(out Mesh ironBaseMesh, out Mesh steelBladeMesh, out Mesh crimsonTipMesh)
    {
        float cell = Mathf.Max(0.28f, spacing);
        int countX = Mathf.Max(1, Mathf.FloorToInt(size.x / cell));
        int countZ = Mathf.Max(1, Mathf.FloorToInt(size.y / cell));
        float startX = -(countX - 1) * cell * 0.5f;
        float startZ = -(countZ - 1) * cell * 0.5f;
        float half = cell * 0.40f;

        var baseVerts = new List<Vector3>(countX * countZ * 48 + 120);
        var baseTris = new List<int>(countX * countZ * 48 + 180);

        var bladeVerts = new List<Vector3>(countX * countZ * 48);
        var bladeTris = new List<int>(countX * countZ * 48);

        var tipVerts = new List<Vector3>(countX * countZ * 24);
        var tipTris = new List<int>(countX * countZ * 24);

        // 1) 트랩 하단 흑철 베이스 플레이트 & 외곽 베벨 프레임 레일 추가
        float plateHalfX = size.x * 0.5f;
        float plateHalfZ = size.y * 0.5f;
        float plateH = 0.045f;
        AddBox(baseVerts, baseTris, new Vector3(0f, plateH * 0.5f, 0f), new Vector3(size.x * 0.98f, plateH, size.y * 0.98f));

        float rimW = Mathf.Min(0.10f, Mathf.Min(size.x, size.y) * 0.1f);
        float rimH = 0.085f;
        AddBox(baseVerts, baseTris, new Vector3(0f, rimH * 0.5f, plateHalfZ - rimW * 0.5f), new Vector3(size.x, rimH, rimW));
        AddBox(baseVerts, baseTris, new Vector3(0f, rimH * 0.5f, -plateHalfZ + rimW * 0.5f), new Vector3(size.x, rimH, rimW));
        AddBox(baseVerts, baseTris, new Vector3(plateHalfX - rimW * 0.5f, rimH * 0.5f, 0f), new Vector3(rimW, rimH, size.y - rimW * 2f));
        AddBox(baseVerts, baseTris, new Vector3(-plateHalfX + rimW * 0.5f, rimH * 0.5f, 0f), new Vector3(rimW, rimH, size.y - rimW * 2f));

        const int sides = 8;
        Vector2[] dirTable = new Vector2[sides];
        for (int s = 0; s < sides; s++)
        {
            float ang = (s * Mathf.PI * 2f) / sides + (Mathf.PI / sides);
            dirTable[s] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        }

        float yCollarBot = plateH;
        float yCollarTop = Mathf.Min(0.14f, spikeHeight * 0.20f);
        float yBladeStart = yCollarTop - 0.015f;
        float yBladeMid = spikeHeight * 0.66f;
        float yTipEnd = spikeHeight;

        float rCollarBot = half * 0.88f;
        float rCollarTop = half * 0.64f;
        float rBladeBot = half * 0.56f;
        float rBladeMid = half * 0.22f;

        for (int i = 0; i < countX; i++)
        {
            for (int j = 0; j < countZ; j++)
            {
                float cx = startX + i * cell;
                float cz = startZ + j * cell;
                Vector3 apex = new Vector3(cx, yTipEnd, cz);

                for (int s = 0; s < sides; s++)
                {
                    int next = (s + 1) % sides;
                    Vector2 d0 = dirTable[s];
                    Vector2 d1 = dirTable[next];

                    // A. 8각 주철 소켓 콜라 링 (TrapIronBase)
                    Vector3 cb0 = new Vector3(cx + d0.x * rCollarBot, yCollarBot, cz + d0.y * rCollarBot);
                    Vector3 cb1 = new Vector3(cx + d1.x * rCollarBot, yCollarBot, cz + d1.y * rCollarBot);
                    Vector3 ct0 = new Vector3(cx + d0.x * rCollarTop, yCollarTop, cz + d0.y * rCollarTop);
                    Vector3 ct1 = new Vector3(cx + d1.x * rCollarTop, yCollarTop, cz + d1.y * rCollarTop);
                    AddQuad(baseVerts, baseTris, cb0, ct0, ct1, cb1);

                    // B. 8면체 강철 스파이크 하단~중단 샤프트 (Spikes)
                    Vector3 sb0 = new Vector3(cx + d0.x * rBladeBot, yBladeStart, cz + d0.y * rBladeBot);
                    Vector3 sb1 = new Vector3(cx + d1.x * rBladeBot, yBladeStart, cz + d1.y * rBladeBot);
                    Vector3 sm0 = new Vector3(cx + d0.x * rBladeMid, yBladeMid, cz + d0.y * rBladeMid);
                    Vector3 sm1 = new Vector3(cx + d1.x * rBladeMid, yBladeMid, cz + d1.y * rBladeMid);
                    AddQuad(bladeVerts, bladeTris, sb0, sm0, sm1, sb1);

                    // C. 예리한 8면체 핏빛 창끝 (SpikeTips)
                    AddFace(tipVerts, tipTris, sm0, apex, sm1);
                }
            }
        }

        ironBaseMesh = CreateMesh("SpikeTrapBaseMesh", baseVerts, baseTris);
        steelBladeMesh = CreateMesh("SpikeBladeMesh", bladeVerts, bladeTris);
        crimsonTipMesh = CreateMesh("SpikeTipMesh", tipVerts, tipTris);
    }

    private static Mesh CreateMesh(string meshName, List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh { name = meshName };
        if (vertices.Count > 60000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddBox(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3 p000 = center + new Vector3(-h.x, -h.y, -h.z);
        Vector3 p100 = center + new Vector3(h.x, -h.y, -h.z);
        Vector3 p101 = center + new Vector3(h.x, -h.y, h.z);
        Vector3 p001 = center + new Vector3(-h.x, -h.y, h.z);

        Vector3 p010 = center + new Vector3(-h.x, h.y, -h.z);
        Vector3 p110 = center + new Vector3(h.x, h.y, -h.z);
        Vector3 p111 = center + new Vector3(h.x, h.y, h.z);
        Vector3 p011 = center + new Vector3(-h.x, h.y, h.z);

        // Top
        AddQuad(verts, tris, p010, p011, p111, p110);
        // Front (+Z)
        AddQuad(verts, tris, p001, p101, p111, p011);
        // Back (-Z)
        AddQuad(verts, tris, p100, p000, p010, p110);
        // Right (+X)
        AddQuad(verts, tris, p101, p100, p110, p111);
        // Left (-X)
        AddQuad(verts, tris, p000, p001, p011, p010);
    }

    private static void AddQuad(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int index = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        triangles.Add(index);
        triangles.Add(index + 1);
        triangles.Add(index + 2);
        triangles.Add(index);
        triangles.Add(index + 2);
        triangles.Add(index + 3);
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
