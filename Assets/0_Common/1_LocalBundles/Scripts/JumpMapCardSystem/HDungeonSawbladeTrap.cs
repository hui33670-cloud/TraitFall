using UnityEngine;

/// <summary>
/// 던전 회전 톱날 함정 컴포넌트.
/// 톱날을 고속 회전시키며, 하단 발판(PuzzleInteractableObject)에 밀착 연동되어
/// 발판의 부유(Float)·회전(Rotate)·확장(Scale)·바운스 스쿼시와 함께 작동합니다.
/// 플레이어와 접촉 시 치명상을 입히고 가시 사망 연출을 유발합니다.
/// </summary>
public class HDungeonSawbladeTrap : HStageObject
{
    [Header("[회전 속도]")]
    public float spinSpeed = 480f; // deg/sec
    public Vector3 spinAxis = new Vector3(0f, 0f, 1f);

    [Header("[선택적 순찰 이동]")]
    public bool enablePatrol = false;
    public Vector3 patrolAxis = Vector3.right;
    public float patrolDistance = 1.5f;
    public float patrolSpeed = 2.0f;

    [Header("[발판 연동]")]
    [Tooltip("하단 발판 상단 표면(bounds.max.y) 기준 톱날 중심 높이 오프셋")]
    public float surfaceEmbedOffset = 0.10f;
    [Tooltip("제2챕터 고대숲 전용 가시덩굴·나무바퀴 외형 적용 여부")]
    public bool useForestThornVisual = false;

    private Vector3 _startPos;
    private Transform _bladeVisual;
    private bool _hasStartPos;
    private float _spinAngle;

    private PuzzleInteractableObject _ridePlatform;
    private Collider _rideCollider;
    private Vector3 _initialPlatformPos;
    private Quaternion _initialPlatformRot;
    private Vector3 _initialPlatformScale;
    private Vector3 _localHorizOffset;
    private Vector3 _localPatrolAxis = Vector3.right;
    private const float BindRetryInterval = 0.2f;
    private static readonly System.Collections.Generic.List<PuzzleInteractableObject> SharedCandidateBuffer = new System.Collections.Generic.List<PuzzleInteractableObject>();
    private bool _hasRidePlatform;
    private float _bindSearchTimer;
    private float _nextBindRetryTime;
    private bool _hasCachedNonBoxBounds;
    private Vector3 _lastNonBoxPos;
    private Quaternion _lastNonBoxRot;
    private Vector3 _lastNonBoxScale;
    private float _cachedHalfX;
    private float _cachedHalfZ;
    private float _cachedTopY;

    /// <summary>이 톱니바퀴가 현재 올라타 연동 중인 하단 발판.</summary>
    public PuzzleInteractableObject RidePlatform => _ridePlatform;

    private void Awake()
    {
        EnsureStartPos();
        _bladeVisual = transform.Find("BladeVisual") ?? transform;
        if (useForestThornVisual) ApplyForestThornLook();
        TryBindRidePlatform();
    }

    private void ApplyForestThornLook()
    {
        if (_bladeVisual == null) return;
        Material barkMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_WoodDark") ?? solidMaterial;
        Material thornMat = Resources.Load<Material>("Materials/Forest/Palette/M_Forest_FoliageDeep") ?? barkMat;

        foreach (var r in _bladeVisual.GetComponentsInChildren<Renderer>(true))
        {
            if (r != null && barkMat != null) r.sharedMaterial = barkMat;
        }

        if (_bladeVisual.Find("ForestLogHub") == null)
        {
            var hub = CreatePart(PrimitiveType.Cylinder, "ForestLogHub", _bladeVisual, Vector3.zero, new Vector3(0.46f, 0.16f, 0.46f), false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (barkMat != null) hub.sharedMaterial = barkMat;

            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                var spike = CreatePart(PrimitiveType.Cylinder, $"ThornSpike_{i}", _bladeVisual,
                    new Vector3(Mathf.Cos(ang) * 0.56f, Mathf.Sin(ang) * 0.56f, 0f),
                    new Vector3(0.08f, 0.22f, 0.08f), false);
                spike.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f - 90f);
                if (thornMat != null) spike.sharedMaterial = thornMat;
            }
        }
    }

    private void OnEnable()
    {
        EnsureStartPos();
        _nextBindRetryTime = 0f;
        _hasCachedNonBoxBounds = false;
        if (!_hasRidePlatform)
        {
            _bindSearchTimer = 0f;
            TryBindRidePlatform();
        }
    }

    private void EnsureStartPos()
    {
        if (_hasStartPos) return;
        _startPos = transform.position;
        _hasStartPos = true;
    }

    private void TryBindRidePlatform()
    {
        if (_hasRidePlatform) return;

        Physics.SyncTransforms();
        PuzzleInteractableObject foundPlat = null;
        Collider foundCol = null;

        // 1. 톱날 위치 바로 아래 레이캐스트로 하단 발판 탐색
        Vector3 probeOrigin = _startPos + Vector3.up * 1.5f;
        if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit hit, 4.0f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var plat = hit.collider.GetComponent<PuzzleInteractableObject>()
                    ?? hit.collider.GetComponentInParent<PuzzleInteractableObject>();
            if (plat != null)
            {
                foundPlat = plat;
                foundCol = plat.GetComponent<Collider>() ?? hit.collider;
            }
        }

        // 2. 레이캐스트 폴백: 등록된 발판 및 같은 스테이지 형제 발판 중 수평 범위 안의 가장 가까운 발판 탐색
        if (foundPlat == null)
        {
            float bestScore = float.MaxValue;
            var candidates = SharedCandidateBuffer;
            candidates.Clear();
            candidates.AddRange(PuzzleInteractableObject.AllPlatforms);
            if (transform.parent != null)
            {
                for (int i = 0; i < transform.parent.childCount; i++)
                {
                    var p = transform.parent.GetChild(i).GetComponent<PuzzleInteractableObject>();
                    if (p != null && !candidates.Contains(p)) candidates.Add(p);
                }
            }

            foreach (var plat in candidates)
            {
                if (plat == null) continue;
                Transform pt = plat.transform;
                Vector3 halfExt = GetPlatformLocalHalfExtents(pt, plat.GetComponent<Collider>());
                Vector3 rel = pt.InverseTransformPoint(_startPos);
                // InverseTransformPoint는 이미 로컬 스케일로 나누므로 정규화된 로컬 halfExtent 기준 체크
                Vector3 localHalf = new Vector3(0.5f, 0.5f, 0.5f);
                var bc = plat.GetComponent<BoxCollider>();
                if (bc != null)
                {
                    rel -= bc.center;
                    localHalf = bc.size * 0.5f;
                }
                else
                {
                    rel = _startPos - pt.position;
                    localHalf = halfExt;
                }

                bool insideHoriz = bc != null
                    ? Mathf.Abs(rel.x) <= localHalf.x + 0.15f && Mathf.Abs(rel.z) <= localHalf.z + 0.15f
                    : Mathf.Abs(rel.x) <= halfExt.x + 0.5f && Mathf.Abs(rel.z) <= halfExt.z + 0.5f;
                if (!insideHoriz) continue;

                float platTop = pt.position.y + halfExt.y;
                float vertGap = _startPos.y - platTop;
                if (vertGap < -0.6f || vertGap > 2.5f) continue;

                float flatDist = Vector2.Distance(new Vector2(_startPos.x, _startPos.z), new Vector2(pt.position.x, pt.position.z));
                float score = flatDist + Mathf.Abs(vertGap);
                if (score < bestScore)
                {
                    bestScore = score;
                    foundPlat = plat;
                    foundCol = plat.GetComponent<Collider>();
                }
            }
            candidates.Clear();
        }

        if (foundPlat == null) return;

        _ridePlatform = foundPlat;
        _rideCollider = foundCol ?? foundPlat.GetComponent<Collider>();

        Transform platTr = _ridePlatform.transform;
        _initialPlatformPos = platTr.position;
        _initialPlatformRot = platTr.rotation;
        _initialPlatformScale = platTr.localScale;

        Vector3 worldDiff = _startPos - _initialPlatformPos;
        worldDiff.y = 0f;
        _localHorizOffset = Quaternion.Inverse(_initialPlatformRot) * worldDiff;

        Vector3 flatAxis = new Vector3(patrolAxis.x, 0f, patrolAxis.z);
        if (flatAxis.sqrMagnitude < 0.0001f) flatAxis = Vector3.right;
        flatAxis.Normalize();
        _localPatrolAxis = (Quaternion.Inverse(_initialPlatformRot) * flatAxis).normalized;
        if (_localPatrolAxis.sqrMagnitude < 0.0001f) _localPatrolAxis = Vector3.right;

        _hasCachedNonBoxBounds = false;
        _hasRidePlatform = true;
    }

    private void LateUpdate()
    {
        EnsureStartPos();
        if (_bladeVisual == null) _bladeVisual = transform.Find("BladeVisual") ?? transform;

        if (!_hasRidePlatform && _bindSearchTimer < 2f)
        {
            _bindSearchTimer += Time.deltaTime;
            if (_bindSearchTimer >= _nextBindRetryTime)
            {
                _nextBindRetryTime = _bindSearchTimer + BindRetryInterval;
                TryBindRidePlatform();
            }
        }

        _spinAngle = (_spinAngle + spinSpeed * Time.deltaTime) % 360f;
        float cycleTime = enablePatrol ? Time.time : 0f;
        UpdateSawTransform(cycleTime);
    }

    private void UpdateSawTransform(float cycleTime)
    {
        if (_hasRidePlatform && _ridePlatform != null)
        {
            Transform platTr = _ridePlatform.transform;
            Quaternion platRot = platTr.rotation;
            Vector3 scaleRatio = new Vector3(
                Mathf.Abs(_initialPlatformScale.x) > 0.0001f ? platTr.localScale.x / _initialPlatformScale.x : 1f,
                Mathf.Abs(_initialPlatformScale.y) > 0.0001f ? platTr.localScale.y / _initialPlatformScale.y : 1f,
                Mathf.Abs(_initialPlatformScale.z) > 0.0001f ? platTr.localScale.z / _initialPlatformScale.z : 1f
            );

            GetPlatformWorldExtentsAndTop(platTr, _rideCollider, out float halfX, out float halfZ, out float topY);

            Vector3 scaledLocalOffset = new Vector3(_localHorizOffset.x * scaleRatio.x, 0f, _localHorizOffset.z * scaleRatio.z);
            Vector3 worldAnchor = platTr.position + platRot * scaledLocalOffset;
            worldAnchor.y = topY + surfaceEmbedOffset;

            Vector3 worldAxis = platRot * _localPatrolAxis;
            worldAxis.y = 0f;
            if (worldAxis.sqrMagnitude < 0.0001f) worldAxis = Vector3.right;
            worldAxis.Normalize();

            float offsetDist = 0f;
            if (enablePatrol && patrolDistance > 0.05f && cycleTime != 0f)
            {
                float axisScale = new Vector3(_localPatrolAxis.x * scaleRatio.x, 0f, _localPatrolAxis.z * scaleRatio.z).magnitude;
                float desiredDist = patrolDistance * axisScale;

                float absLx = Mathf.Abs(_localPatrolAxis.x);
                float absLz = Mathf.Abs(_localPatrolAxis.z);
                float maxEdgeX = absLx > 0.001f ? halfX / absLx : float.MaxValue;
                float maxEdgeZ = absLz > 0.001f ? halfZ / absLz : float.MaxValue;
                float maxSafeDist = Mathf.Max(0f, Mathf.Min(maxEdgeX, maxEdgeZ) - 0.35f);

                float effectiveDist = Mathf.Min(desiredDist, maxSafeDist);
                offsetDist = Mathf.Sin(cycleTime * patrolSpeed) * effectiveDist;
            }

            transform.position = worldAnchor + worldAxis * offsetDist;
            ApplySawRotation(worldAxis);
            return;
        }

        Vector3 fallbackAxis = new Vector3(patrolAxis.x, 0f, patrolAxis.z);
        if (fallbackAxis.sqrMagnitude < 0.0001f) fallbackAxis = Vector3.right;
        fallbackAxis.Normalize();

        float fallbackOffset = (enablePatrol && patrolDistance > 0.05f && cycleTime != 0f)
            ? Mathf.Sin(cycleTime * patrolSpeed) * patrolDistance
            : 0f;
        transform.position = _startPos + fallbackAxis * fallbackOffset;
        ApplySawRotation(fallbackAxis);
    }

    private void ApplySawRotation(Vector3 worldAxis)
    {
        Vector3 normSpinAxis = spinAxis.sqrMagnitude > 0.0001f ? spinAxis.normalized : Vector3.forward;
        float yawDeg = Mathf.Atan2(-worldAxis.z, worldAxis.x) * Mathf.Rad2Deg;
        Quaternion alignRot = Quaternion.Euler(0f, yawDeg, 0f);
        Quaternion spinRot = Quaternion.AngleAxis(_spinAngle, normSpinAxis);

        if (_bladeVisual != null && _bladeVisual != transform)
        {
            transform.rotation = alignRot;
            _bladeVisual.localRotation = spinRot;
        }
        else
        {
            transform.rotation = alignRot * spinRot;
        }
    }

    private static Vector3 GetPlatformLocalHalfExtents(Transform platTr, Collider col)
    {
        if (col is BoxCollider bc)
        {
            return new Vector3(
                bc.size.x * 0.5f * Mathf.Abs(platTr.lossyScale.x),
                bc.size.y * 0.5f * Mathf.Abs(platTr.lossyScale.y),
                bc.size.z * 0.5f * Mathf.Abs(platTr.lossyScale.z));
        }
        return new Vector3(
            Mathf.Abs(platTr.lossyScale.x) * 0.5f,
            Mathf.Abs(platTr.lossyScale.y) * 0.5f,
            Mathf.Abs(platTr.lossyScale.z) * 0.5f);
    }

    private void GetPlatformWorldExtentsAndTop(Transform platTr, Collider col, out float halfX, out float halfZ, out float topY)
    {
        if (col is BoxCollider bc)
        {
            Vector3 absLossy = new Vector3(
                Mathf.Abs(platTr.lossyScale.x),
                Mathf.Abs(platTr.lossyScale.y),
                Mathf.Abs(platTr.lossyScale.z));
            halfX = bc.size.x * 0.5f * absLossy.x;
            halfZ = bc.size.z * 0.5f * absLossy.z;
            topY = platTr.TransformPoint(bc.center).y + bc.size.y * 0.5f * absLossy.y;
            return;
        }

        if (col != null)
        {
            Vector3 curPos = platTr.position;
            Quaternion curRot = platTr.rotation;
            Vector3 curScale = platTr.localScale;
            if (!_hasCachedNonBoxBounds ||
                (curPos - _lastNonBoxPos).sqrMagnitude > 1e-8f ||
                (curScale - _lastNonBoxScale).sqrMagnitude > 1e-8f ||
                Quaternion.Angle(curRot, _lastNonBoxRot) > 0.001f)
            {
                Physics.SyncTransforms();
                Bounds b = col.bounds;
                _cachedHalfX = b.extents.x;
                _cachedHalfZ = b.extents.z;
                _cachedTopY = b.max.y;
                _lastNonBoxPos = curPos;
                _lastNonBoxRot = curRot;
                _lastNonBoxScale = curScale;
                _hasCachedNonBoxBounds = true;
            }
            halfX = _cachedHalfX;
            halfZ = _cachedHalfZ;
            topY = _cachedTopY;
            return;
        }

        halfX = Mathf.Abs(platTr.lossyScale.x) * 0.5f;
        halfZ = Mathf.Abs(platTr.lossyScale.z) * 0.5f;
        topY = platTr.position.y + Mathf.Abs(platTr.lossyScale.y) * 0.5f;
    }

    private void OnTriggerEnter(Collider other)
    {
        CheckHit(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        CheckHit(other.gameObject);
    }

    private void CheckHit(GameObject hitObj)
    {
        var player = hitObj.GetComponent<HPlatformerPlayer>();
        if (player == null) player = hitObj.GetComponentInParent<HPlatformerPlayer>();

        if (player != null && !player.IsDying)
        {
            player.Die(HPlatformerPlayer.EDeathCause.Spike, "회전 톱날에 베였습니다", transform.position);
        }
    }

    public override void ResetObject()
    {
        base.ResetObject();
        EnsureStartPos();
        _spinAngle = 0f;
        _nextBindRetryTime = 0f;
        _hasCachedNonBoxBounds = false;
        if (!_hasRidePlatform)
            TryBindRidePlatform();
        UpdateSawTransform(0f);
    }
}
