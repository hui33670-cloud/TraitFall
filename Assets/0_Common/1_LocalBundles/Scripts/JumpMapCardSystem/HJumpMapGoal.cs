using UnityEngine;



/// <summary>

/// 점프맵 완주 골(Goal) 트리거 컴포넌트.

/// 플레이어가 최종 골 영역에 실제로 도달했을 때만 클리어 처리를 요청합니다.

/// </summary>

public class HJumpMapGoal : MonoBehaviour

{

    [Header("[골 상태]")]

    [SerializeField] private bool _isCleared = false;

    [SerializeField] private ParticleSystem _clearParticle;



    [Header("[거리 판정 보정]")]

    [Tooltip("골 중심점으로부터 플레이어가 이 반경(미터) 이내로 들어와야 클리어로 인정")]

    public float triggerRadius = 4.2f;



    [Header("[도파민 클리어 연출]")]

    [Tooltip("스테이지 클리어 시 슬로우모션 및 축하 폭죽 연출")]

    public bool enableCinematicClear = true;

    private HPlatformerPlayer _overlappingPlayer;
    private Collider[] _goalPlatformColliders;
    private readonly System.Collections.Generic.HashSet<Collider> _goalColliderSet = new System.Collections.Generic.HashSet<Collider>();
    private Bounds _goalFloorBounds;
    private Bounds _goalStructureBounds;
    private bool _hasGoalBounds;

    private static readonly Collider[] _overlapColliderBuffer = new Collider[64];
    private static readonly RaycastHit[] _sphereHitBuffer = new RaycastHit[16];
    private static ParticleSystem _sharedConfettiPs;

    private void Awake()
    {
        CacheGoalPlatformColliders();
    }

    private void OnEnable()
    {
        CacheGoalPlatformColliders();
    }

    private void OnTriggerEnter(Collider other)
    {
        TrackAndTryTriggerGoal(other.gameObject);
    }

    private void OnTriggerStay(Collider other)
    {
        TrackAndTryTriggerGoal(other.gameObject);
    }

    private void OnTriggerExit(Collider other)
    {
        if (_overlappingPlayer == null || other == null) return;
        var player = ResolvePlayer(other.gameObject);
        if (player == _overlappingPlayer)
            _overlappingPlayer = null;
    }

    private void Update()
    {
        // 착지 직후 OnTriggerStay가 1틱 늦거나 트리거 박스보다 높은 주변 구조물(기둥·문틀·장식·성벽)에 올라가도 판정
        if (_isCleared || _anyGoalClearedInStage) return;
        if (_goalColliderSet.Count == 0 && transform.parent != null)
            CacheGoalPlatformColliders();

        if (_overlappingPlayer != null)
        {
            TryTriggerGoal(_overlappingPlayer);
            return;
        }

        var player = HPlatformerPlayer.I;
        if (player != null && IsWithinGoalEnvelope(player))
            TryTriggerGoal(player);
    }

    private static bool _anyGoalClearedInStage = false;

    private static float _lastResetTime = -10f;

    private static HPlatformerPlayer ResolvePlayer(GameObject obj)
    {
        if (obj == null) return null;
        var player = obj.GetComponent<HPlatformerPlayer>();
        return player != null ? player : obj.GetComponentInParent<HPlatformerPlayer>();
    }

    private void TrackAndTryTriggerGoal(GameObject hitObj)
    {
        var player = ResolvePlayer(hitObj);
        if (player != null)
            _overlappingPlayer = player;

        TryTriggerGoal(player, hitObj);
    }

    private void TryTriggerGoal(HPlatformerPlayer player, GameObject hitObj = null)
    {
        if (_isCleared || _anyGoalClearedInStage) return;

        // 스테이지 전환 직후 0.5초 동안은 이전 골 잔여 물리 충돌 무시
        if (Time.unscaledTime - _lastResetTime < 0.5f) return;

        // 게임이 시작되지 않았으면 무시
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return;

        if (player == null)
            player = HPlatformerPlayer.I;

        if (player == null) return;

        if (!IsPlayerStandingOnGoal(player)) return;

        if (IsWithinClearReach(player))
        {
            float dist = Vector3.Distance(transform.position, player.transform.position);
            _isCleared = true;
            _anyGoalClearedInStage = true;

            if (_clearParticle != null)
                _clearParticle.Play();

            if (enableCinematicClear)
            {
                StartCoroutine(CinematicClearRoutine());
            }

            Debug.Log($"<color=green>[점프맵 완주!]</color> 플레이어가 골 지점을 밟고 도달했습니다! (거리: {dist:F2}m)");

            if (GameScene.I != null)
            {
                GameScene.I.OnStageClear();
            }
        }
    }

    private bool IsWithinGoalEnvelope(HPlatformerPlayer player)
    {
        return IsWithinGoalArea(player, 1.5f, 2.2f);
    }

    private bool IsWithinClearReach(HPlatformerPlayer player)
    {
        return IsWithinGoalArea(player, 1.25f, 2.0f);
    }

    private bool IsWithinGoalArea(HPlatformerPlayer player, float marginXZ, float marginYTop)
    {
        if (player == null) return false;
        Vector3 footPos = player.GetFootPosition();
        if (_hasGoalBounds)
        {
            if (footPos.x >= _goalStructureBounds.min.x - marginXZ
                && footPos.x <= _goalStructureBounds.max.x + marginXZ
                && footPos.z >= _goalStructureBounds.min.z - marginXZ
                && footPos.z <= _goalStructureBounds.max.z + marginXZ
                && footPos.y >= _goalFloorBounds.min.y - 0.8f
                && footPos.y <= _goalStructureBounds.max.y + marginYTop)
                return true;
        }

        float dx = footPos.x - transform.position.x;
        float dz = footPos.z - transform.position.z;
        float planarR = Mathf.Max(triggerRadius, 4.8f);
        return (dx * dx + dz * dz) <= (planarR * planarR)
            && footPos.y >= transform.position.y - 3.5f
            && footPos.y <= transform.position.y + 9.0f;
    }

    private bool IsPlayerStandingOnGoal(HPlatformerPlayer player)
    {
        // 공중 체공·상승 점프·사다리·렛지 매달리기 중 통과는 무시하고 지면 착지 상태만 허용
        if (player.IsDying || player.IsFrozen || player.IsOnLadder || player.IsLedgeClimbing)
            return false;
        if (!player.IsGrounded || player.VerticalVelocity > 0.1f)
            return false;

        Vector3 footPos = player.GetFootPosition();
        Vector3 rayOrigin = footPos + Vector3.up * 0.28f;

        if (_goalColliderSet.Count == 0 && transform.parent != null)
            CacheGoalPlatformColliders();

        bool hasGoalColliders = _goalColliderSet.Count > 0;

        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit rayHit, 0.65f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (rayHit.collider != null && !rayHit.collider.transform.IsChildOf(player.transform) && rayHit.normal.y >= 0.40f)
            {
                if (!hasGoalColliders || IsGoalPlatformCollider(rayHit.collider))
                    return true;
                if (IsExplicitNonGoalSurface(rayHit.collider))
                    return false;
            }
        }

        // CharacterController가 실제로 딛고 있는 콜라이더 직접 확인 (얇은 깃발·속이 빈 기둥 테두리·아치 등 레이캐스트 사각 해소)
        if (hasGoalColliders && player.LastGroundCollider != null && IsGoalPlatformCollider(player.LastGroundCollider)
            && player.LastGroundCollider.bounds.SqrDistance(footPos) <= 0.36f)
            return true;

        // 발판·기둥·상자·문틀 등 요철·가장자리 착지 시 CharacterController 반경 보정 구체 캐스트 확인 (무할당, distance==0 초기 겹침의 가짜 법선 제외)
        int hitCount = Physics.SphereCastNonAlloc(footPos + Vector3.up * 0.45f, 0.28f, Vector3.down, _sphereHitBuffer, 0.62f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hitCount; i++)
        {
            var sphereHit = _sphereHitBuffer[i];
            if (sphereHit.distance <= 0.0001f) continue;
            var col = sphereHit.collider;
            if (col == null || col.transform.IsChildOf(player.transform)) continue;
            if (sphereHit.point.y > footPos.y + 0.25f) continue;

            if (hasGoalColliders)
            {
                if (IsGoalPlatformCollider(col) && sphereHit.normal.y >= 0.22f)
                    return true;
            }
            else if (sphereHit.normal.y >= 0.40f)
            {
                return true;
            }
        }

        return false;
    }

    private void CacheGoalPlatformColliders()
    {
        _goalColliderSet.Clear();
        _hasGoalBounds = false;

        if (transform.parent == null)
        {
            _goalPlatformColliders = System.Array.Empty<Collider>();
            return;
        }

        var solids = new System.Collections.Generic.List<Collider>();
        var candidates = transform.parent.GetComponentsInChildren<Collider>(false);
        bool hasFloorBounds = false;
        Bounds floorBounds = default;
        Bounds structureBounds = default;
        bool hasStructBounds = false;

        for (int i = 0; i < candidates.Length; i++)
        {
            var col = candidates[i];
            if (col == null || !col.enabled || col.isTrigger || col.transform == transform || col.transform.IsChildOf(transform))
                continue;

            solids.Add(col);
            _goalColliderSet.Add(col);

            Bounds b = col.bounds;
            if (b.size.sqrMagnitude < 0.0001f)
                continue;

            if (!hasStructBounds)
            {
                structureBounds = b;
                hasStructBounds = true;
            }
            else
            {
                structureBounds.Encapsulate(b);
            }

            if (col.name.IndexOf("Floor", System.StringComparison.OrdinalIgnoreCase) >= 0 || col.transform == transform.parent)
            {
                if (!hasFloorBounds || col.transform == transform.parent)
                {
                    floorBounds = b;
                    hasFloorBounds = true;
                }
            }
            else if (!hasFloorBounds || b.max.y < floorBounds.max.y)
            {
                floorBounds = b;
                hasFloorBounds = true;
            }
        }

        if (!hasFloorBounds)
        {
            floorBounds = new Bounds(transform.position - Vector3.up * 0.8f, new Vector3(5.5f, 1.0f, 5.5f));
            hasFloorBounds = true;
        }
        if (!hasStructBounds)
        {
            structureBounds = floorBounds;
            hasStructBounds = true;
        }

        // 스테이지 3·4의 Stage_X_Decorations(문틀·기둥·횃불·상자)나 골 플랫폼에 맞닿은 인접 성벽 등 골 주변 구조물도 함께 포함
        Vector3 searchCenter = new Vector3(floorBounds.center.x, floorBounds.max.y + 3.0f, floorBounds.center.z);
        Vector3 searchHalf = new Vector3(floorBounds.extents.x + 1.5f, 4.6f, floorBounds.extents.z + 1.5f);
        int overlapCount = Physics.OverlapBoxNonAlloc(searchCenter, searchHalf, _overlapColliderBuffer, Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlapCount; i++)
        {
            var col = _overlapColliderBuffer[i];
            _overlapColliderBuffer[i] = null;
            if (!ShouldIncludeSurroundingCollider(col, floorBounds)) continue;

            solids.Add(col);
            _goalColliderSet.Add(col);
            structureBounds.Encapsulate(col.bounds);
        }

        _goalFloorBounds = floorBounds;
        _goalStructureBounds = structureBounds;
        _hasGoalBounds = hasStructBounds;
        _goalPlatformColliders = solids.ToArray();
    }

    private bool ShouldIncludeSurroundingCollider(Collider col, Bounds floorBounds)
    {
        if (col == null || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy)
            return false;
        if (col.transform == transform || col.transform.IsChildOf(transform) || _goalColliderSet.Contains(col))
            return false;
        if (col.GetComponentInParent<PuzzleInteractableObject>() != null)
            return false;
        if (col.GetComponentInParent<HTempPlatform>() != null)
            return false;
        if (col.GetComponentInParent<HStageObject>() != null)
            return false;
        if (col.GetComponentInParent<HJumpMapHazard>() != null)
            return false;
        if (col.GetComponentInParent<HStageMarker>() != null)
            return false;
        if (col.GetComponentInParent<HPlatformerPlayer>() != null)
            return false;
        if (IsExplicitNonGoalSurfaceName(col.name))
            return false;

        Bounds b = col.bounds;
        if (b.size.sqrMagnitude < 0.0001f)
            return false;
        if (b.max.y < floorBounds.max.y - 0.85f || b.min.y > floorBounds.max.y + 6.5f)
            return false;

        float dx = Mathf.Max(0f, Mathf.Max(floorBounds.min.x - b.max.x, b.min.x - floorBounds.max.x));
        float dz = Mathf.Max(0f, Mathf.Max(floorBounds.min.z - b.max.z, b.min.z - floorBounds.max.z));
        return (dx * dx + dz * dz) <= (1.25f * 1.25f);
    }

    private static bool IsExplicitNonGoalSurface(Collider col)
    {
        if (col == null) return false;
        if (col.GetComponentInParent<PuzzleInteractableObject>() != null) return true;
        if (col.GetComponentInParent<HTempPlatform>() != null) return true;
        return IsExplicitNonGoalSurfaceName(col.name);
    }

    private static bool IsExplicitNonGoalSurfaceName(string objName)
    {
        if (string.IsNullOrEmpty(objName)) return false;
        if (objName.IndexOf("Goal", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        if (objName.StartsWith("S1_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("S2_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("S3_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("S4_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("S5_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("S6_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("F1_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("F2_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("F3_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("F4_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("F5_", System.StringComparison.OrdinalIgnoreCase)
            || objName.StartsWith("Plat_", System.StringComparison.OrdinalIgnoreCase))
            return true;

        return objName.IndexOf("Spike", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Saw", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Lava", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Pendulum", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Laser", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Slime", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Bat", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Snap", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Spore", System.StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Wind", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool IsGoalPlatformCollider(Collider col)
    {
        return col != null && _goalColliderSet.Contains(col);
    }



    public void ResetGoal()

    {

        _isCleared = false;

        _anyGoalClearedInStage = false;
        _overlappingPlayer = null;

        _lastResetTime = Time.unscaledTime;

        Time.timeScale = 1.0f;

        Transform door = FindGoalDoorTransform();
        if (door != null)
        {
            door.localRotation = Quaternion.identity;
        }

        CacheGoalPlatformColliders();
    }

    private Transform FindGoalDoorTransform()
    {
        if (transform.parent == null) return null;
        return transform.parent.Find("GoalDoor_Finish/Goal_Door_Middle");
    }



#if UNITY_EDITOR

    private void OnDrawGizmosSelected()

    {

        // 씬 뷰에서 오브젝트를 직접 선택했을 때만 골 판정 반경 표시 (평상시 및 게임 뷰에서는 미표시)

        Gizmos.color = _isCleared ? Color.green : Color.yellow;

        Gizmos.DrawWireSphere(transform.position, triggerRadius);

    }

#endif



    private System.Collections.IEnumerator CinematicClearRoutine()
    {
        // 1. 슬로우 모션으로 인한 프레임 끊김·팝업 지연 없이 즉시 축하 폭죽 방출
        Time.timeScale = 1.0f;

        // 2. 축하 폭죽 방출
        SpawnVictoryConfettiBurst();

        // 3. 카메라 클로즈업 펀치
        if (HQuarterViewCamera.I != null)
        {
            HQuarterViewCamera.I.TriggerFovPunch(9.0f);
            HQuarterViewCamera.I.TriggerShake(0.35f, 0.30f);
        }

        // 4. 골 문 개방 연출 (실시간 0.45초)
        Transform goalDoor = FindGoalDoorTransform();
        Quaternion startDoorRot = goalDoor != null ? goalDoor.localRotation : Quaternion.identity;
        Quaternion openDoorRot = Quaternion.Euler(0f, 88f, 0f);

        float elapsed = 0f;
        float duration = 0.45f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            if (goalDoor != null)
            {
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                goalDoor.localRotation = Quaternion.Slerp(startDoorRot, openDoorRot, ease);
            }
            yield return null;
        }

        if (goalDoor != null)
            goalDoor.localRotation = openDoorRot;
        Time.timeScale = 1.0f;
    }



    private static Material _sharedConfettiMat = null;



    private static Material GetOrCreateConfettiMaterial()

    {

        if (_sharedConfettiMat != null) return _sharedConfettiMat;



        // 1. Resources 폴더의 URP 전용 폭죽 머테리얼 로드 시도

        var resMat = Resources.Load<Material>("Materials/MT_ConfettiParticle");

        if (resMat != null)

        {

            _sharedConfettiMat = resMat;

            return _sharedConfettiMat;

        }



        // 2. 발 먼지 파티클 머테리얼 대체 로드 시도

        var dustMat = Resources.Load<Material>("Materials/MT_FootDustParticle");

        if (dustMat != null)

        {

            _sharedConfettiMat = dustMat;

            return _sharedConfettiMat;

        }



        // 3. URP 파티클 전용 런타임 머테리얼 안전 생성

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default");



        int size = 32;

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        float center = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)

        {

            for (int x = 0; x < size; x++)

            {

                float nx = (x - center) / center;

                float ny = (y - center) / center;

                float d = Mathf.Sqrt(nx * nx + ny * ny);

                float a = Mathf.Clamp01((1f - d) * 3f);

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));

            }

        }

        tex.Apply();



        _sharedConfettiMat = new Material(shader);

        _sharedConfettiMat.SetTexture("_BaseMap", tex);

        _sharedConfettiMat.SetTexture("_MainTex", tex);

        _sharedConfettiMat.SetColor("_BaseColor", Color.white);

        _sharedConfettiMat.SetColor("_Color", Color.white);

        _sharedConfettiMat.SetFloat("_Surface", 1f);

        _sharedConfettiMat.SetFloat("_Blend", 0f);

        _sharedConfettiMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);

        _sharedConfettiMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);

        _sharedConfettiMat.SetFloat("_ZWrite", 0f);

        _sharedConfettiMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        _sharedConfettiMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        return _sharedConfettiMat;

    }



    /// <summary>클리어 순간 머티리얼/파티클 시스템 생성 스톨을 막기 위해 스테이지 로드 시 미리 생성·예열합니다.</summary>
    public static void PrewarmClearEffects()
    {
        GetOrCreateConfettiMaterial();
        GetOrCreateSharedConfettiSystem();
    }

    private void SpawnVictoryConfettiBurst()
    {
        var ps = GetOrCreateSharedConfettiSystem();
        if (ps == null) return;

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.transform.position = transform.position + Vector3.up * 1.5f;
        ps.Play();
    }

    private static ParticleSystem GetOrCreateSharedConfettiSystem()
    {
        if (_sharedConfettiPs != null) return _sharedConfettiPs;

        GameObject fxObj = new GameObject("[HJumpMapGoal_VictoryConfetti]");
        fxObj.SetActive(false);

        var ps = fxObj.AddComponent<ParticleSystem>();
        var psr = fxObj.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetOrCreateConfettiMaterial();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        var main = ps.main;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.maxParticles = 96;
        main.duration = 2.0f;

        main.loop = false;

        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);

        main.startSpeed = new ParticleSystem.MinMaxCurve(8.0f, 16.0f);

        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);

        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        main.gravityModifier = 0.85f;



        var grad = new Gradient();

        grad.SetKeys(

            new GradientColorKey[] {

                new GradientColorKey(new Color(1f, 0.88f, 0.2f), 0f),     // 찬란한 골드

                new GradientColorKey(new Color(0.2f, 0.95f, 1f), 0.3f),    // 시원한 시안

                new GradientColorKey(new Color(1f, 0.35f, 0.75f), 0.65f),  // 화사한 네온 로즈

                new GradientColorKey(new Color(0.35f, 1f, 0.55f), 1f)      // 산뜻한 에메랄드

            },

            new GradientAlphaKey[] {

                new GradientAlphaKey(1f, 0f),

                new GradientAlphaKey(1f, 0.75f),

                new GradientAlphaKey(0f, 1f)

            }

        );

        main.startColor = new ParticleSystem.MinMaxGradient(grad);



        var emission = ps.emission;

        emission.rateOverTime = 0;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 80) });



        var shape = ps.shape;

        shape.shapeType = ParticleSystemShapeType.Sphere;

        shape.radius = 0.6f;



        var rotOverLife = ps.rotationOverLifetime;

        rotOverLife.enabled = true;

        rotOverLife.z = new ParticleSystem.MinMaxCurve(-6.0f, 6.0f);



        var sizeOverLife = ps.sizeOverLifetime;

        sizeOverLife.enabled = true;

        var sizeCurve = new AnimationCurve();

        sizeCurve.AddKey(0f, 0.7f);

        sizeCurve.AddKey(0.2f, 1.2f);

        sizeCurve.AddKey(1f, 0.4f);

        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1.0f, sizeCurve);

        fxObj.SetActive(true);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _sharedConfettiPs = ps;
        return ps;
    }

}