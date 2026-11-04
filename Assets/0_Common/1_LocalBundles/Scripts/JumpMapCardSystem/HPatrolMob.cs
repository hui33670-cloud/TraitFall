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
    [Tooltip("원점에서 좌우로 움직이는 거리(m)")]
    public float patrolRange = 1.6f;
    public float patrolSpeed = 1.4f;
    [Tooltip("여러 마리를 놓을 때 서로 위치가 어긋나도록 주는 시작 위상(초)")]
    public float timeOffset = 0f;

    [Header("[전투 및 스톰프 도약]")]
    public float contactRadius = 0.78f;
    [Tooltip("밟아서 처치했을 때 플레이어가 튕겨 오르는 힘")]
    public float stompBounce = 12.5f;
    public Color bodyColor = new Color(0.82f, 0.18f, 0.26f, 1f);

    private Vector3 _worldOrigin;
    private Vector3 _worldAxis;
    private PuzzleInteractableObject _ridePlatform;
    private Vector3 _localOrigin;
    private Vector3 _localAxis;
    private bool _hasRidePlatform;
    private float _bindSearchTimer;

    private Transform _visualRoot;
    private Transform _bodyMesh;
    private Transform _footL;
    private Transform _footR;
    private Collider _contact;
    private bool _isDefeated;
    private float _lastX;
    private Coroutine _defeatRoutine;

    private void Awake()
    {
        _worldOrigin = transform.position;
        _worldAxis = transform.right;
        TryBindRidePlatform();

        BuildMonsterVisual();

        var contact = gameObject.AddComponent<SphereCollider>();
        contact.isTrigger = true;
        contact.radius = contactRadius;
        contact.center = new Vector3(0f, 0.55f, 0f);
        _contact = contact;
    }

    private void BuildMonsterVisual()
    {
        _visualRoot = new GameObject("Visual").transform;
        _visualRoot.SetParent(transform, false);

        Color armorDark = new Color(0.16f, 0.17f, 0.22f, 1f);
        Color hornGold = new Color(0.95f, 0.76f, 0.22f, 1f);
        Color eyeGlow = new Color(1.0f, 0.92f, 0.25f, 1f);
        Color pupilDark = new Color(0.06f, 0.04f, 0.05f, 1f);

        // 1. 몸통 그룹 (보행 시 젤리/갑옷 탄성 스쿼시 적용 대상)
        var bodyGroup = new GameObject("BodyGroup").transform;
        bodyGroup.SetParent(_visualRoot, false);
        bodyGroup.localPosition = new Vector3(0f, 0.52f, 0f);
        _bodyMesh = bodyGroup;

        var coreBody = CreatePart(PrimitiveType.Sphere, "BodyCore", bodyGroup, Vector3.zero, new Vector3(1.02f, 0.88f, 0.98f), false);
        Paint(coreBody, bodyColor, bodyColor * 0.32f);

        // 상단 다크 아이언 투구 & 어깨 갑옷 테두리
        var helmet = CreatePart(PrimitiveType.Sphere, "ArmorHelm", bodyGroup, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.94f, 0.52f, 0.92f), false);
        Paint(helmet, armorDark, Color.black);

        var crest = CreatePart(PrimitiveType.Cube, "HelmCrest", bodyGroup, new Vector3(0f, 0.46f, -0.04f), new Vector3(0.12f, 0.22f, 0.52f), false);
        Paint(crest, hornGold, hornGold * 0.45f);

        // 양쪽 뿔(Horns) & 발광 눈(Eyes) & 송곳니(Fangs)
        for (int side = -1; side <= 1; side += 2)
        {
            var hornBase = CreatePart(PrimitiveType.Cylinder, "HornBase", bodyGroup, new Vector3(0.34f * side, 0.38f, 0.04f), new Vector3(0.14f, 0.18f, 0.14f), false);
            hornBase.transform.localRotation = Quaternion.Euler(-15f, 0f, -38f * side);
            Paint(hornBase, hornGold, hornGold * 0.35f);

            var hornTip = CreatePart(PrimitiveType.Cylinder, "HornTip", bodyGroup, new Vector3(0.46f * side, 0.52f, 0.08f), new Vector3(0.08f, 0.15f, 0.08f), false);
            hornTip.transform.localRotation = Quaternion.Euler(-22f, 0f, -20f * side);
            Paint(hornTip, Color.white, hornGold * 0.5f);

            var eye = CreatePart(PrimitiveType.Sphere, "Eye", bodyGroup, new Vector3(0.22f * side, 0.08f, 0.40f), new Vector3(0.24f, 0.20f, 0.16f), false);
            Paint(eye, eyeGlow, eyeGlow * 1.2f);

            var pupil = CreatePart(PrimitiveType.Sphere, "Pupil", bodyGroup, new Vector3(0.22f * side, 0.08f, 0.48f), new Vector3(0.10f, 0.14f, 0.08f), false);
            Paint(pupil, pupilDark, Color.black);

            var brow = CreatePart(PrimitiveType.Cube, "Brow", bodyGroup, new Vector3(0.22f * side, 0.21f, 0.43f), new Vector3(0.28f, 0.055f, 0.08f), false);
            brow.transform.localRotation = Quaternion.Euler(0f, 0f, -24f * side);
            Paint(brow, armorDark, Color.black);

            var fang = CreatePart(PrimitiveType.Cube, "Fang", bodyGroup, new Vector3(0.15f * side, -0.14f, 0.44f), new Vector3(0.07f, 0.12f, 0.07f), false);
            fang.transform.localRotation = Quaternion.Euler(12f, 0f, 180f);
            Paint(fang, Color.white, Color.black);
        }

        // 2. 좌/우 발 (순찰 보행 시 교차 스윙 모션 적용)
        var footLObj = CreatePart(PrimitiveType.Sphere, "FootL", _visualRoot, new Vector3(-0.26f, 0.12f, 0.04f), new Vector3(0.32f, 0.22f, 0.44f), false);
        Paint(footLObj, armorDark, Color.black);
        _footL = footLObj.transform;

        var footRObj = CreatePart(PrimitiveType.Sphere, "FootR", _visualRoot, new Vector3(0.26f, 0.12f, 0.04f), new Vector3(0.32f, 0.22f, 0.44f), false);
        Paint(footRObj, armorDark, Color.black);
        _footR = footRObj.transform;
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
        if (!_hasRidePlatform) _bindSearchTimer = 0f;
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

        if (!_hasRidePlatform && _bindSearchTimer < 2f)
        {
            _bindSearchTimer += Time.deltaTime;
            TryBindRidePlatform();
        }

        float x = _lastX;
        if (!_isDefeated)
        {
            float range = Mathf.Max(0.1f, patrolRange);
            float phase = (Time.time + timeOffset) * patrolSpeed / range;
            x = Mathf.Sin(phase) * range;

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

        transform.position = GetPatrolBase() + GetPatrolAxis() * x;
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

    private void OnTriggerStay(Collider other)
    {
        if (_isDefeated) return;
        if (!TryGetPlayer(other, out var player)) return;

        bool isAbove = player.GetFootPosition().y >= transform.position.y + 0.50f;
        bool isFalling = player.Velocity.y <= 0.6f;

        if (isAbove && isFalling)
        {
            Defeat(player);
        }
        else
        {
            KillPlayer(player, "몹에게 닿았습니다", HPlatformerPlayer.EDeathCause.Monster, transform.position);
        }
    }

    private void Defeat(HPlatformerPlayer player)
    {
        _isDefeated = true;
        if (_contact != null) _contact.enabled = false;

        HSoundMng.PlayButtonClick();
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(4.2f);
            HQuarterViewCamera.I.TriggerShake(0.15f, 0.16f);
        }

        // 1. 스톰프 반동 도약 + [공중 추가 점프 1회 즉시 부여]로 시원한 연쇄 공중 기동!
        player.LaunchUpward(stompBounce);
        player.GrantStompAirJump();

        // 2. 3D 충격파 링 & 스타버스트 타격 이펙트 폭발
        HVfxManager.PlayBounceVfx(transform.position + Vector3.up * 0.35f, isSuper: false, isPerfect: true);

        // 3. 납작하게 찌그러진 뒤 펑 터지는 스쿼시 처치 모션
        if (_defeatRoutine != null) StopCoroutine(_defeatRoutine);
        _defeatRoutine = StartCoroutine(CoDefeatSquashAnimation());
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
        if (_visualRoot == null) return;
        if (_defeatRoutine != null)
        {
            StopCoroutine(_defeatRoutine);
            _defeatRoutine = null;
        }
        _isDefeated = false;
        _visualRoot.localScale = Vector3.one;
        _visualRoot.gameObject.SetActive(true);
        if (_contact != null) _contact.enabled = true;
        _lastX = 0f;
        transform.position = GetPatrolBase();
    }
}
