using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// 튜토리얼 예시 시연용 독립 3D 던전 스테이지.
/// 실제 플레이어나 본 게임 코스를 전혀 건드리지 않고 격리된 공간(2500, 600, 2500)에
/// 실제 1스테이지 던전 성벽·용암 배경 클론과 깔끔한 던전 벽돌 발판(M_DungeonBrickPlatform),
/// 그리고 플레이어 캐릭터의 클론(TutorialGhostPuppet)을 생성하여 실시간 RenderTexture로 송출합니다.
/// </summary>
public class HTutorialVideoStage : MonoBehaviour
{
    public static readonly Vector3 StageOrigin = new Vector3(2500f, 600f, 2500f);

    public Camera demoCamera;
    public RenderTexture renderTexture;
    public HTutorialGhostPuppet puppet;

    /// <summary>현재 튜토리얼 스테이지의 월드 기준 원점</summary>
    public Vector3 StageRootPos => transform.position;

    /// <summary>챕터 3 특성 카드 장착 대상 발판의 월드 중심 좌표 (UI 카드 드래그 목표점 계산용)</summary>
    public Vector3 CardPadWorldPos => _cardPadPlatform != null
        ? _cardPadPlatform.transform.position + Vector3.up * 0.55f
        : StageRootPos + new Vector3(0f, 0.5f, 3.0f);

    // 챕터별 발판 오브젝트
    private GameObject _startPlatform;
    private GameObject _nextPlatform;
    private GameObject _wallPlatform;
    private GameObject _ledgePromptObj;
    private GameObject _cardPadPlatform;
    private Renderer _cardPadRenderer;
    private TextMeshPro _cardPadLabel3D;
    private GameObject _highGoalPlatform;

    // 머티리얼 캐시 (실제 인게임 던전 벽돌 & 슬라임 머티리얼)
    private Material _dungeonBrickMat;
    private Material _cardPadDefaultMat;
    private Material _cardPadHoverMat;
    private Material _slimeMat;
    private Material _lavaMat;

    // 쿼터뷰 카메라 팔로우 파라미터
    private int _currentChapter = 1;
    private Vector3 _camFocusPos;
    private float _camYaw = 28f;
    private float _camPitch = 25f;
    private float _camDist = 7.6f;

    private Coroutine _padSquashRoutine;
    private readonly Vector3 _cardPadBaseScale = new Vector3(3.4f, 1.0f, 3.4f);

    public static HTutorialVideoStage CreateStage()
    {
        var root = new GameObject("[TutorialDemoStage]");
        root.transform.position = StageOrigin;

        var stage = root.AddComponent<HTutorialVideoStage>();
        stage.BuildEnvironment();
        return stage;
    }

    private void BuildEnvironment()
    {
        LoadRealDungeonMaterials();
        CreateLighting();
        CloneOrBuildDungeonBackdrop();
        CreateDungeonPlatforms();
        CreateCameraAndRenderTexture();
        SpawnDemoPuppet();
    }

    private void LoadRealDungeonMaterials()
    {
        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Diffuse");
        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        // 1. 실제 인게임 던전 벽돌 발판 머티리얼(M_DungeonBrickPlatform) 로드
        Material brickSrc = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
#if UNITY_EDITOR
        if (brickSrc == null)
        {
            brickSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/M_DungeonBrickPlatform.mat");
        }
#endif
        if (brickSrc != null)
        {
            _dungeonBrickMat = new Material(brickSrc);
        }
        else
        {
            _dungeonBrickMat = new Material(litShader) { color = new Color(0.32f, 0.30f, 0.28f) };
        }

        // 2. 카드 설치 전 기본 석재 발판 머티리얼 & 드래그 호버 하이라이트 머티리얼
        _cardPadDefaultMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        _cardPadHoverMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.4f, 1.4f);
        Color hoverTint = new Color(1.0f, 0.92f, 0.35f, 1f);
        _cardPadHoverMat.color = hoverTint;
        if (_cardPadHoverMat.HasProperty("_BaseColor"))
            _cardPadHoverMat.SetColor("_BaseColor", hoverTint);

        // 3. 실제 슬라임 도약 머티리얼(M_Passive_Slime) 로드
        Material slimeSrc = PuzzleInteractableObject.GetPassiveMaterial(E_CardEffect.Jump);
        if (slimeSrc == null) slimeSrc = Resources.Load<Material>("Materials/PassivePlatforms/M_Passive_Slime");
#if UNITY_EDITOR
        if (slimeSrc == null)
        {
            slimeSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/M_Passive_Slime.mat");
        }
#endif
        if (slimeSrc != null)
        {
            _slimeMat = new Material(slimeSrc);
        }
        else
        {
            _slimeMat = new Material(litShader) { color = new Color(0.25f, 0.92f, 0.45f) };
        }

        // 4. 용암 바다 머티리얼 로드
        Material lavaSrc = null;
#if UNITY_EDITOR
        lavaSrc = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Stylized Lava Materials/Lava01/M_Lava01.mat");
#endif
        if (lavaSrc != null)
        {
            _lavaMat = new Material(lavaSrc);
        }
        else
        {
            _lavaMat = new Material(unlitShader)
            {
                color = new Color(0.95f, 0.32f, 0.06f, 1f)
            };
        }
    }

    private Material CreateTiledBrickMaterial(Material baseBrick, float tileX, float tileY)
    {
        var mat = new Material(baseBrick);
        Vector2 scale = new Vector2(tileX, tileY);
        mat.mainTextureScale = scale;
        if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", scale);
        if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", scale);
        return mat;
    }

    private void CreateLighting()
    {
        // 캐릭터와 던전 벽돌 질감이 선명하게 살아나는 3점 조명 + 횃불 포인트 라이트
        var keyLightObj = new GameObject("DemoKeyLight", typeof(Light));
        keyLightObj.transform.SetParent(transform, false);
        keyLightObj.transform.localPosition = new Vector3(-4f, 8f, -4f);
        keyLightObj.transform.rotation = Quaternion.Euler(46f, 32f, 0f);
        var kl = keyLightObj.GetComponent<Light>();
        kl.type = LightType.Directional;
        kl.color = new Color(1.0f, 0.95f, 0.86f);
        kl.intensity = 1.25f;

        var fillLightObj = new GameObject("DemoFillLight", typeof(Light));
        fillLightObj.transform.SetParent(transform, false);
        fillLightObj.transform.localPosition = new Vector3(4f, 5f, -3f);
        fillLightObj.transform.rotation = Quaternion.Euler(30f, -140f, 0f);
        var fl = fillLightObj.GetComponent<Light>();
        fl.type = LightType.Directional;
        fl.color = new Color(0.55f, 0.68f, 0.88f);
        fl.intensity = 0.65f;

        var torchLight1 = new GameObject("DungeonWarmPointLight_1", typeof(Light));
        torchLight1.transform.SetParent(transform, false);
        torchLight1.transform.localPosition = new Vector3(-4.0f, 3.5f, 1.5f);
        var pl1 = torchLight1.GetComponent<Light>();
        pl1.type = LightType.Point;
        pl1.range = 18f;
        pl1.color = new Color(1.0f, 0.68f, 0.32f);
        pl1.intensity = 2.0f;

        var torchLight2 = new GameObject("DungeonWarmPointLight_2", typeof(Light));
        torchLight2.transform.SetParent(transform, false);
        torchLight2.transform.localPosition = new Vector3(4.0f, 4.5f, 7.0f);
        var pl2 = torchLight2.GetComponent<Light>();
        pl2.type = LightType.Point;
        pl2.range = 18f;
        pl2.color = new Color(1.0f, 0.62f, 0.28f);
        pl2.intensity = 2.0f;
    }

    /// <summary>
    /// 씬에 [Stage_1_DungeonMap]이 있으면 외곽 성벽(OuterCastleWalls)과 용암 바닥(Lava_DeathZone_Stage1)을
    /// 데모 스테이지로 복제(Clone)하여 실제 1스테이지 던전과 100% 동일한 배경을 구성합니다.
    /// 로비 등 [Stage_1_DungeonMap]이 없는 씬에서는 던전 프리팹과 벽돌 성벽으로 동일한 던전 홀을 구축합니다.
    /// </summary>
    private void CloneOrBuildDungeonBackdrop()
    {
        var backdropRoot = new GameObject("DungeonBackdropClone");
        backdropRoot.transform.SetParent(transform, false);
        backdropRoot.transform.localPosition = Vector3.zero;

        bool clonedFromStage1 = false;
        var realDungeon = GameObject.Find("[Stage_1_DungeonMap]");
        if (realDungeon != null)
        {
            // 리뉴얼 던전(통짜 모델 프리팹)이 켜져 있으면 그것을 우선 복제하고, 없으면 기존 OuterCastleWalls를 사용
            var outerWalls = FindActiveRenewDungeon(realDungeon.transform) ?? realDungeon.transform.Find("OuterCastleWalls");
            if (outerWalls != null)
            {
                var wallsClone = Instantiate(outerWalls.gameObject, backdropRoot.transform);
                wallsClone.name = "OuterCastleWalls_Clone";
                wallsClone.transform.localPosition = outerWalls.localPosition;
                wallsClone.transform.localRotation = outerWalls.localRotation;
                wallsClone.transform.localScale = outerWalls.localScale;
                wallsClone.SetActive(true);
                StripPhysicsAndHazards(wallsClone);
                clonedFromStage1 = true;
            }

            var lavaZone = realDungeon.transform.Find("Lava_DeathZone_Stage1");
            if (lavaZone != null)
            {
                var lavaClone = Instantiate(lavaZone.gameObject, backdropRoot.transform);
                lavaClone.name = "Lava_DeathZone_Clone";
                lavaClone.transform.localPosition = lavaZone.localPosition;
                lavaClone.transform.localRotation = lavaZone.localRotation;
                lavaClone.transform.localScale = lavaZone.localScale;
                lavaClone.SetActive(true);
                StripPhysicsAndHazards(lavaClone);
            }
        }

        if (!clonedFromStage1)
        {
            // 폴백: 용암 바다 + 깔끔한 던전 벽돌 성벽 & 기둥 & 횃불 프리팹 배치
            var lava = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lava.name = "DungeonLavaFloor";
            lava.transform.SetParent(backdropRoot.transform, false);
            lava.transform.localPosition = new Vector3(0f, -4.0f, 5f);
            lava.transform.localScale = new Vector3(48f, 0.6f, 60f);
            Destroy(lava.GetComponent<Collider>());
            lava.GetComponent<Renderer>().sharedMaterial = _lavaMat;

            var wallMat = CreateTiledBrickMaterial(_dungeonBrickMat, 6f, 3f);
            CreateCleanBrickBlock(backdropRoot.transform, "DungeonWall_North", new Vector3(0f, 2f, 20f), new Vector3(36f, 16f, 2f), wallMat);
            CreateCleanBrickBlock(backdropRoot.transform, "DungeonWall_East", new Vector3(12f, 2f, 5f), new Vector3(2f, 16f, 36f), wallMat);
            CreateCleanBrickBlock(backdropRoot.transform, "DungeonWall_West", new Vector3(-12f, 2f, 5f), new Vector3(2f, 16f, 36f), wallMat);

            // 3D 던전 기둥 & 횃불 프리팹 장식
            var colPrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Column_Half");
            var torchPrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Torch.001");
            Vector3[] pillarPositions =
            {
                new Vector3(-6.2f, -3.5f, -1.0f),
                new Vector3(6.2f, -3.5f, -1.0f),
                new Vector3(-6.2f, -3.5f, 5.5f),
                new Vector3(6.2f, -3.5f, 5.5f),
                new Vector3(-6.2f, -3.5f, 12.0f),
                new Vector3(6.2f, -3.5f, 12.0f)
            };

            foreach (var pPos in pillarPositions)
            {
                if (colPrefab != null)
                {
                    var col = Instantiate(colPrefab, backdropRoot.transform);
                    col.transform.localPosition = pPos;
                    col.transform.localScale = new Vector3(1.4f, 2.2f, 1.4f);
                    StripPhysicsAndHazards(col);
                }
                if (torchPrefab != null)
                {
                    var torch = Instantiate(torchPrefab, backdropRoot.transform);
                    torch.transform.localPosition = pPos + new Vector3(0f, 5.2f, 0f);
                    torch.transform.localScale = Vector3.one * 1.5f;
                    StripPhysicsAndHazards(torch);
                }
            }
        }
    }

    /// <summary>던전 맵 루트 아래에서 켜져 있는 리뉴얼 던전 모델(이름에 "DungeonRenew" 포함)을 찾습니다. 없으면 null.</summary>
    private static Transform FindActiveRenewDungeon(Transform dungeonRoot)
    {
        foreach (Transform child in dungeonRoot)
        {
            if (child.gameObject.activeSelf && child.name.Contains("DungeonRenew"))
                return child;
        }
        return null;
    }

    private void StripPhysicsAndHazards(GameObject root)
    {
        if (root == null) return;
        foreach (var h in root.GetComponentsInChildren<HJumpMapHazard>(true))
        {
            if (h != null) Destroy(h);
        }
        foreach (var c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c != null) Destroy(c);
        }
    }

    private GameObject CreateCleanBrickBlock(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = scale;

        var col = cube.GetComponent<Collider>();
        if (col != null) Destroy(col);

        var r = cube.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        return cube;
    }

    private void CreateDungeonPlatforms()
    {
        // 겹침(Z-fighting)이나 아틀라스 깨짐을 유발하던 StoneTrim을 제거하고,
        // 실제 1스테이지 발판(Plat_0_Start 등)과 동일하게 깔끔한 M_DungeonBrickPlatform 단일 블록으로 생성합니다.
        Material startBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 2.2f, 2.2f);
        Material nextBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 1.8f, 1.8f);
        Material wallBrickMat = CreateTiledBrickMaterial(_dungeonBrickMat, 2.0f, 1.6f);

        // 1. 시작 석재 발판 (모든 챕터 공통 사용)
        _startPlatform = CreateCleanBrickBlock(transform, "Plat_Tutorial_Start", new Vector3(0f, 0f, 0f), new Vector3(5.5f, 1.0f, 6.0f), startBrickMat);

        // 2. 챕터 1 전용: 점프로 건너가는 다음 석재 발판
        _nextPlatform = CreateCleanBrickBlock(transform, "Plat_Tutorial_Next", new Vector3(0f, 0f, 6.8f), new Vector3(4.8f, 1.0f, 4.8f), nextBrickMat);

        // 3. 챕터 2 전용: 파쿠르 벽 오르기용 높은 성벽 단차 (전면 Z = 2.95, 상단 표면 Y = 2.80)
        _wallPlatform = CreateCleanBrickBlock(transform, "Plat_Tutorial_HighWall", new Vector3(0f, 0.9f, 4.75f), new Vector3(5.2f, 3.8f, 3.6f), wallBrickMat);
        CreateLedgeClimbWorldPrompt();

        // 4. 챕터 3 전용: 특성 카드 장착 대상 발판 (상단 표면 Y = 0.45, 중심 Z = 3.0)
        _cardPadPlatform = CreateCleanBrickBlock(transform, "Plat_Tutorial_CardTarget", new Vector3(0f, -0.05f, 3.0f), _cardPadBaseScale, _cardPadDefaultMat);
        _cardPadRenderer = _cardPadPlatform.GetComponent<Renderer>();
        CreateCardPadFloatingLabel();

        // 5. 챕터 3 전용: 슬라임 슈퍼 도약으로 올라가는 고공 성벽 발판 (상단 표면 Y = 4.5, 중심 Z = 10.2)
        _highGoalPlatform = CreateCleanBrickBlock(transform, "Plat_Tutorial_HighGoal", new Vector3(0f, 4.0f, 10.2f), new Vector3(5.0f, 1.0f, 4.8f), nextBrickMat);
    }

    private void CreateLedgeClimbWorldPrompt()
    {
        _ledgePromptObj = new GameObject("LedgeClimbPrompt3D");
        _ledgePromptObj.transform.SetParent(transform, false);
        _ledgePromptObj.transform.localPosition = new Vector3(0f, 3.45f, 2.95f);

        var tmp = _ledgePromptObj.AddComponent<TextMeshPro>();
        tmp.text = "<color=#FFE880><b>[SPACE] 오르기!</b></color>";
        tmp.fontSize = 2.6f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(15, 10, 5, 240);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font != null) tmp.font = font;

        _ledgePromptObj.SetActive(false);
    }

    private void CreateCardPadFloatingLabel()
    {
        // 실제 인게임 PuzzleInteractableObject._guideMarkerObj와 동일한 "[배치 가능]" 바운싱 마커
        var labelObj = new GameObject("CardPadGuideLabel3D");
        labelObj.transform.SetParent(transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 1.35f, 3.0f);

        _cardPadLabel3D = labelObj.AddComponent<TextMeshPro>();
        _cardPadLabel3D.text = "<color=#FFEE00><b>[배치 가능]</b></color>";
        _cardPadLabel3D.fontSize = 2.4f;
        _cardPadLabel3D.alignment = TextAlignmentOptions.Center;
        _cardPadLabel3D.outlineWidth = 0.25f;
        _cardPadLabel3D.outlineColor = new Color32(10, 12, 18, 240);

        var font = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (font != null) _cardPadLabel3D.font = font;

        labelObj.SetActive(false);
    }

    /// <summary>
    /// [빌드 수정] 시연 화면용 렌더 텍스처를 만듭니다.
    /// 예전에는 MSAA 2배(antiAliasing = 2) 텍스처를 확인 없이 만들었는데, 안드로이드(Vulkan) 일부 기기에서
    /// 생성이 실패하거나 UI에 비어 보여 빌드에서 시연 화면이 나오지 않았습니다.
    /// MSAA 없이, 기기가 지원하는 형식과 깊이로 만들고, 실패하면 낮은 사양으로 다시 시도합니다.
    /// </summary>
    private static RenderTexture CreateDemoRenderTexture()
    {
        RenderTextureFormat colorFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)
            ? RenderTextureFormat.ARGB32
            : RenderTextureFormat.Default;
        int[] depthCandidates = { 24, 16 };

        foreach (int depth in depthCandidates)
        {
            var texture = new RenderTexture(1024, 576, depth, colorFormat)
            {
                name = "TutorialDemoRenderTexture",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (texture.Create()) return texture;

            Debug.LogWarning($"[HTutorialVideoStage] 렌더 텍스처 생성 실패 (format={colorFormat}, depth={depth}). 낮은 사양으로 다시 시도합니다.");
            texture.Release();
            Destroy(texture);
        }

        Debug.LogError("[HTutorialVideoStage] 시연 화면 렌더 텍스처를 만들 수 없습니다.");
        var fallback = new RenderTexture(512, 288, 16) { name = "TutorialDemoRenderTexture_Fallback" };
        fallback.Create();
        return fallback;
    }

    private void CreateCameraAndRenderTexture()
    {
        renderTexture = CreateDemoRenderTexture();

        var camObj = new GameObject("DemoDungeonCamera", typeof(Camera));
        camObj.transform.SetParent(transform, false);
        demoCamera = camObj.GetComponent<Camera>();
        // [빌드 수정] 일부 안드로이드(Vulkan) 기기는 MSAA 렌더 텍스처를 UI에 그리면 비어 보이므로 MSAA/HDR을 끈다
        demoCamera.allowMSAA = false;
        demoCamera.allowHDR = false;
        demoCamera.targetTexture = renderTexture;
        demoCamera.aspect = 16f / 9f;
        demoCamera.fieldOfView = 40f;
        demoCamera.nearClipPlane = 0.3f;
        demoCamera.farClipPlane = 140f;
        demoCamera.cullingMask = ~(1 << 5); // UI 레이어 제외

        HQuarterViewCamera.ApplyDarkAbyssBackground(demoCamera);
    }

    /// <summary>
    /// 본체 캐릭터(HPlatformerPlayer.I)는 전혀 건드리지 않고 그대로 둔 채,
    /// 캐릭터의 시각 모델("ch")을 새로 복제(Clone)하여 데모 스테이지 위에 생성합니다.
    /// </summary>
    private void SpawnDemoPuppet()
    {
        GameObject puppetObj = new GameObject("TutorialGhostPuppet");
        puppetObj.transform.SetParent(transform, false);

        GameObject chSource = null;

        // 1. 인게임 플레이어의 'ch' 모델을 원본 훼손 없이 복제 소스로 참조
        if (HPlatformerPlayer.I != null)
        {
            var chTr = HPlatformerPlayer.I.transform.Find("ch");
            if (chTr != null) chSource = chTr.gameObject;
        }

        // 2. 로비 등 플레이어 오브젝트가 없는 씬일 경우 에셋에서 직접 로드
        if (chSource == null)
        {
            chSource = Resources.Load<GameObject>("Characters/ch");
        }
#if UNITY_EDITOR
        if (chSource == null)
        {
            chSource = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Jong/ch.fbx");
        }
#endif

        if (chSource != null)
        {
            var chClone = Instantiate(chSource, puppetObj.transform);
            chClone.name = "ch";
            chClone.SetActive(true);
        }
        else
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "ch";
            fallback.transform.SetParent(puppetObj.transform, false);
            var col = fallback.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        puppet = puppetObj.AddComponent<HTutorialGhostPuppet>();
        puppet.Initialize(this);
    }

    private void LateUpdate()
    {
        if (demoCamera == null || puppet == null) return;

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        // 캐릭터를 중심으로 부드럽게 추적하는 쿼터뷰 카메라
        Vector3 targetFocus = puppet.transform.position + new Vector3(0f, 0.25f, 0.35f);
        if (_currentChapter == 2)
        {
            // 벽 오르기 시연 시 모서리와 캐릭터 전신이 한눈에 들어오도록 포커스 보정
            targetFocus = Vector3.Lerp(puppet.transform.position, StageRootPos + new Vector3(0f, 2.2f, 2.6f), 0.3f);
        }
        else if (_currentChapter == 3)
        {
            // 카드 드래그 구간에는 시작 위치의 캐릭터와 앞쪽 발판이 함께 보이도록 유지
            if (puppet.activeKey == HTutorialGhostPuppet.EDemoKey.CardDrag ||
                puppet.activeKey == HTutorialGhostPuppet.EDemoKey.CardDrop)
            {
                targetFocus = StageRootPos + new Vector3(0f, 1.2f, 1.2f);
            }
        }

        _camFocusPos = Vector3.Lerp(_camFocusPos, targetFocus, dt * 8.5f);

        Quaternion camRot = Quaternion.Euler(_camPitch, _camYaw, 0f);
        Vector3 camPos = _camFocusPos - (camRot * Vector3.forward * _camDist);

        demoCamera.transform.position = camPos;
        demoCamera.transform.rotation = camRot;

        // 3D 월드 텍스트 라벨 빌보드 회전 및 위아래 바운스 애니메이션 (실제 PuzzleInteractableObject와 동일)
        if (_ledgePromptObj != null && _ledgePromptObj.activeSelf)
        {
            _ledgePromptObj.transform.rotation = demoCamera.transform.rotation;
        }
        if (_cardPadLabel3D != null && _cardPadLabel3D.gameObject.activeInHierarchy)
        {
            _cardPadLabel3D.transform.rotation = demoCamera.transform.rotation;
            float bob = Mathf.Sin(Time.unscaledTime * 5.5f) * 0.14f;
            _cardPadLabel3D.transform.localPosition = new Vector3(0f, 1.35f + bob, 3.0f);
        }
    }

    public void SwitchChapter(int chapter)
    {
        _currentChapter = Mathf.Clamp(chapter, 1, 3);

        if (_currentChapter == 1)
        {
            if (_startPlatform != null)
            {
                _startPlatform.SetActive(true);
                _startPlatform.transform.localPosition = new Vector3(0f, 0f, 0f);
                _startPlatform.transform.localScale = new Vector3(5.5f, 1.0f, 6.0f);
            }
            if (_nextPlatform != null) _nextPlatform.SetActive(true);
            if (_wallPlatform != null) _wallPlatform.SetActive(false);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null) _cardPadPlatform.SetActive(false);
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(false);

            _camYaw = 26f;
            _camPitch = 25f;
            _camDist = 7.4f;
            _camFocusPos = StageRootPos + new Vector3(0f, 1.5f, -1.0f);
        }
        else if (_currentChapter == 2)
        {
            if (_startPlatform != null)
            {
                _startPlatform.SetActive(true);
                _startPlatform.transform.localPosition = new Vector3(0f, 0f, 0f);
                _startPlatform.transform.localScale = new Vector3(5.5f, 1.0f, 5.2f);
            }
            if (_nextPlatform != null) _nextPlatform.SetActive(false);
            if (_wallPlatform != null) _wallPlatform.SetActive(true);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null) _cardPadPlatform.SetActive(false);
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(false);

            _camYaw = 38f;
            _camPitch = 22f;
            _camDist = 7.0f;
            _camFocusPos = StageRootPos + new Vector3(0f, 1.8f, 1.5f);
        }
        else if (_currentChapter == 3)
        {
            if (_startPlatform != null)
            {
                _startPlatform.SetActive(true);
                _startPlatform.transform.localPosition = new Vector3(0f, 0f, -1.2f);
                _startPlatform.transform.localScale = new Vector3(4.8f, 1.0f, 4.0f);
            }
            if (_nextPlatform != null) _nextPlatform.SetActive(false);
            if (_wallPlatform != null) _wallPlatform.SetActive(false);
            if (_ledgePromptObj != null) _ledgePromptObj.SetActive(false);
            if (_cardPadPlatform != null)
            {
                _cardPadPlatform.SetActive(true);
                _cardPadPlatform.transform.localScale = _cardPadBaseScale;
            }
            if (_cardPadLabel3D != null) _cardPadLabel3D.gameObject.SetActive(false);
            if (_highGoalPlatform != null) _highGoalPlatform.SetActive(true);

            SetCardHoverState(false);
            SetCardInstalled(false);

            _camYaw = 32f;
            _camPitch = 24f;
            _camDist = 8.4f;
            _camFocusPos = StageRootPos + new Vector3(0f, 1.5f, 1.2f);
        }

        if (puppet != null)
        {
            puppet.PlayChapter(_currentChapter);
        }
    }

    public void SetLedgePromptVisible(bool visible)
    {
        if (_ledgePromptObj != null)
        {
            _ledgePromptObj.SetActive(visible);
        }
    }

    public void SetCardHoverState(bool hovering)
    {
        if (_cardPadRenderer == null) return;

        if (hovering)
        {
            _cardPadRenderer.sharedMaterial = _cardPadHoverMat;
            if (_cardPadLabel3D != null)
            {
                _cardPadLabel3D.gameObject.SetActive(true);
                _cardPadLabel3D.text = "<color=#FFEE00><b>[배치 가능]</b></color>";
            }
        }
        else
        {
            if (_cardPadLabel3D != null)
            {
                _cardPadLabel3D.gameObject.SetActive(false);
            }
        }
    }

    public void SetCardInstalled(bool installed)
    {
        if (_cardPadRenderer == null) return;

        if (installed)
        {
            _cardPadRenderer.sharedMaterial = _slimeMat;
            if (_cardPadLabel3D != null)
            {
                // 실제 인게임 카드 설치 시와 동일하게 배치 가이드 마커는 숨기고 발판 자체가 슬라임 패드로 변함
                _cardPadLabel3D.gameObject.SetActive(false);
            }

            Vector3 fxPos = CardPadWorldPos;
            HVfxManager.SpawnParticleBurst(
                fxPos,
                new Color(0.25f, 0.98f, 0.50f, 1f),
                new Color(0.80f, 1.0f, 0.45f, 1f),
                count: 18, speedMin: 1.5f, speedMax: 4.2f, sizeMin: 0.18f, sizeMax: 0.34f, gravity: 0.25f, useStar: true);

            TriggerCardPadSquash(0.22f);
        }
        else
        {
            _cardPadRenderer.sharedMaterial = _cardPadDefaultMat;
            if (_cardPadLabel3D != null)
            {
                _cardPadLabel3D.gameObject.SetActive(false);
            }
        }
    }

    public void TriggerSuperBounceFx()
    {
        Vector3 fxPos = CardPadWorldPos;
        HVfxManager.PlayBounceVfx(fxPos, true);
        TriggerCardPadSquash(0.32f);
    }

    private void TriggerCardPadSquash(float intensity)
    {
        if (_cardPadPlatform == null) return;
        if (_padSquashRoutine != null) StopCoroutine(_padSquashRoutine);
        _padSquashRoutine = StartCoroutine(RoutinePadSquash(intensity));
    }

    private IEnumerator RoutinePadSquash(float intensity)
    {
        float dur = 0.36f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            float wave = Mathf.Sin(p * Mathf.PI * 2.5f) * Mathf.Exp(-p * 3.8f) * intensity;
            if (_cardPadPlatform != null)
            {
                _cardPadPlatform.transform.localScale = new Vector3(
                    _cardPadBaseScale.x * (1f + wave * 0.45f),
                    _cardPadBaseScale.y * (1f - wave),
                    _cardPadBaseScale.z * (1f + wave * 0.45f));
            }
            yield return null;
        }
        if (_cardPadPlatform != null)
        {
            _cardPadPlatform.transform.localScale = _cardPadBaseScale;
        }
    }

    private void OnDestroy()
    {
        if (demoCamera != null)
        {
            demoCamera.targetTexture = null;
        }
        if (renderTexture != null)
        {
            if (RenderTexture.active == renderTexture) RenderTexture.active = null;
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
    }

    public void Cleanup()
    {
        if (demoCamera != null)
        {
            demoCamera.targetTexture = null;
        }
        if (renderTexture != null)
        {
            if (RenderTexture.active == renderTexture) RenderTexture.active = null;
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        Destroy(gameObject);
    }
}
