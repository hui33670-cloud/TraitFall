using System.Collections.Generic;
using TMPro;
using UnityEngine;

public enum E_StageMarkerType
{
    Start,
    Goal,
    Checkpoint
}

/// <summary>
/// 스테이지의 시작 지점 / 끝(골) 지점 / 중간 체크포인트를 월드에서 명확하게 표시하는 마커.
/// - 시작 지점: 시야나 이동을 가로막는 상공 오브젝트 없이, 바닥에 깔끔하고 세련되게 밀착된 고대 황금 룬 스타트 패드.
/// - 체크포인트: 대기 시 깃발이 깃대 하단에 내려가 있다가, 플레이어가 도달하면 깃대를 타고 꼭대기로 스르륵 게양되는 인터랙티브 깃발.
/// - 골: 상단 세련된 ✦ GOAL ✦ 빌보드 텍스트.
/// </summary>
public class HStageMarker : MonoBehaviour
{
    [Header("[종류]")]
    public E_StageMarkerType markerType = E_StageMarkerType.Start;
    [Tooltip("제2챕터 고대숲 전용 모닥불·이끼 나무 룬 외형 적용 여부")]
    public bool useForestTheme = false;

    [Tooltip("표시 문구. 비워두면 종류별 기본 문구")]
    public string labelText = "";

    [Tooltip("텍스트 폰트 에셋. 비워두면 게임 기본 깔끔한 폰트(Malgun_Clean_SDF) 적용")]
    public TMP_FontAsset fontAsset;

    [Header("[머티리얼]")]
    [Tooltip("기본 고체 머티리얼")]
    public Material solidMaterial;

    [Tooltip("빛기둥/파티클 머티리얼")]
    public Material beamMaterial;

    [Header("[체크포인트 판정]")]
    public float triggerRadius = 2.6f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // 색상 팔레트
    private static readonly Color StartBaseColor = new Color(0.95f, 0.72f, 0.18f, 1f);        // 황금 호박색
    private static readonly Color GoalColor = new Color(1.0f, 0.85f, 0.25f, 1f);             // 골드
    private static readonly Color FlagIdleClothColor = new Color(0.35f, 0.45f, 0.55f, 1f);   // 대기 시 차분한 회청색
    private static readonly Color FlagActiveClothColor = new Color(0.15f, 0.95f, 0.65f, 1f);  // 활성화 시 선명한 에메랄드 민트
    private static readonly Color PoleColor = new Color(0.75f, 0.72f, 0.68f, 1f);             // 메탈릭 실버/스톤

    private readonly List<Renderer> _floorRuneRenderers = new List<Renderer>();
    private Renderer _flagClothRenderer;
    private Renderer _poleFinialRenderer;
    private Renderer _campfireEmberRenderer;
    private Transform _labelBillboardRoot;
    private UnityEngine.UI.Image _labelBadgeBg;
    private TMP_Text _label;
    private MaterialPropertyBlock _block;
    private bool _isActivated;

    // 체크포인트 깃발 인터랙션 및 천 웨이브 관련
    private const float FlagDownY = 0.45f;
    private const float FlagUpY = 2.05f;
    private const int FlagSegmentsX = 18;
    private const int FlagSegmentsY = 6;
    private const float FlagWidthTip = 1.15f;
    private const float FlagWidthNotch = 0.85f;
    private const float FlagHalfHeight = 0.42f;

    private Transform _flagHoistRoot;
    private Transform _flagClothTransform;
    private Mesh _flagClothMesh;
    private Vector3[] _flagRestVerts;
    private Vector3[] _flagDeformedVerts;
    private float[] _flagNormU;
    private float[] _flagNormV;
    private int _flagSideVertexCount;
    private float _flagCurrentY = FlagDownY;
    private float _flagWavePhase;
    private float _flagWaveSpeed = 4.4f;
    private float _flagWaveAmplitude = 0.115f;
    private float _flagDroop = 0.03f;
    private float _flagPhaseOffset;

    public bool IsActivated => _isActivated;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _isActivated = false;
        _flagCurrentY = FlagDownY;
        _flagPhaseOffset = Mathf.Abs(transform.position.x * 0.73f + transform.position.z * 0.41f);
        _flagWavePhase = _flagPhaseOffset;

        BuildVisuals();

        if (markerType == E_StageMarkerType.Checkpoint)
        {
            var trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = triggerRadius;
            trigger.center = Vector3.up * 0.8f;
        }

        ApplyColors();
    }

    private Camera _cachedMainCam;
    private float _mobileClothUploadAccum;

    private void OnDestroy()
    {
        ClearFlagClothMesh();
    }

    private void Update()
    {
        float time = Time.time;

        // 1. 체크포인트 깃발 게양 (하단 -> 꼭대기 슬라이드 업) 및 실시간 천 웨이브 애니메이션
        if (markerType == E_StageMarkerType.Checkpoint)
        {
            float targetY = _isActivated ? FlagUpY : FlagDownY;
            float hoistVel = 0f;
            if (Mathf.Abs(_flagCurrentY - targetY) > 0.001f)
            {
                float speed = _isActivated ? 4.8f : 2.5f;
                float prevY = _flagCurrentY;
                _flagCurrentY = Mathf.MoveTowards(_flagCurrentY, targetY, Time.deltaTime * speed);
                if (Time.deltaTime > 0.0001f)
                {
                    hoistVel = (_flagCurrentY - prevY) / Time.deltaTime;
                }
                if (_flagHoistRoot != null)
                {
                    _flagHoistRoot.localPosition = new Vector3(0f, _flagCurrentY, 0f);
                }
            }

            UpdateFlagClothWave(Time.deltaTime, time, hoistVel);
        }

        // 2. 시작 지점 바닥 룬 은은한 호흡 펄스
        if (markerType == E_StageMarkerType.Start && _floorRuneRenderers.Count > 0)
        {
            float pulse = 0.85f + Mathf.Sin(time * 2.4f) * 0.25f;
            Color pulseEmission = StartBaseColor * pulse;
            foreach (var rend in _floorRuneRenderers)
            {
                if (rend != null)
                {
                    rend.GetPropertyBlock(_block);
                    _block.SetColor(EmissionColorId, pulseEmission);
                    rend.SetPropertyBlock(_block);
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (_labelBillboardRoot == null) return;

        if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled)
        {
            _cachedMainCam = Camera.main;
            if (_cachedMainCam == null && HQuarterViewCamera.I != null)
                _cachedMainCam = HQuarterViewCamera.I.GetComponent<Camera>();
        }

        if (_cachedMainCam != null)
            _labelBillboardRoot.rotation = _cachedMainCam.transform.rotation;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryActivate(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryActivate(other);
    }

    private void TryActivate(Collider other)
    {
        if (markerType != E_StageMarkerType.Checkpoint || _isActivated) return;

        var player = other.GetComponent<HPlatformerPlayer>();
        if (player == null) player = other.GetComponentInParent<HPlatformerPlayer>();
        if (player == null) return;

        // 덩굴에 매달려 스윙 중이거나 공중에서 스쳐 지나갈 때 다음 체크포인트가 미리 찍히지 않도록,
        // 반드시 체크포인트 발판 높이에 실제 착지(IsGrounded)한 경우에만 활성화합니다.
        if (player.IsDying || player.IsHangingOnVine || player.IsVineZipping || !player.IsGrounded)
            return;

        float footDeltaY = player.GetFootPosition().y - transform.position.y;
        if (footDeltaY < -0.65f || footDeltaY > 1.35f)
            return;

        _isActivated = true;
        player.SetStageCheckpoint(transform.position + Vector3.up * 0.15f);

        ApplyColors();

        HSoundMng.PlayEffect(SoundClipNames.CheckpointActivate);
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.0f);
            HQuarterViewCamera.I.TriggerShake(0.12f, 0.15f);
        }
        HVfxManager.PlayCheckpointActivateVfx(transform.position + Vector3.up * 1.2f);

        Debug.Log($"<color=cyan>[체크포인트]</color> '{name}' 활성화 — 깃발이 꼭대기로 게양됩니다!");
    }

    /// <summary>스테이지 재시작 시 체크포인트를 초기 상태로 되돌립니다.</summary>
    public void ResetMarker()
    {
        if (!_isActivated) return;

        _isActivated = false;
        ApplyColors();
    }

    private void EnsureBaseMaterials()
    {
        if (solidMaterial == null)
            solidMaterial = Resources.Load<Material>("Materials/M_DungeonAltar") ?? Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
        if (beamMaterial == null)
            beamMaterial = Resources.Load<Material>("Materials/M_TrapFireAdditive") ?? Resources.Load<Material>("Materials/MT_FootDustParticle");
    }

    private void BuildVisuals()
    {
        ClearFlagClothMesh();

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            // Destroy()는 프레임 끝까지 지연되므로 같은 프레임 스폰 레이캐스트에서 즉시 제외합니다.
            child.SetActive(false);
            Destroy(child);
        }

        _floorRuneRenderers.Clear();
        _flagClothRenderer = null;
        _poleFinialRenderer = null;
        _campfireEmberRenderer = null;
        _flagHoistRoot = null;
        _flagClothTransform = null;
        _labelBillboardRoot = null;
        _labelBadgeBg = null;
        _label = null;

        EnsureBaseMaterials();

        if (markerType == E_StageMarkerType.Goal)
        {
            // 결승점: 상단 깔끔한 GOAL 라벨 (특수문자 도형 제외)
            CreateLabel(5.0f, 4.2f, "GOAL");
            return;
        }

        if (markerType == E_StageMarkerType.Start)
        {
            // 시작 지점: 위에 아무것도 튀어나오지 않고 바닥에만 납작하게 깔린 깔끔한 룬 스타트 패드
            BuildCleanStartPad();
            return;
        }

        // 체크포인트: 게양되는 인터랙티브 깃발 (숲 테마 시 모닥불·나무 깃대 추가)
        BuildCheckpointFlag();
        if (useForestTheme) BuildForestCampfireHearth();
        CreateLabel(2.85f, 2.8f, "CHECKPOINT");
    }

    private void BuildForestCampfireHearth()
    {
        Material stoneMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_StoneDark") ?? solidMaterial;
        Material barkMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_BarkWarm") ?? solidMaterial;

        var hearth = new GameObject("ForestCampfireHearth");
        hearth.transform.SetParent(transform, false);
        hearth.transform.localPosition = new Vector3(-0.78f, 0f, 0.48f);

        for (int i = 0; i < 6; i++)
        {
            float ang = i * 60f * Mathf.Deg2Rad;
            var stone = CreateFlatDisk($"HearthStone_{i}", Vector3.zero, new Vector3(0.24f, 0.14f, 0.24f), stoneMat);
            stone.transform.SetParent(hearth.transform, false);
            stone.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.36f, 0.07f, Mathf.Sin(ang) * 0.36f);
        }

        for (int i = 0; i < 2; i++)
        {
            var log = CreateFlatCube($"CampLog_{i}", Vector3.zero, new Vector3(0.58f, 0.11f, 0.12f), barkMat);
            log.transform.SetParent(hearth.transform, false);
            log.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            log.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 32f : -36f, 8f);
        }

        var ember = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ember.name = "CampfireEmber";
        RemoveCollider(ember);
        ember.transform.SetParent(hearth.transform, false);
        ember.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        ember.transform.localScale = new Vector3(0.24f, 0.20f, 0.24f);
        _campfireEmberRenderer = ember.GetComponent<Renderer>();
        if (_campfireEmberRenderer != null)
        {
            _campfireEmberRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (solidMaterial != null) _campfireEmberRenderer.sharedMaterial = solidMaterial;
        }
    }

    /// <summary>
    /// [시작 지점] 바닥에만 납작하게 깔끔하게 밀착된 고대 황금 룬 스타트 패드
    /// (상공에 기둥, 텍스트, 큐브 등 거추장스러운 요소 일체 없음)
    /// </summary>
    private void BuildCleanStartPad()
    {
        var stoneMat = useForestTheme
            ? (Resources.Load<Material>("Materials/Forest/Palette/M_Forest_StoneDark") ?? solidMaterial)
            : (Resources.Load<Material>("Materials/M_DungeonAltar") ?? solidMaterial);

        // 1. 최하단 어두운 석재 베이스 원반 (지름 3.8m, 바닥 두께 0.02m)
        CreateFlatDisk("StartPad_Base", new Vector3(0f, 0.010f, 0f), new Vector3(3.8f, 0.020f, 3.8f), stoneMat);

        // 2. 황금 룬 테두리 링 (지름 3.3m, 바닥 두께 0.025m)
        var outerGoldRing = CreateFlatDisk("StartPad_GoldRing", new Vector3(0f, 0.013f, 0f), new Vector3(3.3f, 0.022f, 3.3f), solidMaterial);
        _floorRuneRenderers.Add(outerGoldRing.GetComponent<Renderer>());

        // 3. 내부 석재 안판 (지름 2.6m, 바닥 두께 0.028m)
        CreateFlatDisk("StartPad_InnerPlate", new Vector3(0f, 0.015f, 0f), new Vector3(2.6f, 0.024f, 2.6f), stoneMat);

        // 4. 중심 황금 룬 코어 원반 (지름 1.3m, 바닥 두께 0.032m)
        var centerCore = CreateFlatDisk("StartPad_CenterCore", new Vector3(0f, 0.018f, 0f), new Vector3(1.3f, 0.026f, 1.3f), solidMaterial);
        _floorRuneRenderers.Add(centerCore.GetComponent<Renderer>());

        // 5. 바닥 마법진 십자 룬 문양 (평평한 얇은 바)
        var crossH = CreateFlatCube("StartPad_RuneCrossH", new Vector3(0f, 0.020f, 0f), new Vector3(2.6f, 0.022f, 0.16f), solidMaterial);
        var crossV = CreateFlatCube("StartPad_RuneCrossV", new Vector3(0f, 0.020f, 0f), new Vector3(0.16f, 0.022f, 2.6f), solidMaterial);
        _floorRuneRenderers.Add(crossH.GetComponent<Renderer>());
        _floorRuneRenderers.Add(crossV.GetComponent<Renderer>());

        // 6. 4방향 룬 도트 (모서리 악센트)
        float dotDist = 1.05f;
        Vector3[] dotPositions = {
            new Vector3(dotDist, 0.022f, dotDist),
            new Vector3(-dotDist, 0.022f, dotDist),
            new Vector3(dotDist, 0.022f, -dotDist),
            new Vector3(-dotDist, 0.022f, -dotDist)
        };
        for (int i = 0; i < dotPositions.Length; i++)
        {
            var dot = CreateFlatDisk($"StartPad_Dot_{i}", dotPositions[i], new Vector3(0.25f, 0.022f, 0.25f), solidMaterial);
            _floorRuneRenderers.Add(dot.GetComponent<Renderer>());
        }
    }

    /// <summary>
    /// [체크포인트] 깃발이 아래에 내려가 있다가 도달 시 꼭대기로 게양되는 인터랙티브 깃발
    /// </summary>
    private void BuildCheckpointFlag()
    {
        var stoneMat = useForestTheme
            ? (Resources.Load<Material>("Materials/Forest/Palette/M_Forest_StoneDark") ?? solidMaterial)
            : (Resources.Load<Material>("Materials/M_DungeonAltar") ?? solidMaterial);
        var poleMat = useForestTheme
            ? (Resources.Load<Material>("Materials/Forest/Palette/M_Forest_BarkWarm") ?? solidMaterial)
            : solidMaterial;

        // 1. 바닥 깔끔한 마운트 패드 (직경 1.2m, 두께 0.03m)
        CreateFlatDisk("Checkpoint_BaseMount", new Vector3(0f, 0.015f, 0f), new Vector3(1.2f, 0.030f, 1.2f), stoneMat);

        // 깃대 고정 소켓
        var socket = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        socket.name = "PoleSocket";
        RemoveCollider(socket);
        socket.transform.SetParent(transform, false);
        socket.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        socket.transform.localScale = new Vector3(0.24f, 0.12f, 0.24f);
        var socketRend = socket.GetComponent<Renderer>();
        socketRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (solidMaterial != null) socketRend.sharedMaterial = solidMaterial;

        // 2. 세련된 깃대 (Pole: 높이 2.5m, 굵기 0.06m)
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "FlagPole";
        RemoveCollider(pole);
        pole.transform.SetParent(transform, false);
        pole.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        pole.transform.localScale = new Vector3(0.06f, 1.25f, 0.06f);
        var poleRend = pole.GetComponent<Renderer>();
        poleRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (poleMat != null) poleRend.sharedMaterial = poleMat;
        Paint(poleRend, useForestTheme ? new Color(0.48f, 0.35f, 0.24f, 1f) : PoleColor, (useForestTheme ? new Color(0.24f, 0.16f, 0.10f) : PoleColor) * 0.2f);

        // 3. 깃대 맨 꼭대기 황금 보주 캡 (Finial)
        var finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        finial.name = "PoleFinial";
        RemoveCollider(finial);
        finial.transform.SetParent(transform, false);
        finial.transform.localPosition = new Vector3(0f, 2.55f, 0f);
        finial.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
        _poleFinialRenderer = finial.GetComponent<Renderer>();
        _poleFinialRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (solidMaterial != null) _poleFinialRenderer.sharedMaterial = solidMaterial;

        // 4. 슬라이드 게양되는 깃발 루트 (초기 Y: FlagDownY)
        var hoistObj = new GameObject("FlagHoistRoot");
        hoistObj.transform.SetParent(transform, false);
        hoistObj.transform.localPosition = new Vector3(0f, _flagCurrentY, 0f);
        _flagHoistRoot = hoistObj.transform;

        // 깃대 연결 링 2개 (상단/하단 메탈 마운트 링)
        CreateHoistRing(hoistObj.transform, 0.36f);
        CreateHoistRing(hoistObj.transform, -0.36f);

        // 5. 깃발 천 (바람에 펄럭이는 버텍스 웨이브 적용 세분화 메쉬)
        var clothObj = new GameObject("FlagCloth");
        clothObj.transform.SetParent(hoistObj.transform, false);
        clothObj.transform.localPosition = new Vector3(0.038f, 0f, 0f); // 깃대 외곽에 밀착된 고정축
        _flagClothTransform = clothObj.transform;

        var meshFilter = clothObj.AddComponent<MeshFilter>();
        _flagClothMesh = CreateSwallowtailFlagMesh();
        meshFilter.sharedMesh = _flagClothMesh;
        UpdateFlagClothWave(0f, _flagPhaseOffset, 0f);

        _flagClothRenderer = clothObj.AddComponent<MeshRenderer>();
        _flagClothRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _flagClothRenderer.receiveShadows = false;
        if (solidMaterial != null) _flagClothRenderer.sharedMaterial = solidMaterial;
    }

    private void CreateHoistRing(Transform parent, float localY)
    {
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "HoistRing";
        RemoveCollider(ring);
        ring.transform.SetParent(parent, false);
        ring.transform.localPosition = new Vector3(0f, localY, 0f);
        ring.transform.localScale = new Vector3(0.10f, 0.035f, 0.10f);
        var r = ring.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (solidMaterial != null) r.sharedMaterial = solidMaterial;
        Paint(r, PoleColor, PoleColor * 0.3f);
    }

    private void ClearFlagClothMesh()
    {
        if (_flagClothMesh != null)
        {
            Destroy(_flagClothMesh);
            _flagClothMesh = null;
        }
        _flagRestVerts = null;
        _flagDeformedVerts = null;
        _flagNormU = null;
        _flagNormV = null;
        _flagSideVertexCount = 0;
    }

    /// <summary>
    /// 가로·세로 분할된 양면 중세 제비꼬리(Swallowtail) 천 메시 생성.
    /// 앞·뒷면 정점을 분리해 물결 변형 시 양면 음영과 법선이 자연스럽게 유지됩니다.
    /// </summary>
    private Mesh CreateSwallowtailFlagMesh()
    {
        int cols = FlagSegmentsX + 1;
        int rows = FlagSegmentsY + 1;
        _flagSideVertexCount = cols * rows;
        int totalVerts = _flagSideVertexCount * 2;

        _flagRestVerts = new Vector3[_flagSideVertexCount];
        _flagDeformedVerts = new Vector3[totalVerts];
        _flagNormU = new float[_flagSideVertexCount];
        _flagNormV = new float[_flagSideVertexCount];

        Vector2[] uvs = new Vector2[totalVerts];

        for (int iy = 0; iy < rows; iy++)
        {
            float vNorm = (float)iy / FlagSegmentsY;
            float v = vNorm * 2f - 1f;
            float rowLength = Mathf.Lerp(FlagWidthNotch, FlagWidthTip, Mathf.Abs(v));
            float y = v * FlagHalfHeight;

            for (int ix = 0; ix < cols; ix++)
            {
                float u = (float)ix / FlagSegmentsX;
                int idx = iy * cols + ix;
                Vector3 pos = new Vector3(u * rowLength, y, 0f);

                _flagRestVerts[idx] = pos;
                _flagDeformedVerts[idx] = pos;
                _flagDeformedVerts[idx + _flagSideVertexCount] = pos;
                _flagNormU[idx] = u;
                _flagNormV[idx] = v;

                Vector2 uv = new Vector2(u, vNorm);
                uvs[idx] = uv;
                uvs[idx + _flagSideVertexCount] = uv;
            }
        }

        int quadCount = FlagSegmentsX * FlagSegmentsY;
        int[] tris = new int[quadCount * 12];
        int t = 0;

        for (int iy = 0; iy < FlagSegmentsY; iy++)
        {
            for (int ix = 0; ix < FlagSegmentsX; ix++)
            {
                int a = iy * cols + ix;
                int b = a + 1;
                int c = a + cols;
                int d = c + 1;

                // 앞면 (-Z)
                tris[t++] = a;
                tris[t++] = c;
                tris[t++] = d;
                tris[t++] = a;
                tris[t++] = d;
                tris[t++] = b;

                // 뒷면 (+Z)
                int aBack = a + _flagSideVertexCount;
                int bBack = b + _flagSideVertexCount;
                int cBack = c + _flagSideVertexCount;
                int dBack = d + _flagSideVertexCount;
                tris[t++] = aBack;
                tris[t++] = dBack;
                tris[t++] = cBack;
                tris[t++] = aBack;
                tris[t++] = bBack;
                tris[t++] = dBack;
            }
        }

        var mesh = new Mesh();
        mesh.name = "SwallowtailFlag";
        mesh.MarkDynamic();
        mesh.vertices = _flagDeformedVerts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.bounds = new Bounds(new Vector3(0.6f, 0f, 0f), new Vector3(1.8f, 1.5f, 1.2f));
        return mesh;
    }

    private void UpdateFlagClothWave(float dt, float time, float hoistVel)
    {
        if (_flagClothMesh == null || _flagDeformedVerts == null || _flagSideVertexCount == 0) return;

        bool isHoisting = hoistVel > 0.05f;
        float targetSpeed = isHoisting ? 10.2f : (_isActivated ? 7.6f : 4.4f);
        float targetAmp = _isActivated ? 0.185f : 0.115f;
        float targetDroop = _isActivated ? 0.015f : 0.032f;

        if (dt > 0f)
        {
            // 위상을 연속 적분해 상태 전환 시에도 각도/주름이 툭 끊기지 않도록 유지
            _flagWaveSpeed = Mathf.MoveTowards(_flagWaveSpeed, targetSpeed, dt * 10f);
            _flagWaveAmplitude = Mathf.MoveTowards(_flagWaveAmplitude, targetAmp, dt * 0.45f);
            _flagDroop = Mathf.MoveTowards(_flagDroop, targetDroop, dt * 0.25f);
            _flagWavePhase += dt * _flagWaveSpeed;
        }

        // 화면 밖(다른 스테이지 등)의 깃발은 위상만 유지하고 메쉬 재계산/업로드를 건너뜀
        if (Mathf.Abs(hoistVel) <= 0.001f && _flagClothRenderer != null && !_flagClothRenderer.isVisible)
        {
            return;
        }

        if (dt > 0f && Application.isMobilePlatform && !isHoisting)
        {
            _mobileClothUploadAccum += dt;
            if (_mobileClothUploadAccum < 1f / 30f) return;
            _mobileClothUploadAccum = 0f;
        }

        float gust = 0.84f
                   + 0.16f * Mathf.Sin(time * 1.18f + _flagPhaseOffset)
                   + 0.09f * Mathf.Cos(time * 2.53f + _flagPhaseOffset * 0.7f);
        float hoistDrag = -Mathf.Clamp01(hoistVel / 4.8f) * 0.12f;

        int cols = FlagSegmentsX + 1;
        int rows = FlagSegmentsY + 1;

        for (int iy = 0; iy < rows; iy++)
        {
            int rowStart = iy * cols;
            Vector3 rowRoot = _flagRestVerts[rowStart];
            _flagDeformedVerts[rowStart] = rowRoot;
            _flagDeformedVerts[rowStart + _flagSideVertexCount] = rowRoot;

            for (int ix = 1; ix < cols; ix++)
            {
                int idx = rowStart + ix;
                float u = _flagNormU[idx];
                float v = _flagNormV[idx];
                Vector3 rest = _flagRestVerts[idx];

                // Unity Mathf.SmoothStep(a,b,t)는 값 보간이므로 t를 [0,1]로 정규화해 깃대 연결부만 0에서 매끄럽게 고정합니다.
                float pin = Mathf.Pow(u, 1.25f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.14f));

                float wPrimary = Mathf.Sin(u * 6.0f - _flagWavePhase);
                float wSecondary = Mathf.Sin(u * 10.2f - _flagWavePhase * 1.62f + v * 1.05f) * 0.30f;
                float wTipWhip = Mathf.Sin(u * 13.5f - _flagWavePhase * 2.15f - v * 1.15f) * (0.09f * u);
                float dz = pin * _flagWaveAmplitude * gust * (wPrimary + wSecondary + wTipWhip);

                float verticalWave = Mathf.Sin(u * 5.0f - _flagWavePhase * 0.91f + v * 0.65f + 1.1f) * (_flagWaveAmplitude * 0.18f * gust);
                float edgeFlutterY = Mathf.Cos(u * 9.5f - _flagWavePhase * 1.55f + v * 1.9f) * (_flagWaveAmplitude * 0.06f * u);
                float dy = pin * (-_flagDroop + hoistDrag + verticalWave + edgeFlutterY);

                float targetY = rest.y + dy;
                // 하강 대기 상태에서 석재 마운트(반경 0.6m)를 뚫지 않도록 가장자리 부근만 완만하게 띄워 줍니다.
                float mountFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rest.x - 0.55f) / 0.30f));
                float clearanceMinY = Mathf.Lerp(0.036f - _flagCurrentY, -10f, mountFade);
                if (targetY < clearanceMinY)
                {
                    targetY = clearanceMinY;
                }

                // 가로 세그먼트 길이를 보존해 펄럭일 때 천이 고무줄처럼 늘어나지 않게 보정
                Vector3 prevRest = _flagRestVerts[idx - 1];
                Vector3 prevDef = _flagDeformedVerts[idx - 1];
                float ds = rest.x - prevRest.x;
                float ddy = targetY - prevDef.y;
                float ddz = dz - prevDef.z;
                float dxSq = ds * ds - ddy * ddy - ddz * ddz;
                float dx = dxSq > 0.00001f ? Mathf.Sqrt(dxSq) : ds * 0.25f;

                Vector3 deformed = new Vector3(prevDef.x + dx, targetY, dz);
                _flagDeformedVerts[idx] = deformed;
                _flagDeformedVerts[idx + _flagSideVertexCount] = deformed;
            }
        }

        _flagClothMesh.vertices = _flagDeformedVerts;
        _flagClothMesh.RecalculateNormals();

        if (_flagClothTransform != null)
        {
            float veerScale = _isActivated ? 6.5f : 4.2f;
            float veerAngle = Mathf.Sin(time * 0.82f + _flagPhaseOffset) * veerScale
                            + Mathf.Cos(time * 1.41f + _flagPhaseOffset * 0.6f) * 2.2f;
            _flagClothTransform.localRotation = Quaternion.Euler(0f, veerAngle, 0f);
        }
    }

    private GameObject CreateFlatDisk(string diskName, Vector3 pos, Vector3 scale, Material mat)
    {
        var disk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disk.name = diskName;
        RemoveCollider(disk);
        disk.transform.SetParent(transform, false);
        disk.transform.localPosition = pos;
        disk.transform.localScale = scale;
        var r = disk.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (mat != null) r.sharedMaterial = mat;
        return disk;
    }

    private GameObject CreateFlatCube(string cubeName, Vector3 pos, Vector3 scale, Material mat)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = cubeName;
        RemoveCollider(cube);
        cube.transform.SetParent(transform, false);
        cube.transform.localPosition = pos;
        cube.transform.localScale = scale;
        var r = cube.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (mat != null) r.sharedMaterial = mat;
        return cube;
    }

    private void RemoveCollider(GameObject target)
    {
        var colliders = target.GetComponents<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            // Destroy()는 프레임 끝까지 지연되므로 같은 프레임 스폰/지면 레이캐스트에 걸리지 않게 즉시 끕니다.
            colliders[i].enabled = false;
            Destroy(colliders[i]);
        }
    }

    private void CreateLabel(float height, float fontSize, string defaultText)
    {
        var labelObj = new GameObject("Label", typeof(RectTransform), typeof(Canvas));
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(0f, height, 0f);
        _labelBillboardRoot = labelObj.transform;

        var canvas = labelObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 35;

        bool isGoal = markerType == E_StageMarkerType.Goal;
        var rootRect = labelObj.GetComponent<RectTransform>();
        rootRect.sizeDelta = isGoal ? new Vector2(180f, 38f) : new Vector2(196f, 36f);
        rootRect.localScale = Vector3.one * (isGoal ? 0.014f : 0.0115f);

        var bgObj = new GameObject("BadgeBg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        bgObj.transform.SetParent(labelObj.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        _labelBadgeBg = bgObj.GetComponent<UnityEngine.UI.Image>();
        var markerSpr = Resources.Load<Sprite>("UI/Tutorial/Tut_WorldMarker_Badge") ?? Resources.Load<Sprite>("UI/Tutorial/Tut_TargetBadge_Bg");
        if (markerSpr != null)
        {
            _labelBadgeBg.sprite = markerSpr;
            _labelBadgeBg.type = UnityEngine.UI.Image.Type.Sliced;
            _labelBadgeBg.color = Color.white;
        }
        else
        {
            _labelBadgeBg.color = new Color(0.07f, 0.05f, 0.11f, 0.94f);
        }
        _labelBadgeBg.raycastTarget = false;

        var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(bgObj.transform, false);
        var tr = txtObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(14f, 4f);
        tr.offsetMax = new Vector2(-14f, -4f);

        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 12f;
        tmp.fontSizeMax = isGoal ? 17.5f : 15f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 3f;
        tmp.text = string.IsNullOrEmpty(labelText) ? defaultText : labelText;
        tmp.raycastTarget = false;

        TMP_FontAsset font = fontAsset;
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (font != null) tmp.font = font;

        _label = tmp;
    }

    private void ApplyColors()
    {
        if (markerType == E_StageMarkerType.Start)
        {
            // 시작 지점 바닥 룬 색상
            foreach (var rend in _floorRuneRenderers)
            {
                if (rend != null) Paint(rend, StartBaseColor, StartBaseColor * 0.9f);
            }
            return;
        }

        if (markerType == E_StageMarkerType.Goal)
        {
            if (_label != null)
            {
                _label.text = string.IsNullOrEmpty(labelText) ? "GOAL" : labelText;
                _label.color = GoalColor;
            }
            if (_labelBadgeBg != null)
            {
                _labelBadgeBg.color = Color.white;
            }
            return;
        }

        // 체크포인트 깃발
        Color clothColor = _isActivated ? FlagActiveClothColor : FlagIdleClothColor;
        float clothEmission = _isActivated ? 1.6f : 0.2f;

        if (_flagClothRenderer != null)
        {
            Paint(_flagClothRenderer, clothColor, clothColor * clothEmission);
        }

        if (_poleFinialRenderer != null)
        {
            Color finialColor = _isActivated ? FlagActiveClothColor : new Color(0.85f, 0.75f, 0.25f, 1f);
            Paint(_poleFinialRenderer, finialColor, finialColor * (_isActivated ? 1.8f : 0.4f));
        }

        if (_campfireEmberRenderer != null)
        {
            Color emberCol = _isActivated ? new Color(0.95f, 0.62f, 0.26f, 1f) : new Color(0.32f, 0.24f, 0.22f, 1f);
            Color emberEmit = _isActivated ? new Color(0.92f, 0.48f, 0.16f, 1f) * 1.35f : Color.black;
            Paint(_campfireEmberRenderer, emberCol, emberEmit);
        }

        if (_label != null)
        {
            _label.text = string.IsNullOrEmpty(labelText) ? "CHECKPOINT" : labelText;
            _label.color = _isActivated ? FlagActiveClothColor : new Color(0.86f, 0.80f, 0.68f, 0.92f);
        }
        if (_labelBadgeBg != null)
        {
            _labelBadgeBg.color = _isActivated ? new Color(0.75f, 1.0f, 0.92f, 1f) : Color.white;
        }
    }

    private void Paint(Renderer rend, Color color, Color emission)
    {
        rend.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, color);
        _block.SetColor(ColorId, color);
        _block.SetColor(EmissionColorId, emission);
        rend.SetPropertyBlock(_block);
    }
}
