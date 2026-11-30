using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 게임 최초 시작 및 설정 다시보기 시 재생되는 3D 4막 오프닝 시네마틱 컷씬.
/// - 1막: 마을 실종 사건 조사를 위해 마왕성 정문을 직접 열고 잠입
/// - 2막: 성 내부 회랑 조사 중 룬 함정 발동으로 바닥이 붕괴하며 최하층으로 추락
/// - 3막: 용암과 함정이 도사리는 지하 최하층에서 탈출을 결의
/// - 4막: 품속 왕실 특성 마법서·카드가 빛나며 차원 너머 지휘관({PLAYER})과 공명
/// </summary>
public class HDungeonStoryIntroCutscene : MonoBehaviour
{
    private static HDungeonStoryIntroCutscene _instance;
    public static HDungeonStoryIntroCutscene Instance => _instance;
    public static bool IsPlaying => _instance != null && _instance._isPlaying;

    /// <summary>무응답 타임아웃 등 외부 요청 시 완료 콜백 없이 인트로 컷신을 즉시 종료합니다.</summary>
    public static void ForceAbortIfPlaying()
    {
        if (_instance == null || !_instance._isPlaying) return;
        _instance._onCompleteCallback = null;
        _instance.FinishCutscene(saveSeenFlag: false);
    }

    [Header("[폰트 에셋]")]
    public TMP_FontAsset fontAsset;

    private TMP_FontAsset _headerFont;
    private HRenewUIThemeAssets _theme;
    private Sprite _spriteGuide;
    private Sprite _spriteSurprised;

    // 3D 무대 & 카메라
    private static readonly Vector3 StageOrigin = new Vector3(0f, 2000f, 0f);
    private GameObject _stageRoot;
    private Camera _stageCamera;
    private Skybox _cameraSkybox;
    private RenderTexture _renderTexture;
    private RawImage _stageRawImage;
    private int _rtWidth;
    private int _rtHeight;

    private GameObject _act1Group;
    private GameObject _act2Group;
    private GameObject _act3Group;
    private GameObject _act4Group;
    private Transform _act1DoorLeft;
    private Transform _act1DoorRight;
    private Transform _act2TrapTile;
    private Transform _act2TrapRune;
    private Light _act2TrapLight;
    private Transform _act4BondGroup;
    private Transform _act4Grimoire;
    private Transform _act4RuneOuter;
    private Transform _act4RuneInner;
    private Light _act4BondLight;
    private readonly List<Transform> _act4FloatingCards = new List<Transform>();

    private Material _skyTwilightMat;
    private Material _skyAbyssMat;
    private Material _matDungeonAtlas;
    private Material _matMedievalAtlas;
    private Material _matPortalGlow;
    private Material _matCrystalGlow;
    private Mesh _crystalSpireMesh;
    private readonly List<Material> _allocatedMaterials = new List<Material>();
    private readonly List<Light> _mutedSceneDirectionalLights = new List<Light>();
    private readonly List<Collider>[] _actWalkableColliders =
    {
        new List<Collider>(),
        new List<Collider>(),
        new List<Collider>(),
        new List<Collider>()
    };
    private Light _sunKeyLight;
    private HEndingHeroPuppet _puppet;

    // 환경 조명/안개 복구 캐시
    private bool _hasSavedAmbient = false;
    private UnityEngine.Rendering.AmbientMode _savedAmbientMode;
    private Color _savedAmbientLight;
    private float _savedAmbientIntensity;
    private bool _hasSavedFog = false;
    private bool _savedFogEnabled;
    private Color _savedFogColor;
    private FogMode _savedFogMode;
    private float _savedFogDensity;
    private float _savedFogStart;
    private float _savedFogEnd;

    // 카메라 추적 & 진동 제어
    private Vector3 _camFocusPos;
    private Vector3 _camOffset;
    private float _camSmoothSpeed = 6.0f;
    private float _camShakeTime = 0f;
    private float _camShakeDuration = 0.01f;
    private float _camShakeAmp = 0f;

    // UI 요소 (5_Renew 통일)
    private Canvas _canvas;
    private GameObject _modalRoot;
    private CanvasGroup _canvasGroup;
    private Image _teleportFlashImg;
    private TextMeshProUGUI _episodeBannerText;
    private Button _skipButton;
    private RectTransform _bottomNarrationBar;
    private Image _narrationPortraitImg;
    private TextMeshProUGUI _narrationSpeakerTag;
    private TextMeshProUGUI _narrationSubtitleText;
    private TextMeshProUGUI _pageDotsText;
    private Button _nextButton;
    private TextMeshProUGUI _nextBtnText;

    // 재생 상태 & 코루틴
    private bool _isPlaying = false;
    private int _currentSlideIndex = 0;
    private bool _isTyping = false;
    private bool _canAdvanceManually = false;
    private bool _nextSlideRequested = false;
    private Coroutine _sequenceRoutine;
    private Coroutine _typewriterRoutine;
    private Coroutine _actMotionRoutine;
    private Action _onCompleteCallback;

    public struct StorySlide
    {
        public int actNumber;
        public string episodeTag;
        public string episodeTitle;
        public string speaker;
        public string fullText;
        public string soundCue;
        public string voiceCue;
    }

    private static readonly StorySlide[] Slides = new StorySlide[]
    {
        new StorySlide
        {
            actNumber = 1,
            episodeTag = "EPISODE 01",
            episodeTitle = "왕국의 조사 임무",
            speaker = "수습 기사 토마스",
            fullText = "마을 사람들이 마왕성의 저주에 하나둘 사라지자, 왕국 수습 기사인 제가 조사를 맡았습니다.\n마왕성 정문 앞까지 찾아와 조심스레 성문을 열었지만, 어딘가 심상치 않았어요!",
            soundCue = "UI_DungeonStart",
            voiceCue = "Vo_Intro_Act1"
        },
        new StorySlide
        {
            actNumber = 2,
            episodeTag = "EPISODE 02",
            episodeTitle = "발밑의 룬 함정",
            speaker = "수습 기사 토마스",
            fullText = "성 안 어두운 회랑을 살피던 찰나, 바닥에 숨어 있던 마법 함정이 발동해 버렸습니다!\n발밑이 무너져 내리며 저는 아득한 마왕성 최하층으로 떨어지고 말았어요!",
            soundCue = null,
            voiceCue = "Vo_Intro_Act2"
        },
        new StorySlide
        {
            actNumber = 3,
            episodeTag = "EPISODE 03",
            episodeTitle = "최하층 지하 미궁",
            speaker = "수습 기사 토마스",
            fullText = "아야야... 눈을 떠 보니 용암과 뾰족한 함정이 도사리는 마왕성 지하 최하층이었어요.\n하지만 왕국 기사로서 포기할 순 없죠! 저 위 출구까지 반드시 올라갈 겁니다!",
            soundCue = null,
            voiceCue = "Vo_Intro_Act3"
        },
        new StorySlide
        {
            actNumber = 4,
            episodeTag = "EPISODE 04",
            episodeTitle = "차원 너머의 지휘관님",
            speaker = "수습 기사 토마스",
            fullText = "바로 그때, 품속 왕실 특성 마법서가 빛나며 차원 너머의 {PLAYER} 님과 저를 이어주었습니다!\n{PLAYER} 님의 특성 카드로 제 앞길을 열어주세요! 함께라면 저 꼭대기까지 반드시 올라갈 수 있어요!",
            soundCue = null,
            voiceCue = "Vo_Intro_Act4"
        }
    };

    /// <summary>외부에서 정적 호출로 3D 인트로 스토리 컷신을 실행합니다.</summary>
    public static void ShowCutscene(Action onComplete = null)
    {
        if (_instance == null)
        {
            var existing = FindFirstObjectByType<HDungeonStoryIntroCutscene>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
            }
            else
            {
                var go = new GameObject("[HDungeonStoryIntroCutscene]");
                _instance = go.AddComponent<HDungeonStoryIntroCutscene>();
            }
        }

        if (!_instance.gameObject.activeSelf)
            _instance.gameObject.SetActive(true);
        if (Application.isPlaying)
            DontDestroyOnLoad(_instance.gameObject);

        _instance._onCompleteCallback = onComplete;
        _instance.StartCutscene();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        if (Application.isPlaying)
            DontDestroyOnLoad(gameObject);
        gameObject.hideFlags = HideFlags.DontSave;
    }

    private void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        CleanupResources();
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        // 이전 씬에서 재생 중이던 컷신이 있으면 새 씬 시작 전에 정리 (새 씬의 Start에서 1스테이지 인트로를 새로 띄울 수 있게 함)
        _onCompleteCallback = null;
        if (_isPlaying) FinishCutscene(saveSeenFlag: false);
        else CleanupResources();
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    private void EnsureAssets()
    {
        if (fontAsset == null)
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (fontAsset == null)
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (_headerFont == null)
            _headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");

        _theme = HRenewUIThemeAssets.Load();
        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (_spriteSurprised == null)
            _spriteSurprised = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
    }

    private void StartCutscene()
    {
        StopRunningRoutines();
        CleanupResources();
        EnsureAssets();

        _isPlaying = true;
        _currentSlideIndex = 0;
        _isTyping = false;
        _canAdvanceManually = false;
        _nextSlideRequested = false;

        Build3DIntroStage();
        BuildCutsceneUI();

        _sequenceRoutine = StartCoroutine(IntroCutsceneRoutine());
    }

    private void StopRunningRoutines()
    {
        if (_sequenceRoutine != null) { StopCoroutine(_sequenceRoutine); _sequenceRoutine = null; }
        if (_typewriterRoutine != null) { StopCoroutine(_typewriterRoutine); _typewriterRoutine = null; }
        if (_actMotionRoutine != null) { StopCoroutine(_actMotionRoutine); _actMotionRoutine = null; }
        HSoundMng.StopVoice();
    }

    // =========================================================================
    // 1. 실시간 3D 인트로 무대 생성 (4막 세트 + 주인공 ch 퍼펫)
    // =========================================================================

    private void Build3DIntroStage()
    {
        _stageRoot = new GameObject("IntroDioramaStage");
        _stageRoot.transform.position = StageOrigin;

        _renderTexture = HCutsceneStageHelper.CreateStageRenderTexture(out _rtWidth, out _rtHeight, "RT_IntroDiorama");

        _skyTwilightMat = Resources.Load<Material>("EndingAssets/Materials/Sky_TwilightSunset");
        _skyAbyssMat = Resources.Load<Material>("EndingAssets/Materials/Sky_AbyssTeleport");
        _matDungeonAtlas = Resources.Load<Material>("EndingAssets/Materials/M_Ending_DungeonAtlas");
        _matMedievalAtlas = Resources.Load<Material>("EndingAssets/Materials/M_Ending_MedievalAtlas");

        var camObj = new GameObject("IntroStageCamera", typeof(Camera));
        camObj.transform.SetParent(_stageRoot.transform, false);
        _stageCamera = camObj.GetComponent<Camera>();
        _cameraSkybox = camObj.AddComponent<Skybox>();
        if (_skyTwilightMat != null)
        {
            _cameraSkybox.material = _skyTwilightMat;
            _stageCamera.clearFlags = CameraClearFlags.Skybox;
        }
        else
        {
            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = new Color(0.24f, 0.16f, 0.34f, 1f);
        }
        _stageCamera.fieldOfView = 44f;
        _stageCamera.nearClipPlane = 0.3f;
        _stageCamera.farClipPlane = 180f;
        _stageCamera.targetTexture = _renderTexture;
        if (_renderTexture != null && _renderTexture.height > 0)
            _stageCamera.aspect = (float)_renderTexture.width / _renderTexture.height;
        _stageCamera.depth = -10f;

        _camFocusPos = StageOrigin + new Vector3(0f, 1.15f, -1.5f);
        _camOffset = new Vector3(2.8f, 1.85f, -6.2f);

        HCutsceneStageHelper.MuteSceneDirectionalLights(_stageRoot.transform, _mutedSceneDirectionalLights);

        if (!_hasSavedAmbient)
        {
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbientLight = RenderSettings.ambientLight;
            _savedAmbientIntensity = RenderSettings.ambientIntensity;
            _hasSavedAmbient = true;
        }
        if (!_hasSavedFog)
        {
            _savedFogEnabled = RenderSettings.fog;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogDensity = RenderSettings.fogDensity;
            _savedFogStart = RenderSettings.fogStartDistance;
            _savedFogEnd = RenderSettings.fogEndDistance;
            _hasSavedFog = true;
        }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.48f, 0.42f, 0.62f, 1f);
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 68f;
        RenderSettings.fogColor = new Color(0.36f, 0.24f, 0.46f, 1f);

        _sunKeyLight = HCutsceneStageHelper.CreateDirectionalLight(
            _stageRoot.transform, "IntroSunKeyLight", new Vector3(32f, 148f, 0f), new Color(1.0f, 0.84f, 0.72f), 0.90f);

        Shader litShader = HCutsceneStageHelper.ResolveSafeLitShader();
        Shader unlitShader = HCutsceneStageHelper.ResolveSafeUnlitShader();
        _matPortalGlow = Resources.Load<Material>("EndingAssets/Materials/M_Ending_PortalGlow")
            ?? HCutsceneStageHelper.CreateColorMaterial(unlitShader, new Color(0.68f, 0.36f, 1.0f, 1f), new Color(1.25f, 0.55f, 2.0f, 1f), _allocatedMaterials);
        _matCrystalGlow = HCutsceneStageHelper.CreateColorMaterial(
            litShader, new Color(0.32f, 0.85f, 1.0f, 1f), new Color(0.24f, 0.72f, 1.45f, 1f), _allocatedMaterials);
        _crystalSpireMesh = HCutsceneStageHelper.CreateCrystalSpireMesh();

        BuildAct1StageSet();
        BuildAct2StageSet(unlitShader);
        BuildAct3StageSet(unlitShader);
        BuildAct4StageSet(litShader, unlitShader);

        _puppet = HCutsceneStageHelper.CreateHeroPuppet(_stageRoot.transform);
        Physics.SyncTransforms();
    }

    private GameObject SpawnIntroAsset(
        string resourcePath,
        Transform parent,
        string objName,
        Vector3 localPos,
        Vector3 localScale,
        Vector3? euler = null,
        Material overrideMat = null,
        int walkableActIndex = 0)
    {
        var list = (walkableActIndex >= 1 && walkableActIndex <= _actWalkableColliders.Length)
            ? _actWalkableColliders[walkableActIndex - 1]
            : null;
        return HCutsceneStageHelper.SpawnStageAsset(resourcePath, parent, objName, localPos, localScale, euler, overrideMat, list);
    }

    private float SampleActFloorY(int actNumber, Vector3 worldPos)
    {
        if (actNumber < 1 || actNumber > _actWalkableColliders.Length)
            return StageOrigin.y;
        return HCutsceneStageHelper.SampleFloorY(_actWalkableColliders[actNumber - 1], StageOrigin, worldPos);
    }

    // --- 1막: 왕국의 조사 임무 · 어두운 중세 요새 외곽 관문 도착 & 양문형 철제 성문 열고 잠입 ---
    private void BuildAct1StageSet()
    {
        _act1Group = new GameObject("IntroAct1_CastleEntrance");
        _act1Group.transform.SetParent(_stageRoot.transform, false);

        // 광역 암녹색 초원 언더레이 (타일 경계·원경 허공 노출 완전 차단)
        HCutsceneStageHelper.SpawnGroundUnderlay(_act1Group.transform, "Intro1GrassUnderlay",
            new Vector3(0f, -0.16f, 4f), new Vector2(130f, 110f), new Color(0.14f, 0.22f, 0.15f, 1f), _allocatedMaterials);

        // 빈칸 없이 맞물린 외곽 숲길 육각 지반 (내부 안뜰 구간만 제외하여 석판 위로 풀 돌출 방지)
        HCutsceneStageHelper.BuildHexGroundGrid(_act1Group.transform, -7, 7, -6, 6, 2.3f,
            _matMedievalAtlas, int.MinValue, _actWalkableColliders[0], excludeLocalXZ: new Rect(-5.2f, 0.4f, 10.4f, 8.6f));

        // 정문 진입 돌길 (전면 연속 배치로 문지방 좌우 틈 완전 제거, 윗면 y=+0.03)
        for (int gz = -2; gz <= 0; gz++)
        {
            SpawnIntroAsset("EndingAssets/Dungeon/floor_tile_large", _act1Group.transform, $"ApproachRoad_{gz}",
                new Vector3(0f, -0.02f, gz * 3.82f), new Vector3(1.05f, 1f, 1f), null, _matDungeonAtlas, walkableActIndex: 1);
        }
        // 성채 안뜰 바닥 전폭 석판 & 폐쇄된 성 내벽 (x=-9.6..+9.6, z=0.4..9.4 연속)
        for (int gx = -2; gx <= 2; gx++)
        {
            for (int gz = 0; gz <= 2; gz++)
            {
                SpawnIntroAsset("EndingAssets/Dungeon/floor_tile_large", _act1Group.transform, $"InnerHallFloor_{gx}_{gz}",
                    new Vector3(gx * 3.86f, -0.02f, 1.8f + gz * 3.86f), Vector3.one, null, _matDungeonAtlas, walkableActIndex: 1);
            }
        }
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InnerBackL", new Vector3(-3.8f, 0f, 8.8f), new Vector3(1.1f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InnerBackC", new Vector3(0f, 0f, 8.8f), new Vector3(1.1f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InnerBackR", new Vector3(3.8f, 0f, 8.8f), new Vector3(1.1f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InnerBackExtL", new Vector3(-6.4f, 0f, 7.6f), new Vector3(1.1f, 1.35f, 1f), new Vector3(0f, 35f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InnerBackExtR", new Vector3(6.4f, 0f, 7.6f), new Vector3(1.1f, 1.35f, 1f), new Vector3(0f, -35f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_corner", _act1Group.transform, "InnerSideL", new Vector3(-6.2f, 0f, 4.6f), new Vector3(1f, 1.35f, 1f), new Vector3(0f, 90f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_corner", _act1Group.transform, "InnerSideR", new Vector3(6.2f, 0f, 4.6f), new Vector3(1f, 1.35f, 1f), null, _matDungeonAtlas);

        var innerGlowObj = new GameObject("InnerHallOminousGlow", typeof(Light));
        innerGlowObj.transform.SetParent(_act1Group.transform, false);
        innerGlowObj.transform.localPosition = new Vector3(0f, 2.5f, 4.8f);
        var il = innerGlowObj.GetComponent<Light>();
        il.type = LightType.Point;
        il.color = new Color(0.56f, 0.30f, 1.0f);
        il.intensity = 2.8f;
        il.range = 11f;
        il.shadows = LightShadows.None;

        // 중세 요새 양문형 관문 & 양측 성벽·감시탑 (엔딩 1막 던전 아치형 성문과 완전히 다른 외관)
        var bastionGate = SpawnIntroAsset("EndingAssets/Medieval/wall_straight_gate", _act1Group.transform, "BastionGatehouse",
            new Vector3(0f, 0f, 0.8f), new Vector3(2.9f, 3.2f, 2.5f), null, _matMedievalAtlas);
        _act1DoorLeft = bastionGate != null ? bastionGate.transform.Find("wall_straight_gate_door_left") : null;
        _act1DoorRight = bastionGate != null ? bastionGate.transform.Find("wall_straight_gate_door_right") : null;
        if (_act1DoorLeft != null) _act1DoorLeft.localRotation = Quaternion.identity;
        if (_act1DoorRight != null) _act1DoorRight.localRotation = Quaternion.identity;

        SpawnIntroAsset("EndingAssets/Medieval/wall_straight", _act1Group.transform, "BastionWallL1", new Vector3(-5.7f, 0f, 0.8f), new Vector3(2.9f, 3.2f, 2.5f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/wall_straight", _act1Group.transform, "BastionWallR1", new Vector3(5.7f, 0f, 0.8f), new Vector3(2.9f, 3.2f, 2.5f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/wall_straight", _act1Group.transform, "BastionWallL2", new Vector3(-11.4f, 0f, 0.8f), new Vector3(2.9f, 3.2f, 2.5f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/wall_straight", _act1Group.transform, "BastionWallR2", new Vector3(11.4f, 0f, 0.8f), new Vector3(2.9f, 3.2f, 2.5f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/building_tower_A_blue", _act1Group.transform, "BastionTurretL", new Vector3(-3.8f, 0f, 0.4f), new Vector3(2.2f, 2.3f, 2.2f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/building_tower_A_blue", _act1Group.transform, "BastionTurretR", new Vector3(3.8f, 0f, 0.4f), new Vector3(2.2f, 2.3f, 2.2f), null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/building_castle_red", _act1Group.transform, "DemonKeepBehindL", new Vector3(-6.8f, 0f, 8.2f), Vector3.one * 2.8f, new Vector3(0f, 18f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/building_castle_red", _act1Group.transform, "DemonKeepBehindR", new Vector3(6.8f, 0f, 8.2f), Vector3.one * 2.8f, new Vector3(0f, -18f, 0f), _matMedievalAtlas);

        // 관문 앞 경계 횃불 & 보급 상자
        SpawnIntroAsset("EndingAssets/Dungeon/torch_lit", _act1Group.transform, "ExtTorchL", new Vector3(-2.3f, 0.2f, -0.7f), Vector3.one * 1.15f, null, _matDungeonAtlas);
        HCutsceneStageHelper.AddTorchFlame(_act1Group.transform, new Vector3(-2.3f, 0.85f, -0.7f), new Color(1.0f, 0.62f, 0.24f), 1.35f, 9.5f, 0.62f);
        SpawnIntroAsset("EndingAssets/Dungeon/torch_lit", _act1Group.transform, "ExtTorchR", new Vector3(2.3f, 0.2f, -0.7f), Vector3.one * 1.15f, null, _matDungeonAtlas);
        HCutsceneStageHelper.AddTorchFlame(_act1Group.transform, new Vector3(2.3f, 0.85f, -0.7f), new Color(1.0f, 0.62f, 0.24f), 1.35f, 9.5f, 0.62f);
        SpawnIntroAsset("EndingAssets/Dungeon/crates_stacked", _act1Group.transform, "FrontierCratesL", new Vector3(-3.0f, 0f, -2.5f), Vector3.one * 0.88f, new Vector3(0f, 24f, 0f), _matDungeonAtlas);

        // 바깥 요새 숲 & 원경 산맥
        SpawnIntroAsset("EndingAssets/Medieval/trees_A_large", _act1Group.transform, "ExtTreesL1", new Vector3(-5.8f, 0f, -3.5f), Vector3.one * 2.5f, new Vector3(0f, 20f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/trees_B_large", _act1Group.transform, "ExtTreesR1", new Vector3(5.8f, 0f, -4.0f), Vector3.one * 2.5f, new Vector3(0f, -35f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/trees_B_large", _act1Group.transform, "ExtTreesL2", new Vector3(-8.2f, 0f, -7.2f), Vector3.one * 2.7f, new Vector3(0f, 55f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/trees_A_large", _act1Group.transform, "ExtTreesR2", new Vector3(8.2f, 0f, -7.6f), Vector3.one * 2.7f, new Vector3(0f, -18f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/rock_single_A", _act1Group.transform, "ExtRockL", new Vector3(-3.3f, 0f, -5.2f), Vector3.one * 2.2f, null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/rock_single_B", _act1Group.transform, "ExtRockR", new Vector3(3.4f, 0f, -5.8f), Vector3.one * 2.1f, new Vector3(0f, 60f, 0f), _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/hills_A_trees", _act1Group.transform, "HorizonHillL", new Vector3(-16f, -0.8f, 16f), Vector3.one * 5.0f, null, _matMedievalAtlas);
        SpawnIntroAsset("EndingAssets/Medieval/mountain_B_grass_trees", _act1Group.transform, "HorizonMountR", new Vector3(16f, -0.8f, 18f), Vector3.one * 5.6f, new Vector3(0f, -24f, 0f), _matMedievalAtlas);
    }

    // --- 2막: 마왕성 내부 회랑 조사 중 룬 함정 발동 → 바닥 붕괴 추락 (창문·수직 갱도 외벽 완전 밀폐) ---
    private void BuildAct2StageSet(Shader unlit)
    {
        _act2Group = new GameObject("IntroAct2_TrapCorridor");
        _act2Group.transform.SetParent(_stageRoot.transform, false);

        // 회랑 바닥 (중앙 (0,0)만 _act2TrapTile로 분리, 외곽 gx=-2..2 확대 배치로 측면 카메라 틈 차단)
        for (int gx = -2; gx <= 2; gx++)
        {
            for (int gz = -2; gz <= 3; gz++)
            {
                bool isCenterTrap = (gx == 0 && gz == 0);
                bool useBroken = !isCenterTrap && ((gx + gz) % 2 != 0);
                string tileAsset = useBroken ? "EndingAssets/Dungeon/floor_tile_small_broken_A" : "EndingAssets/Dungeon/floor_tile_large";
                Vector3 tileScale = useBroken ? new Vector3(2f, 1f, 2f) : Vector3.one;
                float yPos = isCenterTrap ? -0.045f : -0.05f;
                var tile = SpawnIntroAsset(tileAsset, _act2Group.transform, isCenterTrap ? "TrapCenterSlab" : $"CorridorTile_{gx}_{gz}",
                    new Vector3(gx * 3.96f, yPos, gz * 3.96f), tileScale, null, _matDungeonAtlas, walkableActIndex: 2);
                if (isCenterTrap && tile != null)
                    _act2TrapTile = tile.transform;
            }
        }

        // 중앙 함정 (0,0,0) 하부 4면 수직 석조 수갱 & 심연 바닥 (추락 시 구멍 너머 빈 하늘 노출 차단)
        Material shaftMat = HCutsceneStageHelper.CreateColorMaterial(
            HCutsceneStageHelper.ResolveSafeLitShader(), new Color(0.09f, 0.07f, 0.14f, 1f), new Color(0.02f, 0.01f, 0.04f, 1f), _allocatedMaterials);
        Material pitFloorMat = HCutsceneStageHelper.CreateColorMaterial(
            unlit, new Color(0.03f, 0.02f, 0.06f, 1f), new Color(0.02f, 0.01f, 0.04f, 1f), _allocatedMaterials);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, _act2Group.transform, "TrapShaftWallN",
            new Vector3(0f, -7.2f, 2.08f), new Vector3(4.5f, 14.3f, 0.45f), shaftMat);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, _act2Group.transform, "TrapShaftWallS",
            new Vector3(0f, -7.2f, -2.08f), new Vector3(4.5f, 14.3f, 0.45f), shaftMat);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, _act2Group.transform, "TrapShaftWallL",
            new Vector3(-2.08f, -7.2f, 0f), new Vector3(0.45f, 14.3f, 4.5f), shaftMat);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, _act2Group.transform, "TrapShaftWallR",
            new Vector3(2.08f, -7.2f, 0f), new Vector3(0.45f, 14.3f, 4.5f), shaftMat);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Quad, _act2Group.transform, "TrapShaftBottomAbyss",
            new Vector3(0f, -14.3f, 0f), new Vector3(14f, 14f, 1f), pitFloorMat, new Vector3(90f, 0f, 0f));

        // 좌우 회랑 아치 성벽 & 창문 너머 외벽 밀폐 (빈 하늘이 아닌 어두운 회랑 외실 노출)
        float[] segZ = { -4.0f, 0f, 4.0f };
        for (int i = 0; i < segZ.Length; i++)
        {
            string wAsset = (i == 1) ? "EndingAssets/Dungeon/wall_archedwindow_open" : "EndingAssets/Dungeon/wall_arched";
            SpawnIntroAsset(wAsset, _act2Group.transform, $"CorridorWallL_{i}", new Vector3(-4.4f, 0f, segZ[i]), new Vector3(1f, 1.25f, 1f), new Vector3(0f, 90f, 0f), _matDungeonAtlas);
            SpawnIntroAsset(wAsset, _act2Group.transform, $"CorridorWallR_{i}", new Vector3(4.4f, 0f, segZ[i]), new Vector3(1f, 1.25f, 1f), new Vector3(0f, -90f, 0f), _matDungeonAtlas);
            SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, $"CorridorOuterSealL_{i}", new Vector3(-6.2f, 0f, segZ[i]), new Vector3(1.1f, 1.35f, 1f), new Vector3(0f, 90f, 0f), _matDungeonAtlas);
            SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, $"CorridorOuterSealR_{i}", new Vector3(6.2f, 0f, segZ[i]), new Vector3(1.1f, 1.35f, 1f), new Vector3(0f, -90f, 0f), _matDungeonAtlas);
        }
        SpawnIntroAsset("EndingAssets/Dungeon/wall_doorway", _act2Group.transform, "CorridorFarGate", new Vector3(0f, 0f, 7.8f), new Vector3(1.25f, 1.25f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, "CorridorFarBackdropL", new Vector3(-2.0f, 0f, 11.4f), new Vector3(1.2f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, "CorridorFarBackdropR", new Vector3(2.0f, 0f, 11.4f), new Vector3(1.2f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, "CorridorBackSealL", new Vector3(-2.0f, 0f, -9.2f), new Vector3(1.2f, 1.35f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act2Group.transform, "CorridorBackSealR", new Vector3(2.0f, 0f, -9.2f), new Vector3(1.2f, 1.35f, 1f), null, _matDungeonAtlas);

        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act2Group.transform, "CorPillarFL", new Vector3(-3.2f, 0f, 2.2f), new Vector3(0.95f, 1.25f, 0.95f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act2Group.transform, "CorPillarFR", new Vector3(3.2f, 0f, 2.2f), new Vector3(0.95f, 1.25f, 0.95f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act2Group.transform, "CorPillarBL", new Vector3(-3.2f, 0f, -2.2f), new Vector3(0.95f, 1.25f, 0.95f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act2Group.transform, "CorPillarBR", new Vector3(3.2f, 0f, -2.2f), new Vector3(0.95f, 1.25f, 0.95f), null, _matDungeonAtlas);

        SpawnIntroAsset("EndingAssets/Dungeon/crates_stacked", _act2Group.transform, "CorCrates", new Vector3(-2.7f, 0f, -0.4f), Vector3.one * 0.9f, new Vector3(0f, 28f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/chest_gold", _act2Group.transform, "CorChest", new Vector3(2.8f, 0f, 1.1f), Vector3.one * 0.78f, new Vector3(0f, -35f, 0f), _matDungeonAtlas);

        Vector3[] torchSpots =
        {
            new Vector3(-3.3f, 0.4f, -2.2f), new Vector3(3.3f, 0.4f, -2.2f),
            new Vector3(-3.3f, 0.4f, 2.2f), new Vector3(3.3f, 0.4f, 2.2f)
        };
        for (int i = 0; i < torchSpots.Length; i++)
        {
            SpawnIntroAsset("EndingAssets/Dungeon/torch_lit", _act2Group.transform, $"CorTorch_{i}", torchSpots[i], Vector3.one * 1.05f, null, _matDungeonAtlas);
            HCutsceneStageHelper.AddTorchFlame(_act2Group.transform, torchSpots[i] + Vector3.up * 0.62f, new Color(0.75f, 0.52f, 1.0f), 1.3f, 9.0f, 0.62f);
        }

        // 숨겨진 바닥 함정 룬 (발동 순간 0 -> 1.15 -> 1.0 개방)
        var trapObj = new GameObject("TrapRuneCircle");
        trapObj.transform.SetParent(_act2Group.transform, false);
        trapObj.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        trapObj.transform.localScale = Vector3.zero;
        _act2TrapRune = trapObj.transform;

        Material warnMat = HCutsceneStageHelper.CreateColorMaterial(unlit, new Color(1.0f, 0.28f, 0.42f, 1f), new Color(1.8f, 0.35f, 0.65f, 1f), _allocatedMaterials);
        HCutsceneStageHelper.CreateRuneCircleRing(trapObj.transform, "TrapOuterRing", 2.0f, 0.14f, _matPortalGlow);
        HCutsceneStageHelper.CreateRuneCircleRing(trapObj.transform, "TrapInnerRing", 1.2f, 0.10f, warnMat);

        var tLightObj = new GameObject("TrapWarningLight", typeof(Light));
        tLightObj.transform.SetParent(trapObj.transform, false);
        tLightObj.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        _act2TrapLight = tLightObj.GetComponent<Light>();
        _act2TrapLight.type = LightType.Point;
        _act2TrapLight.color = new Color(0.88f, 0.30f, 0.95f);
        _act2TrapLight.intensity = 0f;
        _act2TrapLight.range = 10f;
        _act2TrapLight.shadows = LightShadows.None;
    }

    // --- 3막: 용암·뾰족한 가시 함정이 가득한 지하 최하층 동굴 & 수직 절벽 위 높은 탈출구 ---
    private void BuildAct3StageSet(Shader unlit)
    {
        _act3Group = new GameObject("IntroAct3_BottomAbyss");
        _act3Group.transform.SetParent(_stageRoot.transform, false);

        // 심연 최하층을 원경 안개 밖까지 완전히 메우는 광역 용암 해자 (y=-0.42f)
        Material lavaMat = HCutsceneStageHelper.CreateColorMaterial(unlit, new Color(0.95f, 0.28f, 0.07f, 1f), new Color(1.30f, 0.34f, 0.05f, 1f), _allocatedMaterials);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Quad, _act3Group.transform, "AbyssLavaFloor",
            new Vector3(0f, -0.42f, 10f), new Vector3(130f, 130f, 1f), lavaMat, new Vector3(90f, 0f, 0f));

        var lavaGlowObj = new GameObject("LavaBounceLight", typeof(Light));
        lavaGlowObj.transform.SetParent(_act3Group.transform, false);
        lavaGlowObj.transform.localPosition = new Vector3(0f, 1.2f, -1.8f);
        var lg = lavaGlowObj.GetComponent<Light>();
        lg.type = LightType.Point;
        lg.color = new Color(1.0f, 0.42f, 0.14f);
        lg.intensity = 2.2f;
        lg.range = 16f;
        lg.shadows = LightShadows.None;

        // 중앙 용암 섬 암반 기단 + 연속 석조 발판 (walkableActIndex: 3)
        Material basaltMat = HCutsceneStageHelper.CreateColorMaterial(
            HCutsceneStageHelper.ResolveSafeLitShader(), new Color(0.16f, 0.13f, 0.20f, 1f), null, _allocatedMaterials);
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, _act3Group.transform, "IslandBasaltPlinth",
            new Vector3(0f, -0.32f, 0f), new Vector3(12.2f, 0.56f, 12.2f), basaltMat);
        for (int gx = -1; gx <= 1; gx++)
        {
            for (int gz = -1; gz <= 1; gz++)
            {
                bool useBroken = ((gx + gz) % 2 != 0);
                string tileAsset = useBroken ? "EndingAssets/Dungeon/floor_tile_small_broken_A" : "EndingAssets/Dungeon/floor_tile_large";
                Vector3 tileScale = useBroken ? new Vector3(2f, 1f, 2f) : Vector3.one;
                SpawnIntroAsset(tileAsset, _act3Group.transform, $"BottomPlat_{gx}_{gz}",
                    new Vector3(gx * 3.88f, -0.05f, gz * 3.88f), tileScale, null, _matDungeonAtlas, walkableActIndex: 3);
            }
        }
        // 용암 위 디딤돌 암초 & 현무암 바위군
        SpawnIntroAsset("EndingAssets/Dungeon/floor_tile_large", _act3Group.transform, "SteppingPlatL", new Vector3(-6.4f, -0.10f, 5.4f), new Vector3(0.85f, 1f, 0.85f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/floor_tile_small_broken_A", _act3Group.transform, "SteppingPlatR", new Vector3(6.6f, -0.10f, 5.8f), new Vector3(1.65f, 1f, 1.65f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/rubble_large", _act3Group.transform, "LavaRock_0", new Vector3(-9.5f, -0.45f, 9.0f), Vector3.one * 1.25f, new Vector3(0f, 25f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/rubble_half", _act3Group.transform, "LavaRock_1", new Vector3(9.8f, -0.45f, 8.5f), Vector3.one * 1.35f, new Vector3(0f, -45f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/rubble_large", _act3Group.transform, "LavaRock_2", new Vector3(-8.5f, -0.45f, 1.8f), Vector3.one * 1.05f, new Vector3(0f, 80f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/rubble_half", _act3Group.transform, "LavaRock_3", new Vector3(9.2f, -0.45f, 2.2f), Vector3.one * 1.15f, new Vector3(0f, -75f, 0f), _matDungeonAtlas);

        // 뾰족한 지하 함정 석주 & 적열 마그마 가시 군락 (엔딩 4막 푸른 수정·계단과 완전 차별화)
        Material magmaSpireMat = HCutsceneStageHelper.CreateColorMaterial(
            HCutsceneStageHelper.ResolveSafeLitShader(), new Color(0.95f, 0.34f, 0.12f, 1f), new Color(1.45f, 0.38f, 0.08f, 1f), _allocatedMaterials);
        HCutsceneStageHelper.SpawnCrystalCluster(_act3Group.transform, new Vector3(-3.3f, 0f, 2.6f), 1.15f, new Vector3(0f, 22f, 0f), _crystalSpireMesh, magmaSpireMat);
        HCutsceneStageHelper.SpawnCrystalCluster(_act3Group.transform, new Vector3(3.5f, 0f, 2.4f), 1.20f, new Vector3(0f, -28f, 0f), _crystalSpireMesh, magmaSpireMat);
        HCutsceneStageHelper.SpawnCrystalCluster(_act3Group.transform, new Vector3(-6.2f, -0.05f, 5.2f), 1.0f, new Vector3(0f, 60f, 0f), _crystalSpireMesh, magmaSpireMat);
        HCutsceneStageHelper.SpawnCrystalCluster(_act3Group.transform, new Vector3(6.4f, -0.05f, 5.5f), 1.05f, new Vector3(0f, -50f, 0f), _crystalSpireMesh, magmaSpireMat);
        SpawnIntroAsset("EndingAssets/Dungeon/column", _act3Group.transform, "HazardColumnL", new Vector3(-4.2f, 0f, 3.8f), new Vector3(1.2f, 2.2f, 1.2f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/column", _act3Group.transform, "HazardColumnR", new Vector3(4.4f, 0f, 4.0f), new Vector3(1.2f, 2.0f, 1.2f), null, _matDungeonAtlas);

        // 계단 없이 용암 속에서 깎아지른 듯 솟은 거대 절벽 성탑 & 상층 황금 탈출구 (y=-0.45부터 지반 접지)
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "TowerFoundationL", new Vector3(-1.4f, -0.45f, 12.2f), new Vector3(1.25f, 1.16f, 1.15f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "TowerFoundationC", new Vector3(1.4f, -0.45f, 12.2f), new Vector3(1.25f, 1.16f, 1.15f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "TowerFoundationR", new Vector3(4.2f, -0.45f, 12.2f), new Vector3(1.25f, 1.16f, 1.15f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/floor_tile_large", _act3Group.transform, "TowerUpperDeck", new Vector3(1.4f, 4.10f, 11.7f), new Vector3(2.2f, 1f, 0.75f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "HighExitWingL", new Vector3(-2.4f, 4.12f, 12.1f), new Vector3(1.25f, 1.28f, 1.15f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_arched", _act3Group.transform, "HighExitArch", new Vector3(1.4f, 4.12f, 12.0f), new Vector3(1.30f, 1.28f, 1.1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "HighExitWingR", new Vector3(5.2f, 4.12f, 12.1f), new Vector3(1.25f, 1.28f, 1.15f), null, _matDungeonAtlas);

        // 동굴 외곽 수직 절벽 성벽 실루엣 (지평선 절단 방지)
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "CavernCliffLL", new Vector3(-10.5f, -0.45f, 15.0f), new Vector3(1.6f, 2.2f, 1.2f), new Vector3(0f, 28f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "CavernCliffL", new Vector3(-5.8f, -0.45f, 14.2f), new Vector3(1.5f, 2.0f, 1.2f), new Vector3(0f, 16f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "CavernCliffR", new Vector3(8.5f, -0.45f, 14.0f), new Vector3(1.5f, 2.1f, 1.2f), new Vector3(0f, -18f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act3Group.transform, "CavernCliffRR", new Vector3(13.2f, -0.45f, 15.2f), new Vector3(1.6f, 2.2f, 1.2f), new Vector3(0f, -32f, 0f), _matDungeonAtlas);

        var exitBeacon = new GameObject("HighExitBeaconLight", typeof(Light));
        exitBeacon.transform.SetParent(_act3Group.transform, false);
        exitBeacon.transform.localPosition = new Vector3(1.4f, 5.8f, 10.6f);
        var eb = exitBeacon.GetComponent<Light>();
        eb.type = LightType.Point;
        eb.color = new Color(1.0f, 0.78f, 0.34f);
        eb.intensity = 3.4f;
        eb.range = 14f;
        eb.shadows = LightShadows.None;

        Vector3[] torches = { new Vector3(-3.2f, 0.35f, 3.2f), new Vector3(4.0f, 0.35f, 4.6f) };
        for (int i = 0; i < torches.Length; i++)
        {
            SpawnIntroAsset("EndingAssets/Dungeon/torch_lit", _act3Group.transform, $"AbyssTorch_{i}", torches[i], Vector3.one * 1.05f, null, _matDungeonAtlas);
            HCutsceneStageHelper.AddTorchFlame(_act3Group.transform, torches[i] + Vector3.up * 0.60f, new Color(1.0f, 0.60f, 0.25f), 1.4f, 10f, 0.68f);
        }
    }

    // --- 4막: 밀폐된 고대 왕실 성소에서 특성 마법서·카드 유물 각성 → 차원 너머 지휘관과 공명 ---
    private void BuildAct4StageSet(Shader lit, Shader unlit)
    {
        _act4Group = new GameObject("IntroAct4_CommanderBond");
        _act4Group.transform.SetParent(_stageRoot.transform, false);
        _act4FloatingCards.Clear();
        _act4Grimoire = null;

        // 하부 어두운 성소 지반 언더레이 (바닥 틈새·계단 뒤 빈 구멍 완전 제거)
        HCutsceneStageHelper.SpawnGroundUnderlay(_act4Group.transform, "Intro4SanctumUnderlay",
            new Vector3(0f, -0.18f, 4f), new Vector2(110f, 110f), new Color(0.08f, 0.06f, 0.14f, 1f), _allocatedMaterials);

        // 광폭 고대 왕실 성소 석판 바닥 (gx=-3..3, gz=-2..4, 3.88m 겹침으로 바닥 구멍 0%)
        for (int gx = -3; gx <= 3; gx++)
        {
            for (int gz = -2; gz <= 4; gz++)
            {
                bool useBroken = (Mathf.Abs(gx) >= 2 && (gx + gz) % 2 != 0);
                string tileAsset = useBroken ? "EndingAssets/Dungeon/floor_tile_small_broken_A" : "EndingAssets/Dungeon/floor_tile_large";
                Vector3 tileScale = useBroken ? new Vector3(2f, 1f, 2f) : Vector3.one;
                SpawnIntroAsset(tileAsset, _act4Group.transform, $"BondPlaza_{gx}_{gz}",
                    new Vector3(gx * 3.88f, -0.05f, gz * 3.88f), tileScale, null, _matDungeonAtlas, walkableActIndex: 4);
            }
        }

        // 밀폐형 왕실 수호 성소 후방 아치 제단 & 대칭 붉은 왕국 깃발·황금 방패 문장 (엔딩 4막 계단 유적과 완전 차별화)
        SpawnIntroAsset("EndingAssets/Dungeon/wall_arched", _act4Group.transform, "SanctumCenterArch", new Vector3(0f, 0f, 8.6f), new Vector3(1.25f, 1.30f, 1.1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "SanctumCenterBacking", new Vector3(0f, 0f, 9.8f), new Vector3(1.45f, 1.40f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act4Group.transform, "SanctumPierL", new Vector3(-4.4f, 0f, 8.0f), new Vector3(1.1f, 1.30f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall_pillar", _act4Group.transform, "SanctumPierR", new Vector3(4.4f, 0f, 8.0f), new Vector3(1.1f, 1.30f, 1f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "SanctumConnectorL", new Vector3(-6.2f, 0f, 6.4f), new Vector3(1.2f, 1.30f, 1f), new Vector3(0f, 32f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "SanctumConnectorR", new Vector3(6.2f, 0f, 6.4f), new Vector3(1.2f, 1.30f, 1f), new Vector3(0f, -32f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "SanctumWingL", new Vector3(-7.6f, 0f, 3.2f), new Vector3(1.2f, 1.30f, 1f), new Vector3(0f, 65f, 0f), _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "SanctumWingR", new Vector3(7.6f, 0f, 3.2f), new Vector3(1.2f, 1.30f, 1f), new Vector3(0f, -65f, 0f), _matDungeonAtlas);

        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act4Group.transform, "BondPillarL", new Vector3(-3.8f, 0f, 3.6f), new Vector3(0.98f, 1.25f, 0.98f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/pillar_decorated", _act4Group.transform, "BondPillarR", new Vector3(3.8f, 0f, 3.6f), new Vector3(0.98f, 1.25f, 0.98f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/banner_patternA_red", _act4Group.transform, "SanctumBannerL", new Vector3(-3.2f, 0.5f, 7.6f), Vector3.one * 0.95f, null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/banner_patternA_red", _act4Group.transform, "SanctumBannerR", new Vector3(3.2f, 0.5f, 7.6f), Vector3.one * 0.95f, null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/sword_shield_gold", _act4Group.transform, "RoyalCrestC", new Vector3(0f, 2.3f, 9.1f), Vector3.one * 1.15f, null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/column", _act4Group.transform, "ShrineBrazierL", new Vector3(-2.4f, 0f, 4.8f), new Vector3(0.95f, 0.72f, 0.95f), null, _matDungeonAtlas);
        SpawnIntroAsset("EndingAssets/Dungeon/column", _act4Group.transform, "ShrineBrazierR", new Vector3(2.4f, 0f, 4.8f), new Vector3(0.95f, 0.72f, 0.95f), null, _matDungeonAtlas);

        Vector3[] torches = { new Vector3(-3.5f, 0.35f, 3.0f), new Vector3(3.5f, 0.35f, 3.0f) };
        for (int i = 0; i < torches.Length; i++)
        {
            SpawnIntroAsset("EndingAssets/Dungeon/torch_lit", _act4Group.transform, $"BondTorch_{i}", torches[i], Vector3.one * 1.05f, null, _matDungeonAtlas);
            HCutsceneStageHelper.AddTorchFlame(_act4Group.transform, torches[i] + Vector3.up * 0.60f, new Color(1.0f, 0.76f, 0.36f), 1.4f, 10f, 0.65f);
        }

        // 중앙 황금·청록 공명 마법진 & 펼쳐진 왕실 특성 마법서 + 3D 부유 특성 카드 유물 3기
        var bondObj = new GameObject("BondRelicGroup");
        bondObj.transform.SetParent(_act4Group.transform, false);
        bondObj.transform.localPosition = new Vector3(0f, 0.03f, 1.35f);
        bondObj.transform.localScale = Vector3.zero;
        _act4BondGroup = bondObj.transform;

        Material goldRuneMat = HCutsceneStageHelper.CreateColorMaterial(unlit, new Color(1.0f, 0.84f, 0.32f, 1f), new Color(1.5f, 1.05f, 0.22f, 1f), _allocatedMaterials);
        Material cyanRuneMat = HCutsceneStageHelper.CreateColorMaterial(unlit, new Color(0.36f, 0.92f, 1.0f, 1f), new Color(0.50f, 1.35f, 2.0f, 1f), _allocatedMaterials);
        Material cardFrameMat = HCutsceneStageHelper.CreateColorMaterial(lit, new Color(0.95f, 0.78f, 0.30f, 1f), new Color(0.45f, 0.32f, 0.08f, 1f), _allocatedMaterials);
        Material cardCoreMat = HCutsceneStageHelper.CreateColorMaterial(lit, new Color(0.18f, 0.14f, 0.28f, 1f), null, _allocatedMaterials);
        Material pageMat = HCutsceneStageHelper.CreateColorMaterial(lit, new Color(0.96f, 0.90f, 0.76f, 1f), new Color(0.28f, 0.22f, 0.12f, 1f), _allocatedMaterials);

        _act4RuneOuter = HCutsceneStageHelper.CreateRuneCircleRing(bondObj.transform, "BondGoldRing", 1.65f, 0.12f, goldRuneMat);
        _act4RuneInner = HCutsceneStageHelper.CreateRuneCircleRing(bondObj.transform, "BondCyanRing", 1.00f, 0.09f, cyanRuneMat);

        // 중앙 공중 부유 펼쳐진 왕실 마법서 (회전 카드 링 위쪽 1.70m에 띄워 실루엣 분리)
        var grimoireObj = new GameObject("RoyalTraitGrimoire");
        grimoireObj.transform.SetParent(bondObj.transform, false);
        grimoireObj.transform.localPosition = new Vector3(0f, 1.70f, 0f);
        grimoireObj.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
        _act4Grimoire = grimoireObj.transform;
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, grimoireObj.transform, "CoverL",
            new Vector3(-0.23f, 0f, 0f), new Vector3(0.44f, 0.04f, 0.56f), cardFrameMat, new Vector3(0f, 0f, -14f));
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, grimoireObj.transform, "CoverR",
            new Vector3(0.23f, 0f, 0f), new Vector3(0.44f, 0.04f, 0.56f), cardFrameMat, new Vector3(0f, 0f, 14f));
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, grimoireObj.transform, "PageL",
            new Vector3(-0.21f, 0.03f, 0f), new Vector3(0.38f, 0.03f, 0.48f), pageMat, new Vector3(0f, 0f, -14f));
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, grimoireObj.transform, "PageR",
            new Vector3(0.21f, 0.03f, 0f), new Vector3(0.38f, 0.03f, 0.48f), pageMat, new Vector3(0f, 0f, 14f));
        HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, grimoireObj.transform, "SpineGem",
            new Vector3(0f, 0.06f, 0f), new Vector3(0.11f, 0.11f, 0.11f), cyanRuneMat, new Vector3(0f, 0f, 45f));

        for (int c = 0; c < 3; c++)
        {
            var card = new GameObject($"TraitCardRelic_{c}");
            card.transform.SetParent(bondObj.transform, false);
            float ang = c * 120f * Mathf.Deg2Rad;
            card.transform.localPosition = new Vector3(Mathf.Sin(ang) * 1.05f, 1.28f + (c % 2) * 0.20f, Mathf.Cos(ang) * 0.78f);
            card.transform.localRotation = Quaternion.Euler(6f, c * 120f, -8f);

            HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, card.transform, "GoldRim",
                Vector3.zero, new Vector3(0.56f, 0.80f, 0.05f), cardFrameMat);
            HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, card.transform, "DarkFace",
                Vector3.zero, new Vector3(0.46f, 0.68f, 0.07f), cardCoreMat);
            HCutsceneStageHelper.CreateDecorPrimitive(PrimitiveType.Cube, card.transform, "RuneGem",
                Vector3.zero, new Vector3(0.18f, 0.18f, 0.10f), cyanRuneMat, new Vector3(0f, 0f, 45f));

            _act4FloatingCards.Add(card.transform);
        }

        var bLightObj = new GameObject("BondAwakenLight", typeof(Light));
        bLightObj.transform.SetParent(bondObj.transform, false);
        bLightObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        _act4BondLight = bLightObj.GetComponent<Light>();
        _act4BondLight.type = LightType.Point;
        _act4BondLight.color = new Color(1.0f, 0.82f, 0.38f);
        _act4BondLight.intensity = 0f;
        _act4BondLight.range = 12f;
        _act4BondLight.shadows = LightShadows.None;
    }

    // =========================================================================
    // 2. UI 캔버스 & 하단 5_Renew 자막 바 구성 (공용 빌더 활용)
    // =========================================================================

    private void BuildCutsceneUI()
    {
        var ui = HCutsceneStageHelper.BuildCutsceneUIShell(
            "IntroCutscene_Canvas", 950, "IntroModalRoot", "Intro3DStageView",
            _renderTexture, fontAsset, _theme, _spriteGuide,
            OnNextButtonClicked, OnSkipClicked);
        _canvas = ui.canvas;
        _modalRoot = ui.modalRoot;
        _canvasGroup = ui.canvasGroup;
        _stageRawImage = ui.stageRawImage;
        _teleportFlashImg = ui.teleportFlashImg;
        _episodeBannerText = ui.episodeBannerText;
        _skipButton = ui.skipButton;
        _bottomNarrationBar = ui.bottomNarrationBar;
        _narrationPortraitImg = ui.portraitImg;
        _narrationSpeakerTag = ui.speakerTagText;
        _pageDotsText = ui.pageDotsText;
        _narrationSubtitleText = ui.subtitleText;
        _nextButton = ui.nextButton;
        _nextBtnText = ui.nextBtnText;
    }

    // =========================================================================
    // 3. 컷신 시퀀스 재생 + 카메라/진동/애니메이션 제어
    // =========================================================================

    private void Update()
    {
        if (!_isPlaying) return;

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        HCutsceneStageHelper.SyncRenderTextureToScreenAspect(
            _stageCamera, _stageRawImage, ref _renderTexture, ref _rtWidth, ref _rtHeight, "RT_IntroDiorama");
        UpdateAmbientStageEffects(dt);
        UpdateCameraTracking(dt);

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                OnNextButtonClicked();
            else if (kb.escapeKey.wasPressedThisFrame)
                OnSkipClicked();
        }
    }

    private void TriggerStageShake(float duration, float amplitude)
    {
        _camShakeTime = Mathf.Max(_camShakeTime, duration);
        _camShakeDuration = Mathf.Max(0.01f, _camShakeTime);
        _camShakeAmp = Mathf.Max(_camShakeAmp, amplitude);
    }

    private void UpdateCameraTracking(float dt)
    {
        if (_stageCamera == null || _puppet == null) return;
        Vector3 currentLookTarget = Vector3.Lerp(_stageCamera.transform.position - _camOffset, _camFocusPos, dt * _camSmoothSpeed);
        Vector3 shakeOffset = Vector3.zero;
        if (_camShakeTime > 0f)
        {
            _camShakeTime = Mathf.Max(0f, _camShakeTime - dt);
            float tNorm = Mathf.Clamp01(_camShakeTime / _camShakeDuration);
            float factor = _camShakeAmp * (tNorm * tNorm);
            shakeOffset = new Vector3(
                Mathf.Sin(Time.unscaledTime * 28f) * factor,
                Mathf.Cos(Time.unscaledTime * 35f) * factor * 0.65f,
                0f);
        }
        _stageCamera.transform.position = currentLookTarget + _camOffset + shakeOffset;
        _stageCamera.transform.LookAt(currentLookTarget + shakeOffset * 0.35f);
    }

    private void UpdateAmbientStageEffects(float dt)
    {
        float t = Time.unscaledTime;

        if (_act2Group != null && _act2Group.activeInHierarchy && _act2TrapRune != null)
        {
            _act2TrapRune.Rotate(0f, dt * 65f, 0f, Space.Self);
        }

        if (_act4Group != null && _act4Group.activeInHierarchy)
        {
            if (_act4RuneOuter != null) _act4RuneOuter.Rotate(0f, dt * 32f, 0f, Space.Self);
            if (_act4RuneInner != null) _act4RuneInner.Rotate(0f, -dt * 52f, 0f, Space.Self);
            if (_act4Grimoire != null)
            {
                _act4Grimoire.localPosition = new Vector3(0f, 1.70f + Mathf.Sin(t * 1.9f) * 0.08f, 0f);
                _act4Grimoire.localRotation = Quaternion.Euler(28f, Mathf.Sin(t * 1.1f) * 20f, Mathf.Sin(t * 1.6f) * 6f);
            }
            for (int i = 0; i < _act4FloatingCards.Count; i++)
            {
                var card = _act4FloatingCards[i];
                if (card == null) continue;
                float a = t * 0.85f + i * (Mathf.PI * 2f / 3f);
                card.localPosition = new Vector3(Mathf.Sin(a) * 1.05f, 1.12f + Mathf.Sin(t * 2.1f + i) * 0.12f, Mathf.Cos(a) * 0.78f);
                card.Rotate(0f, dt * 42f, 0f, Space.Self);
            }
        }
    }

    private IEnumerator IntroCutsceneRoutine()
    {
        if (HSceneLoadingOverlay.IsLoadingActive)
        {
            // 씬 로딩 커튼이 걷히는 동안 1스테이지 배경이 먼저 비치지 않도록 1막 무대를 즉시 올리고 로딩 완료 후 대사·음성을 시작
            ApplyActVisuals(Slides[0], startMotion: false);
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;

            while (HSceneLoadingOverlay.IsLoadingActive)
            {
                if (!_isPlaying) yield break;
                yield return null;
            }
        }
        else if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.DOFade(1f, 0.45f).SetUpdate(true);
        }

        for (int i = 0; i < Slides.Length; i++)
        {
            _currentSlideIndex = i;
            var slide = Slides[i];

            ApplyActVisuals(slide, startMotion: true);

            if (!string.IsNullOrEmpty(slide.soundCue))
                HSoundMng.PlayEffectIfExists(slide.soundCue, 0.72f);
            if (!string.IsNullOrEmpty(slide.voiceCue))
                HSoundMng.PlayVoice(slide.voiceCue);

            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            _typewriterRoutine = StartCoroutine(TypewriterRoutine(HCutsceneStageHelper.FormatPlayerTag(slide.fullText)));

            _canAdvanceManually = false;
            _nextSlideRequested = false;
            float elapsed = 0f;

            // 음성과 자막이 끝나도 자동 진행하지 않고 사용자가 다음/클릭을 누를 때까지 대기
            while (true)
            {
                if (!_isPlaying) yield break;
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= 0.45f) _canAdvanceManually = true;

                if (_nextSlideRequested)
                {
                    _nextSlideRequested = false;
                    break;
                }

                yield return null;
            }
            _nextSlideRequested = false;
        }

        FinishCutscene();
    }

    private void ApplyActVisuals(StorySlide slide, bool startMotion = true)
    {
        int act = slide.actNumber;
        if (_act1Group != null) _act1Group.SetActive(act == 1);
        if (_act2Group != null) _act2Group.SetActive(act == 2);
        if (_act3Group != null) _act3Group.SetActive(act == 3);
        if (_act4Group != null) _act4Group.SetActive(act == 4);
        Physics.SyncTransforms();

        _camShakeTime = 0f;
        _camShakeDuration = 0.01f;
        _camShakeAmp = 0f;

        if (_puppet != null)
        {
            _puppet.gameObject.SetActive(true);
            _puppet.transform.localScale = Vector3.one;
        }
        if (_teleportFlashImg != null && act != 3)
        {
            _teleportFlashImg.DOKill();
            Color fc = _teleportFlashImg.color;
            fc.a = 0f;
            _teleportFlashImg.color = fc;
        }

        if (_stageCamera != null)
        {
            if (_cameraSkybox != null)
            {
                Material skyMat = _skyAbyssMat ?? _skyTwilightMat;
                if (skyMat != null)
                {
                    _cameraSkybox.material = skyMat;
                    _stageCamera.clearFlags = CameraClearFlags.Skybox;
                }
            }

            switch (act)
            {
                case 1:
                    _stageCamera.fieldOfView = 44f;
                    _camFocusPos = StageOrigin + new Vector3(0f, 1.15f, -1.5f);
                    _camOffset = new Vector3(2.8f, 1.85f, -6.2f);
                    RenderSettings.ambientLight = new Color(0.42f, 0.36f, 0.56f, 1f);
                    RenderSettings.fogColor = new Color(0.24f, 0.16f, 0.36f, 1f);
                    RenderSettings.fogStartDistance = 18f;
                    RenderSettings.fogEndDistance = 68f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(32f, 148f, 0f);
                        _sunKeyLight.color = new Color(0.92f, 0.82f, 1.0f);
                        _sunKeyLight.intensity = 0.88f;
                    }
                    break;
                case 2:
                    _stageCamera.fieldOfView = 45f;
                    _camFocusPos = StageOrigin + new Vector3(0f, 0.95f, -0.4f);
                    _camOffset = new Vector3(-2.6f, 2.05f, 5.2f);
                    RenderSettings.ambientLight = new Color(0.30f, 0.26f, 0.44f, 1f);
                    RenderSettings.fogColor = new Color(0.14f, 0.10f, 0.24f, 1f);
                    RenderSettings.fogStartDistance = 12f;
                    RenderSettings.fogEndDistance = 46f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(38f, 22f, 0f);
                        _sunKeyLight.color = new Color(0.84f, 0.78f, 1.0f);
                        _sunKeyLight.intensity = 0.68f;
                    }
                    break;
                case 3:
                    _stageCamera.fieldOfView = 46f;
                    _camFocusPos = StageOrigin + new Vector3(0.4f, 1.05f, 1.4f);
                    _camOffset = new Vector3(-3.6f, 1.65f, -6.2f);
                    RenderSettings.ambientLight = new Color(0.32f, 0.20f, 0.30f, 1f);
                    RenderSettings.fogColor = new Color(0.24f, 0.10f, 0.14f, 1f);
                    RenderSettings.fogStartDistance = 14f;
                    RenderSettings.fogEndDistance = 54f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(36f, 18f, 0f);
                        _sunKeyLight.color = new Color(1.0f, 0.76f, 0.68f);
                        _sunKeyLight.intensity = 0.76f;
                    }
                    break;
                case 4:
                    _stageCamera.fieldOfView = 44f;
                    _camFocusPos = StageOrigin + new Vector3(0f, 1.05f, 1.0f);
                    _camOffset = new Vector3(3.0f, 1.60f, -5.8f);
                    RenderSettings.ambientLight = new Color(0.38f, 0.34f, 0.52f, 1f);
                    RenderSettings.fogColor = new Color(0.22f, 0.16f, 0.34f, 1f);
                    RenderSettings.fogStartDistance = 16f;
                    RenderSettings.fogEndDistance = 58f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(34f, 28f, 0f);
                        _sunKeyLight.color = new Color(1.0f, 0.88f, 0.70f);
                        _sunKeyLight.intensity = 0.88f;
                    }
                    break;
            }
            _stageCamera.transform.position = _camFocusPos + _camOffset;
            _stageCamera.transform.LookAt(_camFocusPos);
        }

        if (_episodeBannerText != null)
            _episodeBannerText.text = $"<color=#FFB35C>{slide.episodeTag}</color>  ·  {slide.episodeTitle}";
        if (_narrationSpeakerTag != null)
            _narrationSpeakerTag.text = $"<color=#FFB35C>◆</color> {slide.speaker}  <color=#D9BF8C>|  {slide.episodeTitle}</color>";
        if (_narrationPortraitImg != null)
            _narrationPortraitImg.sprite = (act == 2 && _spriteSurprised != null) ? _spriteSurprised : _spriteGuide;
        if (_nextBtnText != null)
        {
            if (act == Slides.Length)
            {
                bool isInGameScene = HRenewSceneNames.IsGameScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                _nextBtnText.text = isInGameScene
                    ? "튜토리얼 시작!  ▶"
                    : (HClearRecordBoard.HasNickName ? "던전 진입!  ▶" : "지휘관 등록  ▶");
            }
            else
            {
                _nextBtnText.text = "다음  ▶";
            }
        }
        UpdatePageDots(act - 1);

        if (_actMotionRoutine != null) StopCoroutine(_actMotionRoutine);
        if (!startMotion) return;

        switch (act)
        {
            case 1: _actMotionRoutine = StartCoroutine(RoutineAct1_CastleEntrance()); break;
            case 2: _actMotionRoutine = StartCoroutine(RoutineAct2_TrapFall()); break;
            case 3: _actMotionRoutine = StartCoroutine(RoutineAct3_AbyssResolve()); break;
            case 4: _actMotionRoutine = StartCoroutine(RoutineAct4_CommanderBond()); break;
        }
    }

    // --- 1막: 마왕성 정문 앞 도착 → 주변 경계 → 직접 성문 열고 성 내부로 잠입 ---
    private IEnumerator RoutineAct1_CastleEntrance()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
        if (_act1DoorLeft != null) _act1DoorLeft.localRotation = Quaternion.identity;
        if (_act1DoorRight != null) _act1DoorRight.localRotation = Quaternion.identity;

        Vector3 startPos = StageOrigin + new Vector3(0f, 0f, -6.2f);
        startPos.y = SampleActFloorY(1, startPos) + 1.0f;
        Vector3 gateFront = StageOrigin + new Vector3(0f, 0f, -0.85f);
        gateFront.y = SampleActFloorY(1, gateFront) + 1.0f;
        Vector3 insideGate = StageOrigin + new Vector3(0f, 0f, 3.2f);
        insideGate.y = SampleActFloorY(1, insideGate) + 1.0f;

        _puppet.transform.position = startPos;
        _puppet.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        // 1) 정문 앞 돌길을 따라 요새 관문 앞까지 조심스레 행진 (0 ~ 2.4s)
        float walkDur = 2.4f;
        float t = 0f;
        _puppet.SetLocomotion(true, 0.58f, 0f);
        while (t < walkDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / walkDur);
            Vector3 pos = Vector3.Lerp(startPos, gateFront, Mathf.SmoothStep(0f, 1f, p));
            pos.y = SampleActFloorY(1, pos) + 1.0f;
            _puppet.transform.position = pos;
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.15f, -1.5f), StageOrigin + new Vector3(0f, 1.25f, 0.4f), p);
            _camOffset = Vector3.Lerp(new Vector3(2.8f, 1.85f, -6.2f), new Vector3(1.6f, 1.45f, -5.2f), p);
            yield return null;
        }
        _puppet.SetLocomotion(true, 0f, 0f);

        // 2) 좌우 경계 후 양문형 요새 성문을 안쪽(+Z)으로 활짝 밀어 열림 (2.4 ~ 4.1s)
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(-0.35f, 0f, 1f).normalized, Vector3.up), 0.35f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(Vector3.forward, Vector3.up), 0.30f);

        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Stretch);
        HSoundMng.PlayEffectIfExists(SoundClipNames.Open, 0.76f);
        float openDur = 1.05f;
        t = 0f;
        while (t < openDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / openDur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            if (_act1DoorLeft != null) _act1DoorLeft.localRotation = Quaternion.Euler(0f, -88f * ease, 0f);
            if (_act1DoorRight != null) _act1DoorRight.localRotation = Quaternion.Euler(0f, 88f * ease, 0f);
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.25f, 0.4f), StageOrigin + new Vector3(0f, 1.15f, 1.6f), p);
            _camOffset = Vector3.Lerp(new Vector3(1.6f, 1.45f, -5.2f), new Vector3(0.55f, 1.15f, -4.2f), p);
            yield return null;
        }
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        // 3) 열린 요새 아치 너머 어두운 마왕성 안뜰로 조심히 걸어 들어감 (4.1 ~ 6.4s)
        float enterDur = 1.8f;
        t = 0f;
        _puppet.SetLocomotion(true, 0.45f, 0f);
        while (t < enterDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / enterDur);
            Vector3 pos = Vector3.Lerp(gateFront, insideGate, p);
            pos.y = SampleActFloorY(1, pos) + 1.0f;
            _puppet.transform.position = pos;
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.15f, 1.6f), StageOrigin + new Vector3(0f, 1.05f, 2.8f), p);
            _camOffset = Vector3.Lerp(new Vector3(0.55f, 1.15f, -4.2f), new Vector3(0.25f, 1.15f, -3.4f), p);
            yield return null;
        }
        _puppet.SetLocomotion(true, 0f, 0f);

        // 4) 안쪽 기둥 사이를 좌우로 살피며 대사 마무리
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(0.45f, 0f, 0.9f).normalized, Vector3.up), 0.7f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(-0.45f, 0f, 0.9f).normalized, Vector3.up), 0.7f);
    }

    // --- 2막: 성 내부 회랑 탐색 → 발밑 룬 함정 발동 → 바닥 석판 붕괴 & 최하층 추락 ---
    private IEnumerator RoutineAct2_TrapFall()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        if (_act2TrapTile != null)
        {
            _act2TrapTile.gameObject.SetActive(true);
            _act2TrapTile.localPosition = new Vector3(0f, -0.05f, 0f);
            _act2TrapTile.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
        }
        if (_act2TrapRune != null) _act2TrapRune.localScale = Vector3.zero;
        if (_act2TrapLight != null) _act2TrapLight.intensity = 0f;

        Vector3 enterPos = StageOrigin + new Vector3(0f, 0f, -4.4f);
        enterPos.y = SampleActFloorY(2, enterPos) + 1.0f;
        Vector3 midPos = StageOrigin + new Vector3(0f, 0f, -1.6f);
        midPos.y = SampleActFloorY(2, midPos) + 1.0f;
        Vector3 trapPos = StageOrigin + new Vector3(0f, 0f, 0f);
        trapPos.y = SampleActFloorY(2, trapPos) + 1.0f;

        _puppet.transform.position = enterPos;
        _puppet.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        // 1) 회랑 수색 보행 (0 ~ 2.5s)
        yield return HCutsceneStageHelper.WalkBetween(_puppet, _actWalkableColliders[1], StageOrigin, enterPos, midPos, 1.3f, 0.50f, HEndingHeroPuppet.EPoseMode.Normal);
        _puppet.SetLocomotion(true, 0f, 0f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(-0.5f, 0f, 0.8f).normalized, Vector3.up), 0.35f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(Vector3.forward, Vector3.up), 0.28f);
        yield return HCutsceneStageHelper.WalkBetween(_puppet, _actWalkableColliders[1], StageOrigin, midPos, trapPos, 0.75f, 0.48f, HEndingHeroPuppet.EPoseMode.Normal);
        _puppet.SetLocomotion(true, 0f, 0f);

        // 2) 발밑 룬 함정 발동 & 경악! (2.6 ~ 4.0s)
        HSoundMng.PlayEffectIfExists("etfx_shoot_mystic", 0.85f);
        TriggerStageShake(0.32f, 0.044f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Shocked);

        float openT = 0f;
        while (openT < 0.40f)
        {
            openT += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(openT / 0.40f);
            float popScale = (p <= 0.7f) ? Mathf.Sin(p / 0.7f * Mathf.PI * 0.5f) * 1.15f : Mathf.Lerp(1.15f, 1.0f, (p - 0.7f) / 0.3f);
            if (_act2TrapRune != null) _act2TrapRune.localScale = Vector3.one * popScale;
            if (_act2TrapLight != null) _act2TrapLight.intensity = Mathf.Lerp(0f, 3.6f, p);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.85f);

        // 3) 중앙 석판 붕괴 & 아득한 심연으로 추락! (4.0 ~ 6.4s)
        HSoundMng.PlayEffectIfExists("Intro_AbyssFall", 0.82f);
        HSoundMng.PlayEffectIfExists("etfx_explosion_mystic", 0.75f);
        TriggerStageShake(0.38f, 0.052f);
        HVfxManager.SpawnParticleBurst(StageOrigin + Vector3.up * 0.1f, new Color(0.75f, 0.58f, 1.0f), new Color(0.32f, 0.24f, 0.42f), 22, 1.8f, 4.2f, 0.16f, 0.32f, 0.55f, false);

        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.PanicFlail);
        _puppet.SetLocomotion(false, 0.9f, -9.0f);

        float fallDur = 2.0f;
        float ft = 0f;
        Vector3 fallStart = trapPos;
        while (ft < fallDur)
        {
            float dt = Time.unscaledDeltaTime;
            ft += dt;
            float p = Mathf.Clamp01(ft / fallDur);
            float dropDist = p * p * 12.5f;
            _puppet.transform.position = fallStart + Vector3.down * dropDist;
            _puppet.transform.Rotate(0f, dt * 360f, 0f, Space.World);

            if (_act2TrapTile != null)
            {
                _act2TrapTile.localPosition = new Vector3(0f, -0.05f - dropDist * 1.1f, 0f);
                _act2TrapTile.localRotation = Quaternion.Euler(p * 34f, 0f, p * 18f);
            }
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 0.95f, -0.4f), StageOrigin + new Vector3(0f, -2.5f, 0f), p);
            _camOffset = Vector3.Lerp(new Vector3(-2.6f, 2.05f, 5.2f), new Vector3(-0.9f, 5.4f, 2.15f), Mathf.SmoothStep(0f, 1f, p));

            if (_teleportFlashImg != null && p > 0.65f)
            {
                float fp = (p - 0.65f) / 0.35f;
                Color fc = new Color(0.06f, 0.04f, 0.12f, Mathf.Lerp(0f, 0.92f, fp * fp));
                _teleportFlashImg.color = fc;
            }
            yield return null;
        }
        _puppet.gameObject.SetActive(false);
    }

    // --- 3막: 용암·함정 최하층 바닥 추락 착지 → 위쪽 계단 올려다보며 탈출 결의 ---
    private IEnumerator RoutineAct3_AbyssResolve()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.gameObject.SetActive(true);
        _puppet.transform.localScale = Vector3.one;

        if (_teleportFlashImg != null)
        {
            _teleportFlashImg.color = new Color(0.06f, 0.04f, 0.12f, 0.92f);
            _teleportFlashImg.DOFade(0f, 0.55f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        float landFloorY = SampleActFloorY(3, StageOrigin);
        Vector3 dropTop = new Vector3(StageOrigin.x, landFloorY + 6.4f, StageOrigin.z);
        Vector3 landPos = new Vector3(StageOrigin.x, landFloorY + 1.0f, StageOrigin.z);
        Vector3 stepPos = StageOrigin + new Vector3(0.35f, 0f, 0.7f);
        stepPos.y = SampleActFloorY(3, stepPos) + 1.0f;

        _puppet.transform.position = dropTop;
        _puppet.transform.rotation = Quaternion.LookRotation(new Vector3(0.25f, 0f, 1f).normalized, Vector3.up);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.PanicFlail);
        _puppet.SetLocomotion(false, 0.8f, -9f);

        // 1) 최하층 바닥으로 추락 → 착지 충격 (0 ~ 0.60s)
        float dropDur = 0.60f;
        float t = 0f;
        while (t < dropDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dropDur);
            _puppet.transform.position = Vector3.Lerp(dropTop, landPos, p * p);
            yield return null;
        }

        _puppet.transform.position = landPos;
        _puppet.SetLocomotion(true, 0f, 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Shocked);
        _puppet.TriggerLandSquash(9.0f);
        HSoundMng.PlayEffectIfExists("Intro_CrashLand", 0.80f);
        HSoundMng.PlayEffectIfExists(SoundClipNames.PlayerLand, 0.70f);
        TriggerStageShake(0.30f, 0.048f);
        HVfxManager.SpawnParticleBurst(new Vector3(StageOrigin.x, landFloorY + 0.08f, StageOrigin.z),
            new Color(0.95f, 0.55f, 0.25f), new Color(0.35f, 0.30f, 0.45f), 20, 1.6f, 3.8f, 0.14f, 0.30f, 0.48f, false);

        // 2) 일어서서 용암과 절벽을 살피고, 위쪽 높은 계단/탑 출구를 올려다봄 (0.6 ~ 4.0s)
        yield return new WaitForSecondsRealtime(0.55f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(-0.85f, 0f, 0.35f).normalized, Vector3.up), 0.55f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(0.85f, 0f, 0.35f).normalized, Vector3.up), 0.60f);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, Quaternion.LookRotation(new Vector3(0.25f, 0f, 1f).normalized, Vector3.up), 0.50f);

        // 카메라를 살짝 위로 올려 저 높은 성탑 꼭대기를 비춤
        float panT = 0f;
        while (panT < 1.35f)
        {
            panT += Time.unscaledDeltaTime;
            float sp = Mathf.Sin(Mathf.Clamp01(panT / 1.35f) * Mathf.PI);
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0.4f, 1.05f, 1.4f), StageOrigin + new Vector3(0.8f, 3.2f, 5.2f), sp);
            yield return null;
        }
        _camFocusPos = StageOrigin + new Vector3(0.4f, 1.05f, 1.4f);

        // 3) 포기하지 않고 계단 방향을 향해 힘차게 도약·탈출 결의!
        yield return HCutsceneStageHelper.WalkBetween(_puppet, _actWalkableColliders[2], StageOrigin, landPos, stepPos, 0.70f, 0.52f, HEndingHeroPuppet.EPoseMode.Normal);
        _puppet.SetLocomotion(true, 0f, 0f);
        yield return HCutsceneStageHelper.SingleJumpArc(_puppet, _actWalkableColliders[2], StageOrigin, stepPos, 0.72f, 0.58f, HEndingHeroPuppet.EPoseMode.Cheer);
        _puppet.TriggerLandSquash(7.0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Cheer);
        yield return new WaitForSecondsRealtime(0.8f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
    }

    // --- 4막: 품속 왕실 특성 마법서·카드 유물 각성 & {PLAYER} 지휘관에게 힘찬 경례 ---
    private IEnumerator RoutineAct4_CommanderBond()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.gameObject.SetActive(true);
        _puppet.transform.localScale = Vector3.one;

        if (_act4BondGroup != null) _act4BondGroup.localScale = Vector3.zero;
        if (_act4BondLight != null) _act4BondLight.intensity = 0f;

        Vector3 startPos = StageOrigin + new Vector3(0f, 0f, -0.75f);
        startPos.y = SampleActFloorY(4, startPos) + 1.0f;
        Vector3 frontPos = StageOrigin + new Vector3(0f, 0f, -0.20f);
        frontPos.y = SampleActFloorY(4, frontPos) + 1.0f;

        _puppet.transform.position = startPos;
        _puppet.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        _puppet.SetLocomotion(true, 0f, 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        yield return new WaitForSecondsRealtime(0.65f);

        // 1) 품속 마법서·특성 카드 유물 3장이 허공에 떠오르며 황금/청록 공명 개방!
        HSoundMng.PlayEffectIfExists("Intro_CardAwaken", 0.80f);
        float openDur = 0.75f;
        float t = 0f;
        while (t < openDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / openDur);
            float pop = (p <= 0.75f) ? Mathf.Sin(p / 0.75f * Mathf.PI * 0.5f) * 1.12f : Mathf.Lerp(1.12f, 1.0f, (p - 0.75f) / 0.25f);
            if (_act4BondGroup != null) _act4BondGroup.localScale = Vector3.one * pop;
            if (_act4BondLight != null) _act4BondLight.intensity = Mathf.Lerp(0f, 3.4f, p);
            yield return null;
        }

        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Stretch);
        yield return HCutsceneStageHelper.WalkBetween(_puppet, _actWalkableColliders[3], StageOrigin, startPos, frontPos, 0.75f, 0.45f, HEndingHeroPuppet.EPoseMode.Normal);
        _puppet.SetLocomotion(true, 0f, 0f);

        // 2) 차원 너머 지휘관(우전방 카메라)을 향해 돌아서서 반가운 손인사 → 결연한 기사 경례!
        Quaternion faceCommander = Quaternion.LookRotation(new Vector3(0.45f, 0f, -1f).normalized, Vector3.up);
        yield return HCutsceneStageHelper.RotatePuppetOver(_puppet, faceCommander, 0.55f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Wave);
        yield return new WaitForSecondsRealtime(1.5f);

        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Salute);
        float zoomDur = 2.6f;
        float zt = 0f;
        Vector3 startOff = new Vector3(3.0f, 1.60f, -5.8f);
        Vector3 endOff = new Vector3(3.8f, 1.85f, -6.9f);
        while (zt < zoomDur)
        {
            zt += Time.unscaledDeltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(zt / zoomDur));
            _camOffset = Vector3.Lerp(startOff, endOff, p);
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.05f, 1.0f), StageOrigin + new Vector3(0f, 1.15f, 1.3f), p);
            yield return null;
        }
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Cheer);
    }

    // =========================================================================
    // 4. 타자기 자막 & 입력 진행 / 종료 정리
    // =========================================================================

    private IEnumerator TypewriterRoutine(string fullText)
    {
        if (_narrationSubtitleText == null) yield break;
        _isTyping = true;
        _narrationSubtitleText.text = fullText;
        _narrationSubtitleText.maxVisibleCharacters = 0;
        _narrationSubtitleText.ForceMeshUpdate();

        int totalChars = _narrationSubtitleText.textInfo != null ? _narrationSubtitleText.textInfo.characterCount : fullText.Length;
        for (int i = 1; i <= totalChars; i++)
        {
            if (_narrationSubtitleText == null) yield break;
            _narrationSubtitleText.maxVisibleCharacters = i;
            yield return new WaitForSecondsRealtime(0.020f);
        }

        if (_narrationSubtitleText != null)
            _narrationSubtitleText.maxVisibleCharacters = int.MaxValue;
        _isTyping = false;
    }

    private void UpdatePageDots(int currentIndex)
    {
        if (_pageDotsText == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < Slides.Length; i++)
            sb.Append(i == currentIndex ? "<color=#FBBF24>●</color> " : "<color=#635342>○</color> ");
        sb.Append($"  <color=#C4B093>[{currentIndex + 1} / {Slides.Length}]</color>");
        _pageDotsText.text = sb.ToString();
    }

    private void OnNextButtonClicked()
    {
        if (!_isPlaying) return;
        HSoundMng.PlayButtonClick();

        if (_isTyping)
        {
            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            if (_narrationSubtitleText != null)
                _narrationSubtitleText.maxVisibleCharacters = int.MaxValue;
            _isTyping = false;
            return;
        }

        if (_canAdvanceManually)
            _nextSlideRequested = true;
    }

    private void OnSkipClicked()
    {
        if (!_isPlaying) return;
        HSoundMng.PlayButtonClick();
        FinishCutscene(saveSeenFlag: true);
    }

    public void SkipCutscene()
    {
        OnSkipClicked();
    }

    private void FinishCutscene(bool saveSeenFlag = true)
    {
        if (!_isPlaying) return;
        _isPlaying = false;

        StopRunningRoutines();

        if (saveSeenFlag)
        {
            PlayerPrefs.SetInt("IntroStorySeen", 1);
            PlayerPrefs.Save();
        }

        CleanupResources();
        if (gameObject.activeSelf)
            gameObject.SetActive(false);

        var cb = _onCompleteCallback;
        _onCompleteCallback = null;
        cb?.Invoke();
    }

    private void CleanupResources()
    {
        HCutsceneStageHelper.RestoreSceneDirectionalLights(_mutedSceneDirectionalLights);
        _sunKeyLight = null;

        if (_hasSavedAmbient)
        {
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientLight = _savedAmbientLight;
            RenderSettings.ambientIntensity = _savedAmbientIntensity;
            _hasSavedAmbient = false;
        }
        if (_hasSavedFog)
        {
            RenderSettings.fog = _savedFogEnabled;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogDensity = _savedFogDensity;
            RenderSettings.fogStartDistance = _savedFogStart;
            RenderSettings.fogEndDistance = _savedFogEnd;
            _hasSavedFog = false;
        }

        if (_modalRoot != null)
        {
            Destroy(_modalRoot);
            _modalRoot = null;
        }
        if (_canvas != null)
        {
            Destroy(_canvas.gameObject);
            _canvas = null;
        }
        if (_stageRoot != null)
        {
            _stageRoot.SetActive(false);
            Destroy(_stageRoot);
            _stageRoot = null;
        }
        if (_crystalSpireMesh != null)
        {
            Destroy(_crystalSpireMesh);
            _crystalSpireMesh = null;
        }
        for (int i = 0; i < _allocatedMaterials.Count; i++)
        {
            if (_allocatedMaterials[i] != null) Destroy(_allocatedMaterials[i]);
        }
        _allocatedMaterials.Clear();

        if (_renderTexture != null)
        {
            if (_renderTexture.IsCreated()) _renderTexture.Release();
            Destroy(_renderTexture);
            _renderTexture = null;
        }

        _canvasGroup = null;
        _teleportFlashImg = null;
        _cameraSkybox = null;
        _act1Group = null;
        _act2Group = null;
        _act3Group = null;
        _act4Group = null;
        _act1DoorLeft = null;
        _act1DoorRight = null;
        _act2TrapTile = null;
        _act2TrapRune = null;
        _act2TrapLight = null;
        _act4BondGroup = null;
        _act4Grimoire = null;
        _act4RuneOuter = null;
        _act4RuneInner = null;
        _act4BondLight = null;
        _act4FloatingCards.Clear();
        for (int i = 0; i < _actWalkableColliders.Length; i++)
            _actWalkableColliders[i].Clear();
        _stageCamera = null;
        _stageRawImage = null;
        _puppet = null;
    }
}
