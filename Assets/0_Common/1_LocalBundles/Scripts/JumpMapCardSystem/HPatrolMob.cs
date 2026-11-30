using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [고품질 순찰 몹 & 스톰프 연쇄 도약 기믹]
/// - 발판 위를 순찰하며 걸음걸이 바운스 및 발 스윙 모션을 수행합니다.
/// - 위에서 밟아 처치(Stomp)하면 쫀득한 압축(Squash) 애니메이션과 함께 3D 충격파·스타버스트 이펙트가 터지며,
///   플레이어가 높이 튕겨 오름과 동시에 [공중 추가 점프(Double Jump) 1회]가 즉시 충전되어 연쇄 공중 기동이 가능합니다.
/// </summary>
public class HPatrolMob : HStageObject
{
    [Header("[순찰]")]
    [Tooltip("원점에서 좌우(월드 X축)로 움직이는 거리(m). 발판 폭을 넘으면 시작 시 자동으로 줄어듭니다.")]
    public float patrolRange = 1.6f;
    public float patrolSpeed = 1.4f;
    [Tooltip("여러 마리를 놓을 때 서로 위치가 어긋나도록 주는 시작 위상(초)")]
    public float timeOffset = 0f;
    [Tooltip("발판 가장자리로부터 확보할 최소 여유 거리(m). 순찰 반경은 (발판 반폭 - 이 값)을 넘지 않습니다.")]
    public float edgeMargin = 0.5f;

    [Header("[전투 및 스톰프 도약]")]
    [Tooltip("플레이어 감지 및 스톰프 트리거 반경")]
    public float contactRadius = 0.65f;
    [Tooltip("밟아서 처치했을 때 플레이어가 튕겨 오르는 힘")]
    public float stompBounce = 13.0f;
    public Color bodyColor = new Color(0.82f, 0.18f, 0.26f, 1f);
    public enum E_MobVisualStyle
    {
        DungeonArmor,
        ForestShroom,
        ForestSpriggan,
        ForestGolem
    }

    [Header("[몬스터 3D 외형 스타일]")]
    public E_MobVisualStyle visualStyle = E_MobVisualStyle.DungeonArmor;

    [Header("[챕터/스테이지 커스텀 팔레트]")]
    public bool useCustomAccentColors = false;
    public Color armorColor = new Color(0.16f, 0.17f, 0.22f, 1f);
    public Color hornColor = new Color(0.95f, 0.76f, 0.22f, 1f);
    public Color eyeColor = new Color(1.0f, 0.92f, 0.25f, 1f);

    private Vector3 _worldOrigin;
    private Vector3 _worldAxis;
    private PuzzleInteractableObject _ridePlatform;
    private Vector3 _localOrigin;
    private Vector3 _localAxis;
    private bool _hasRidePlatform;
    private float _bindSearchTimer;
    private float _nextBindRetryTime;
    private float _clampSearchTimer;
    private float _nextClampRetryTime;
    private const float BindRetryInterval = 0.2f;

    private Transform _visualRoot;
    private Transform _bodyMesh;
    private Transform _footL;
    private Transform _footR;
    private Renderer _coreBodyRenderer;
    private readonly System.Collections.Generic.List<Renderer> _armorRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> _hornBaseRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> _hornTipRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> _eyeRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> _pupilRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Renderer> _fangRenderers = new System.Collections.Generic.List<Renderer>();
    private Renderer _crestRenderer;
    private Collider _contact;
    private bool _isDefeated;
    private float _lastX;
    private Coroutine _defeatRoutine;

    public static event Action<HPatrolMob> OnAnyMobDefeated;
    public bool IsDefeated => _isDefeated;

    private float _effectiveRange;
    private bool _rangeClamped;
    private static Material _sharedMobSolidMaterial;

    protected override void EnsureBaseMaterials()
    {
        if (solidMaterial == null ||
            solidMaterial.name.Contains("M_DungeonBrickPlatform") ||
            solidMaterial.name.Contains("MT_StageMarker") ||
            !solidMaterial.HasProperty("_BaseColor"))
        {
            solidMaterial = GetOrCreateMobSolidMaterial();
        }
        base.EnsureBaseMaterials();
    }

    private static Material GetOrCreateMobSolidMaterial()
    {
        if (_sharedMobSolidMaterial != null)
            return _sharedMobSolidMaterial;

        Material template = Resources.Load<Material>("Materials/M_DungeonAltar");
        Material mat;
        if (template != null)
        {
            mat = new Material(template);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
        }

        mat.name = "M_PatrolMob_Solid_Runtime";
        mat.hideFlags = HideFlags.DontSave;
        mat.enableInstancing = true;

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.26f);

        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor"))
            mat.SetColor("_EmissionColor", Color.black);

        _sharedMobSolidMaterial = mat;
        return _sharedMobSolidMaterial;
    }

    private void Awake()
    {
        // 순찰은 항상 월드 X축(가로) 단순 왕복. 배치 회전(Z/대각선)은 무시하고 정면 회전을 초기화합니다.
        transform.rotation = Quaternion.identity;
        _worldOrigin = transform.position;
        _worldAxis = Vector3.right;
        _effectiveRange = Mathf.Max(0.5f, patrolRange);
        TryBindRidePlatform();

        BuildMonsterVisual();

        var contact = gameObject.AddComponent<SphereCollider>();
        contact.isTrigger = true;
        contact.radius = Mathf.Max(contactRadius, 0.80f);
        contact.center = new Vector3(0f, 0.60f, 0f);
        _contact = contact;
    }

    private void BuildMonsterVisual()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var ch = transform.GetChild(i).gameObject;
            if (ch.name == "Visual")
            {
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }
        }

        _visualRoot = new GameObject("Visual").transform;
        _visualRoot.SetParent(transform, false);
        _visualRoot.localScale = Vector3.one;

        _armorRenderers.Clear();
        _hornBaseRenderers.Clear();
        _hornTipRenderers.Clear();
        _eyeRenderers.Clear();
        _pupilRenderers.Clear();
        _fangRenderers.Clear();
        _crestRenderer = null;

        // 1. 몸통 그룹 (보행 시 젤리/갑옷 탄성 스쿼시 적용 대상)
        var bodyGroup = new GameObject("BodyGroup").transform;
        bodyGroup.SetParent(_visualRoot, false);
        bodyGroup.localPosition = new Vector3(0f, 0.52f, 0f);
        _bodyMesh = bodyGroup;

        if (visualStyle == E_MobVisualStyle.ForestShroom)
        {
            BuildForestShroomVisual(bodyGroup);
        }
        else if (visualStyle == E_MobVisualStyle.ForestSpriggan)
        {
            BuildForestSprigganVisual(bodyGroup);
        }
        else if (visualStyle == E_MobVisualStyle.ForestGolem)
        {
            BuildForestGolemVisual(bodyGroup);
        }
        else
        {
            BuildDungeonArmorVisual(bodyGroup);
        }

        // 2. 좌/우 발 (순찰 보행 시 교차 스윙 모션 적용)
        Vector3 footScale = visualStyle == E_MobVisualStyle.ForestGolem
            ? new Vector3(0.38f, 0.24f, 0.48f)
            : new Vector3(0.32f, 0.22f, 0.44f);
        PrimitiveType footPrim = visualStyle == E_MobVisualStyle.ForestGolem ? PrimitiveType.Cube : PrimitiveType.Sphere;
        var footLObj = CreatePart(footPrim, "FootL", _visualRoot, new Vector3(-0.26f, 0.12f, 0.04f), footScale, false);
        _armorRenderers.Add(footLObj);
        _footL = footLObj.transform;

        var footRObj = CreatePart(footPrim, "FootR", _visualRoot, new Vector3(0.26f, 0.12f, 0.04f), footScale, false);
        _armorRenderers.Add(footRObj);
        _footR = footRObj.transform;

        ApplyVisualColors();
    }

    private void BuildDungeonArmorVisual(Transform bodyGroup)
    {
        _coreBodyRenderer = CreatePart(PrimitiveType.Sphere, "BodyCore", bodyGroup, Vector3.zero, new Vector3(1.02f, 0.88f, 0.98f), false);

        var helmet = CreatePart(PrimitiveType.Sphere, "ArmorHelm", bodyGroup, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.94f, 0.52f, 0.92f), false);
        _armorRenderers.Add(helmet);

        _crestRenderer = CreatePart(PrimitiveType.Cube, "HelmCrest", bodyGroup, new Vector3(0f, 0.46f, -0.04f), new Vector3(0.12f, 0.22f, 0.52f), false);

        for (int side = -1; side <= 1; side += 2)
        {
            var hornBase = CreatePart(PrimitiveType.Cylinder, "HornBase", bodyGroup, new Vector3(0.34f * side, 0.38f, 0.04f), new Vector3(0.14f, 0.18f, 0.14f), false);
            hornBase.transform.localRotation = Quaternion.Euler(-15f, 0f, -38f * side);
            _hornBaseRenderers.Add(hornBase);

            var hornTip = CreatePart(PrimitiveType.Cylinder, "HornTip", bodyGroup, new Vector3(0.46f * side, 0.52f, 0.08f), new Vector3(0.08f, 0.15f, 0.08f), false);
            hornTip.transform.localRotation = Quaternion.Euler(-22f, 0f, -20f * side);
            _hornTipRenderers.Add(hornTip);

            AddFaceFeatures(bodyGroup, side, eyeY: 0.08f, eyeZ: 0.40f, addFangs: true);
        }
    }

    private void BuildForestShroomVisual(Transform bodyGroup)
    {
        // 포동포동한 버섯 줄기 몸통 + 넓은 둥근 버섯 갓 + 크림색 반점
        _coreBodyRenderer = CreatePart(PrimitiveType.Cylinder, "ShroomStem", bodyGroup, new Vector3(0f, -0.04f, 0f), new Vector3(0.76f, 0.36f, 0.76f), false);
        var cap = CreatePart(PrimitiveType.Sphere, "ShroomCap", bodyGroup, new Vector3(0f, 0.32f, -0.02f), new Vector3(1.36f, 0.54f, 1.32f), false);
        _armorRenderers.Add(cap);

        var capRim = CreatePart(PrimitiveType.Cylinder, "ShroomCapRim", bodyGroup, new Vector3(0f, 0.18f, -0.02f), new Vector3(1.24f, 0.05f, 1.24f), false);
        _crestRenderer = capRim;

        Vector3[] spots =
        {
            new Vector3(-0.34f, 0.48f, 0.24f),
            new Vector3(0.32f, 0.49f, 0.20f),
            new Vector3(0f, 0.56f, -0.18f),
            new Vector3(-0.24f, 0.44f, -0.34f),
            new Vector3(0.28f, 0.45f, -0.30f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var spot = CreatePart(PrimitiveType.Sphere, $"CapSpot_{i}", bodyGroup, spots[i], new Vector3(0.22f, 0.12f, 0.22f), false);
            _hornTipRenderers.Add(spot);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            var leafEar = CreatePart(PrimitiveType.Cube, "LeafCollar", bodyGroup, new Vector3(0.36f * side, 0.08f, 0.04f), new Vector3(0.22f, 0.06f, 0.32f), false);
            leafEar.transform.localRotation = Quaternion.Euler(0f, 0f, -24f * side);
            _hornBaseRenderers.Add(leafEar);
            AddFaceFeatures(bodyGroup, side, eyeY: -0.02f, eyeZ: 0.36f, addFangs: false);
        }
    }

    private void BuildForestSprigganVisual(Transform bodyGroup)
    {
        // 나무정령(스프리건): 나무껍질 몸통 + 나뭇잎 망토 + 양쪽 사슴뿔 가지
        _coreBodyRenderer = CreatePart(PrimitiveType.Sphere, "BarkTorso", bodyGroup, Vector3.zero, new Vector3(0.88f, 0.94f, 0.84f), false);
        var leafHood = CreatePart(PrimitiveType.Sphere, "LeafCrown", bodyGroup, new Vector3(0f, 0.28f, -0.06f), new Vector3(0.96f, 0.42f, 0.92f), false);
        _crestRenderer = leafHood;

        for (int side = -1; side <= 1; side += 2)
        {
            var mantle = CreatePart(PrimitiveType.Cube, "LeafMantle", bodyGroup, new Vector3(0.42f * side, 0.10f, 0f), new Vector3(0.24f, 0.28f, 0.48f), false);
            mantle.transform.localRotation = Quaternion.Euler(0f, 0f, -18f * side);
            _armorRenderers.Add(mantle);

            var branchMain = CreatePart(PrimitiveType.Cylinder, "AntlerMain", bodyGroup, new Vector3(0.28f * side, 0.48f, 0.02f), new Vector3(0.09f, 0.26f, 0.09f), false);
            branchMain.transform.localRotation = Quaternion.Euler(-8f, 0f, -32f * side);
            _hornBaseRenderers.Add(branchMain);

            var branchFork = CreatePart(PrimitiveType.Cylinder, "AntlerFork", bodyGroup, new Vector3(0.44f * side, 0.64f, 0.06f), new Vector3(0.06f, 0.16f, 0.06f), false);
            branchFork.transform.localRotation = Quaternion.Euler(12f, 0f, 22f * side);
            _hornTipRenderers.Add(branchFork);

            AddFaceFeatures(bodyGroup, side, eyeY: 0.08f, eyeZ: 0.38f, addFangs: false);
        }
    }

    private void BuildForestGolemVisual(Transform bodyGroup)
    {
        // 고대 이끼/호박 돌골렘: 각진 석조 몸통 + 거대한 바위 어깨 + 중앙 수정 왕관
        _coreBodyRenderer = CreatePart(PrimitiveType.Cube, "BoulderTorso", bodyGroup, new Vector3(0f, 0.04f, 0f), new Vector3(0.96f, 0.86f, 0.88f), false);
        var headSlab = CreatePart(PrimitiveType.Cube, "MossHead", bodyGroup, new Vector3(0f, 0.34f, -0.02f), new Vector3(0.84f, 0.34f, 0.82f), false);
        _armorRenderers.Add(headSlab);

        _crestRenderer = CreatePart(PrimitiveType.Cube, "RuneCrystal", bodyGroup, new Vector3(0f, 0.56f, 0.04f), new Vector3(0.24f, 0.28f, 0.24f), false);
        _crestRenderer.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

        for (int side = -1; side <= 1; side += 2)
        {
            var shoulder = CreatePart(PrimitiveType.Cube, "ShoulderRock", bodyGroup, new Vector3(0.56f * side, 0.16f, 0f), new Vector3(0.28f, 0.38f, 0.42f), false);
            shoulder.transform.localRotation = Quaternion.Euler(0f, 0f, -12f * side);
            _armorRenderers.Add(shoulder);

            var tusk = CreatePart(PrimitiveType.Cube, "CrystalHorn", bodyGroup, new Vector3(0.34f * side, 0.46f, 0.12f), new Vector3(0.11f, 0.22f, 0.11f), false);
            tusk.transform.localRotation = Quaternion.Euler(14f, 0f, -20f * side);
            _hornBaseRenderers.Add(tusk);

            AddFaceFeatures(bodyGroup, side, eyeY: 0.08f, eyeZ: 0.43f, addFangs: false);
        }
    }

    private void AddFaceFeatures(Transform bodyGroup, int side, float eyeY, float eyeZ, bool addFangs)
    {
        var eye = CreatePart(PrimitiveType.Sphere, "Eye", bodyGroup, new Vector3(0.21f * side, eyeY, eyeZ), new Vector3(0.22f, 0.18f, 0.14f), false);
        _eyeRenderers.Add(eye);

        var pupil = CreatePart(PrimitiveType.Sphere, "Pupil", bodyGroup, new Vector3(0.21f * side, eyeY, eyeZ + 0.07f), new Vector3(0.09f, 0.12f, 0.07f), false);
        _pupilRenderers.Add(pupil);

        var brow = CreatePart(PrimitiveType.Cube, "Brow", bodyGroup, new Vector3(0.21f * side, eyeY + 0.12f, eyeZ + 0.02f), new Vector3(0.24f, 0.05f, 0.07f), false);
        brow.transform.localRotation = Quaternion.Euler(0f, 0f, -18f * side);
        _armorRenderers.Add(brow);

        if (addFangs)
        {
            var fang = CreatePart(PrimitiveType.Cube, "Fang", bodyGroup, new Vector3(0.15f * side, eyeY - 0.22f, eyeZ + 0.04f), new Vector3(0.07f, 0.12f, 0.07f), false);
            fang.transform.localRotation = Quaternion.Euler(12f, 0f, 180f);
            _fangRenderers.Add(fang);
        }
    }

    private void ApplyVisualColors()
    {
        Color armorDark = useCustomAccentColors ? armorColor : new Color(0.16f, 0.17f, 0.22f, 1f);
        Color hornGold = useCustomAccentColors ? hornColor : new Color(0.95f, 0.76f, 0.22f, 1f);
        Color eyeGlow = useCustomAccentColors ? eyeColor : new Color(1.0f, 0.92f, 0.25f, 1f);
        Color pupilDark = new Color(0.06f, 0.04f, 0.05f, 1f);

        if (_coreBodyRenderer != null) Paint(_coreBodyRenderer, bodyColor, bodyColor * 0.32f);
        if (_crestRenderer != null) Paint(_crestRenderer, hornGold, hornGold * 0.45f);
        for (int i = 0; i < _armorRenderers.Count; i++) Paint(_armorRenderers[i], armorDark, Color.black);
        for (int i = 0; i < _hornBaseRenderers.Count; i++) Paint(_hornBaseRenderers[i], hornGold, hornGold * 0.35f);
        for (int i = 0; i < _hornTipRenderers.Count; i++) Paint(_hornTipRenderers[i], Color.white, hornGold * 0.5f);
        for (int i = 0; i < _eyeRenderers.Count; i++) Paint(_eyeRenderers[i], eyeGlow, eyeGlow * 1.2f);
        for (int i = 0; i < _pupilRenderers.Count; i++) Paint(_pupilRenderers[i], pupilDark, Color.black);
        for (int i = 0; i < _fangRenderers.Count; i++) Paint(_fangRenderers[i], Color.white, Color.black);
    }

    private void Start()
    {
        ClampRangeToGround();
    }

    /// <summary>
    /// 발밑 발판 콜라이더의 X 범위를 읽어 순찰 반경이 (반폭 - edgeMargin)을 넘지 않도록 줄입니다.
    /// </summary>
    private void ClampRangeToGround()
    {
        if (transform.position != Vector3.zero)
            _worldOrigin = transform.position;

        Physics.SyncTransforms();
        Vector3 probe = _worldOrigin + Vector3.up * 0.5f;
        if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 3.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            Bounds b = hit.collider.bounds;
            float roomLeft = _worldOrigin.x - b.min.x;
            float roomRight = b.max.x - _worldOrigin.x;
            float maxRange = Mathf.Min(roomLeft, roomRight) - Mathf.Max(0.2f, edgeMargin);
            if (maxRange > 0.4f)
            {
                _effectiveRange = Mathf.Clamp(patrolRange, 0.4f, maxRange);
            }
            else
            {
                _effectiveRange = Mathf.Max(0.5f, patrolRange);
            }
            _rangeClamped = true;
        }
        else
        {
            _effectiveRange = Mathf.Max(0.5f, patrolRange);
            _rangeClamped = false;
        }
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
        if (!_hasRidePlatform) _bindSearchTimer = 0f;
        _nextBindRetryTime = 0f;
        _clampSearchTimer = 0f;
        _nextClampRetryTime = 0f;
        if (transform.position != Vector3.zero) _worldOrigin = transform.position;
        _worldAxis = Vector3.right;
        if (_effectiveRange <= 0.001f) _effectiveRange = Mathf.Max(0.5f, patrolRange);
        _rangeClamped = false;
        ClampRangeToGround();
    }

    private void OnDisable()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
    }

    private void HandlePlayerRespawned()
    {
        ResetObject();
    }

    private void LateUpdate()
    {
        if (_visualRoot == null) return;

        if (_worldOrigin == Vector3.zero && transform.position != Vector3.zero)
            _worldOrigin = transform.position;
        if (_worldAxis == Vector3.zero)
            _worldAxis = Vector3.right;

        if (!_hasRidePlatform && _bindSearchTimer < 2f)
        {
            _bindSearchTimer += Time.deltaTime;
            if (_bindSearchTimer >= _nextBindRetryTime)
            {
                _nextBindRetryTime = _bindSearchTimer + BindRetryInterval;
                TryBindRidePlatform();
            }
        }

        if (!_rangeClamped && _clampSearchTimer < 2f)
        {
            _clampSearchTimer += Time.deltaTime;
            if (_clampSearchTimer >= _nextClampRetryTime)
            {
                _nextClampRetryTime = _clampSearchTimer + BindRetryInterval;
                ClampRangeToGround();
            }
        }
        if (_effectiveRange <= 0.001f) _effectiveRange = Mathf.Max(0.5f, patrolRange);

        float x = _lastX;
        if (!_isDefeated)
        {
            float range = _effectiveRange;
            float phase = (Time.time + timeOffset) * patrolSpeed / Mathf.Max(0.1f, range);
            x = range > 0.001f ? Mathf.Sin(phase) * range : 0f;

            float deltaX = x - _lastX;
            if (Mathf.Abs(deltaX) > 0.0001f)
            {
                Quaternion targetRot = Quaternion.Euler(0f, deltaX > 0f ? 90f : -90f, 0f);
                _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, targetRot, Time.deltaTime * 14f);
            }
            _lastX = x;

            // 보행 리듬 모션: 통통 튀는 몸통 스쿼시 & 좌우 발 교차 스윙
            float walkCycle = (Time.time + timeOffset) * (patrolSpeed * 6.5f);
            float stepSin = Mathf.Sin(walkCycle);
            float bounce = Mathf.Abs(stepSin);

            if (_bodyMesh != null)
            {
                float sqY = 1.0f + bounce * 0.12f - (1f - bounce) * 0.06f;
                float sqXZ = 1.0f - bounce * 0.06f + (1f - bounce) * 0.04f;
                _bodyMesh.localPosition = new Vector3(0f, 0.50f + bounce * 0.10f, 0f);
                _bodyMesh.localScale = new Vector3(sqXZ, sqY, sqXZ);
                _bodyMesh.localRotation = Quaternion.Euler(10f, 0f, stepSin * 5f);
            }

            if (_footL != null && _footR != null)
            {
                _footL.localPosition = new Vector3(-0.26f, 0.12f + Mathf.Max(0f, stepSin) * 0.10f, stepSin * 0.18f);
                _footR.localPosition = new Vector3(0.26f, 0.12f + Mathf.Max(0f, -stepSin) * 0.10f, -stepSin * 0.18f);
            }
        }

        Vector3 basePos = GetPatrolBase();
        Vector3 targetPos = basePos + GetPatrolAxis() * x;
        transform.position = targetPos;

        if (!_isDefeated && HPlatformerPlayer.I != null)
            EvaluatePlayerContact(HPlatformerPlayer.I);
    }

    private void TryBindRidePlatform()
    {
        if (_hasRidePlatform) return;

        Vector3 origin = _worldOrigin + Vector3.up * 0.25f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.2f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return;

        var platform = hit.collider.GetComponent<PuzzleInteractableObject>();
        if (platform == null) platform = hit.collider.GetComponentInParent<PuzzleInteractableObject>();
        if (platform == null) return;

        _ridePlatform = platform;
        _localOrigin = platform.transform.InverseTransformPoint(_worldOrigin);
        _localAxis = platform.transform.InverseTransformDirection(_worldAxis);
        _hasRidePlatform = true;
    }

    private Vector3 GetPatrolBase()
    {
        if (_hasRidePlatform && _ridePlatform != null)
            return _ridePlatform.transform.TransformPoint(_localOrigin);
        return _worldOrigin;
    }

    private Vector3 GetPatrolAxis()
    {
        if (_hasRidePlatform && _ridePlatform != null)
            return _ridePlatform.transform.TransformDirection(_localAxis);
        return _worldAxis;
    }

    private void OnTriggerEnter(Collider other)
    {
        ProcessPlayerCollision(other);
    }

    private void OnTriggerStay(Collider other)
    {
        ProcessPlayerCollision(other);
    }

    private void ProcessPlayerCollision(Collider other)
    {
        if (_isDefeated) return;
        if (!TryGetPlayer(other, out var player)) return;
        EvaluatePlayerContact(player);
    }

    private void EvaluatePlayerContact(HPlatformerPlayer player)
    {
        if (_isDefeated || player == null || player.IsDying) return;
        if (GameScene.I != null && GameScene.I.IsStageCleared) return;

        float scale = Mathf.Max(0.5f, transform.lossyScale.y);
        Vector3 mobPos = transform.position;
        Vector3 playerFoot = player.GetFootPosition();
        float playerRadius = player.ControllerRadius;

        float stompReachXZ = (Mathf.Max(contactRadius, 0.80f) * scale) + playerRadius;
        float dx = playerFoot.x - mobPos.x;
        float dz = playerFoot.z - mobPos.z;
        float horizSq = dx * dx + dz * dz;
        if (horizSq > stompReachXZ * stompReachXZ) return;

        float relativeFootY = (playerFoot.y - mobPos.y) / scale;
        const float stompMaxY = 1.28f;
        const float hurtMinY = -1.65f;
        if (relativeFootY > stompMaxY || relativeFootY < hurtMinY) return;

        float prevDeltaY = Mathf.Abs(player.PreviousFootY - playerFoot.y);
        float prevRelativeFootY = prevDeltaY <= 2.0f ? (player.PreviousFootY - mobPos.y) / scale : relativeFootY;
        float vy = player.Velocity.y;

        // 고속 낙하 시 1프레임 사이 발이 몸통 아래로 파고드는 터널링 보정
        float fallCompensation = vy < 0f ? (-vy * Mathf.Clamp(Time.deltaTime, 0.01f, 0.05f)) / scale : 0f;
        float effectiveFootY = Mathf.Max(relativeFootY, prevRelativeFootY, relativeFootY + Mathf.Min(fallCompensation, 0.45f));

        bool isAirborne = !player.IsGrounded;
        bool isDescendingOrApex = vy <= 2.2f;

        // 1) 스톰프 판정 우선: 사이드/어깨를 밟아도 밟기 의도(공중 하강·정점·단차 낙하·동시 연쇄)가 있으면 처치
        bool stompByDescent = isAirborne && isDescendingOrApex && effectiveFootY >= 0.15f;
        bool stompByHeadClearance = isAirborne && effectiveFootY >= 0.60f;
        bool stompFromLandingOrLedge = (effectiveFootY >= 0.35f && vy <= 0.8f)
                                       || (prevRelativeFootY >= 0.22f && vy <= 0f && relativeFootY >= 0.05f);
        bool stompChainBonus = player.IsInStompChainWindow && effectiveFootY >= 0.12f;

        if (stompByDescent || stompByHeadClearance || stompFromLandingOrLedge || stompChainBonus)
        {
            Defeat(player);
            return;
        }

        // 2) 스톰프 직후 짧은 무적(0.28초) 동안에는 인접한 다른 몹과 스쳐도 절대 사망하지 않음 ("같이 죽음" 방지)
        if (player.IsStompInvulnerable)
            return;

        // 3) 피격(사망) 판정: 시각 몸통(반지름 0.51m)보다 안쪽 코어에 정면/하단 충돌했을 때만 사망
        float hurtReachXZ = (Mathf.Min(contactRadius * 0.65f, 0.40f) * scale) + (playerRadius * 0.78f);
        const float hurtMaxY = 0.58f;
        if (horizSq <= hurtReachXZ * hurtReachXZ && relativeFootY < hurtMaxY)
        {
            KillPlayer(player, "몬스터와 충돌했습니다", HPlatformerPlayer.EDeathCause.Monster, transform.position);
        }
    }

    private void Defeat(HPlatformerPlayer player)
    {
        _isDefeated = true;
        if (_contact != null) _contact.enabled = false;

        HSoundMng.PlayEffect(SoundClipNames.MonsterStomp);
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.2f);
            HQuarterViewCamera.I.TriggerShake(0.15f, 0.16f);
        }

        // 1. 스톰프 무적·연쇄 윈도우 기록 + 순수 수직 반동(자동 유도 해제) + [공중 추가 점프 1회 즉시 부여]
        player.OnStompedMonster(0.28f);
        player.BounceFromMonsterStomp(stompBounce);
        player.GrantStompAirJump();

        // 2. 3D 충격파 링 & 스타버스트 타격 이펙트 폭발
        HVfxManager.PlayBounceVfx(transform.position + Vector3.up * 0.55f, isSuper: false, isPerfect: true);

        // 3. 납작하게 찌그러진 뒤 펑 터지는 스쿼시 처치 모션
        if (_defeatRoutine != null) StopCoroutine(_defeatRoutine);
        _defeatRoutine = StartCoroutine(CoDefeatSquashAnimation());

        OnAnyMobDefeated?.Invoke(this);
    }

    private IEnumerator CoDefeatSquashAnimation()
    {
        float duration = 0.18f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (_visualRoot != null)
            {
                float sxz = Mathf.Lerp(1.0f, 1.65f, t);
                float sy = Mathf.Lerp(1.0f, 0.12f, t);
                _visualRoot.localScale = new Vector3(sxz, sy, sxz);
            }
            yield return null;
        }

        if (_visualRoot != null)
        {
            _visualRoot.localScale = Vector3.one;
            _visualRoot.gameObject.SetActive(false);
        }
        _defeatRoutine = null;
    }

    public override void ResetObject()
    {
        if (_defeatRoutine != null)
        {
            StopCoroutine(_defeatRoutine);
            _defeatRoutine = null;
        }
        _isDefeated = false;
        if (_visualRoot != null)
        {
            _visualRoot.localScale = Vector3.one;
            _visualRoot.gameObject.SetActive(true);
        }
        if (_contact != null) _contact.enabled = true;
        _lastX = 0f;
        EnsureBaseMaterials();
        if (_visualRoot != null && solidMaterial != null)
        {
            var renderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].sharedMaterial != solidMaterial)
                    renderers[i].sharedMaterial = solidMaterial;
            }
        }
        ApplyVisualColors();
        if (transform.position != Vector3.zero) _worldOrigin = transform.position;
        _nextBindRetryTime = 0f;
        _clampSearchTimer = 0f;
        _nextClampRetryTime = 0f;
        _rangeClamped = false;
        ClampRangeToGround();
        transform.position = GetPatrolBase();
    }
}
