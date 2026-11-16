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
    private TextMeshPro _label;
    private MaterialPropertyBlock _block;
    private bool _isActivated;

    // 체크포인트 깃발 인터랙션 관련
    private Transform _flagHoistRoot;
    private Transform _flagClothTransform;
    private float _flagCurrentY = 0.45f;
    private const float FlagDownY = 0.45f;
    private const float FlagUpY = 2.05f;

    public bool IsActivated => _isActivated;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _isActivated = false;
        _flagCurrentY = FlagDownY;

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

    private void Update()
    {
        float time = Time.time;

        // 1. 체크포인트 깃발 게양 (하단 -> 꼭대기 슬라이드 업) 애니메이션
        if (markerType == E_StageMarkerType.Checkpoint)
        {
            float targetY = _isActivated ? FlagUpY : FlagDownY;
            if (Mathf.Abs(_flagCurrentY - targetY) > 0.001f)
            {
                float speed = _isActivated ? 4.8f : 2.5f;
                _flagCurrentY = Mathf.MoveTowards(_flagCurrentY, targetY, Time.deltaTime * speed);
                if (_flagHoistRoot != null)
                {
                    _flagHoistRoot.localPosition = new Vector3(0f, _flagCurrentY, 0f);
                }
            }

            // 깃발 천 바람에 펄럭이는 애니메이션
            if (_flagClothTransform != null)
            {
                float flutterSpeed = _isActivated ? 8.5f : 3.0f;
                float flutterAngle = _isActivated ? 16.0f : 4.5f;
                float angle = Mathf.Sin(time * flutterSpeed) * flutterAngle;
                _flagClothTransform.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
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
        if (_label == null) return;

        Camera cam = Camera.main;
        if (cam == null && HQuarterViewCamera.I != null)
            cam = HQuarterViewCamera.I.GetComponent<Camera>();

        if (cam != null)
            _label.transform.rotation = cam.transform.rotation;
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
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }

        _floorRuneRenderers.Clear();
        _flagClothRenderer = null;
        _poleFinialRenderer = null;
        _flagHoistRoot = null;
        _flagClothTransform = null;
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

        // 체크포인트: 게양되는 인터랙티브 깃발 (특수문자 도형 제외, 단독 텍스트)
        BuildCheckpointFlag();
        CreateLabel(2.85f, 2.8f, "CHECKPOINT");
    }

    /// <summary>
    /// [시작 지점] 바닥에만 납작하게 깔끔하게 밀착된 고대 황금 룬 스타트 패드
    /// (상공에 기둥, 텍스트, 큐브 등 거추장스러운 요소 일체 없음)
    /// </summary>
    private void BuildCleanStartPad()
    {
        var stoneMat = Resources.Load<Material>("Materials/M_DungeonAltar") ?? solidMaterial;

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
        var stoneMat = Resources.Load<Material>("Materials/M_DungeonAltar") ?? solidMaterial;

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
        if (solidMaterial != null) poleRend.sharedMaterial = solidMaterial;
        Paint(poleRend, PoleColor, PoleColor * 0.2f);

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

        // 5. 깃발 천 (바람에 펄럭이는 회전 적용 트랜스폼)
        var clothObj = new GameObject("FlagCloth");
        clothObj.transform.SetParent(hoistObj.transform, false);
        clothObj.transform.localPosition = new Vector3(0.04f, 0f, 0f); // 깃대 바로 오른쪽에서 펄럭임
        _flagClothTransform = clothObj.transform;

        // 절차적 중세 제비꼬리 기사 배너(Swallowtail Banner) 메시 생성
        var meshFilter = clothObj.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = CreateSwallowtailFlagMesh();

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

    /// <summary>
    /// 세련된 중세 제비꼬리(Swallowtail) 양면 깃발 메시 생성
    /// </summary>
    private Mesh CreateSwallowtailFlagMesh()
    {
        var mesh = new Mesh();
        mesh.name = "SwallowtailFlag";

        // 폭 1.15m, 높이 0.84m의 양면 제비꼬리 배너
        Vector3[] verts = new Vector3[]
        {
            // 앞면 정점
            new Vector3(0f, 0.42f, 0f),       // 0: 좌상단
            new Vector3(0f, -0.42f, 0f),      // 1: 좌하단
            new Vector3(1.15f, 0.42f, 0f),    // 2: 우상단 꼬리
            new Vector3(1.15f, -0.42f, 0f),   // 3: 우하단 꼬리
            new Vector3(0.85f, 0.0f, 0f),     // 4: 안쪽으로 파인 꼬리 중앙
            // 뒷면 정점
            new Vector3(0f, 0.42f, 0f),       // 5
            new Vector3(0f, -0.42f, 0f),      // 6
            new Vector3(1.15f, 0.42f, 0f),    // 7
            new Vector3(1.15f, -0.42f, 0f),   // 8
            new Vector3(0.85f, 0.0f, 0f),     // 9
        };

        int[] tris = new int[]
        {
            // 앞면
            0, 2, 4,
            0, 4, 1,
            1, 4, 3,
            // 뒷면
            5, 9, 7,
            5, 6, 9,
            6, 8, 9
        };

        Vector2[] uvs = new Vector2[]
        {
            new Vector2(0f, 1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0.74f, 0.5f),

            new Vector2(0f, 1f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0.74f, 0.5f),
        };

        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.uv = uvs;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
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
        var col = target.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    private void CreateLabel(float height, float fontSize, string defaultText)
    {
        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(0f, height, 0f);

        _label = labelObj.AddComponent<TextMeshPro>();
        _label.alignment = TextAlignmentOptions.Center;
        _label.fontSize = fontSize;
        _label.fontStyle = FontStyles.Bold;
        _label.text = string.IsNullOrEmpty(labelText) ? defaultText : labelText;

        // 게임 메인 표준 폰트 적용 (인스펙터 지정 > Malgun_Clean_SDF > Oswald_Bold_SDF > Maplestory Bold SDF)
        TMP_FontAsset font = fontAsset;
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");

        if (font != null)
        {
            _label.font = font;
            if (font.material != null)
            {
                _label.fontSharedMaterial = font.material;
            }
        }

        // 시인성을 위한 깔끔한 블랙 아웃라인
        _label.outlineWidth = 0.22f;
        _label.outlineColor = new Color32(0, 0, 0, 220);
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

        if (_label != null)
        {
            // 특수문자 도형을 완전히 제거하고 깔끔하게 텍스트만 표시
            _label.text = string.IsNullOrEmpty(labelText) ? "CHECKPOINT" : labelText;
            _label.color = _isActivated ? FlagActiveClothColor : new Color(0.70f, 0.78f, 0.88f, 0.85f);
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
