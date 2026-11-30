using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 5스테이지 클리어 및 로비 다시보기 시 재생되는 최종 엔딩 3D 애니메이션 컷씬 관리자.
/// - 실시간 3D 캐릭터(ch) 애니메이션(1막 성문 탈출 → 2막 푸른 초원 질주 → 3막 평화로운 일상 → 4막 지휘관에게 감사)
/// - 하단 5_Renew 통일 자막 바 + 토마스 성우 음성(Vo_Ending_Act1~4) + 엔딩 효과음(Ending_*) 자동 재생
/// - 클리어 진입 시에는 최종 탈출 요약 창(명예의 전당/타이틀/5층 다시하기)을 열고, 다시보기 진입 시에는 깔끔하게 종료
/// </summary>
public class HDungeonEndingCutscene : MonoBehaviour
{
    private static HDungeonEndingCutscene _instance;
    public static HDungeonEndingCutscene Instance => _instance;
    public static bool IsPlaying => _instance != null && _instance._isPlaying;

    [Header("[폰트 에셋]")]
    public TMP_FontAsset koreanFont;
    public TMP_FontAsset headerFont;

    private Canvas _canvas;
    private GameObject _modalRoot;
    private CanvasGroup _canvasGroup;

    // 3D 실시간 무대 & 렌더 텍스처
    private GameObject _stageRoot;
    private Camera _stageCamera;
    private RenderTexture _renderTexture;
    private RawImage _stageRawImage;
    private int _rtWidth;
    private int _rtHeight;
    private GameObject _act1Group;
    private GameObject _act2Group;
    private GameObject _act3Group;
    private GameObject _act4Group;
    private Transform _act1DoorMain;
    private Mesh _crystalSpireMesh;
    private Material _matCrystalGlow;
    private Transform _act3PortalGroup;
    private Transform _act3PortalBeam;
    private Transform _act3RuneOuter;
    private Transform _act3RuneInner;
    private Light _act3PortalLight;
    private Transform _act4PortalRemnant;
    private Light _act4PortalLight;
    private Image _teleportFlashImg;
    private Skybox _cameraSkybox;
    private Material _skyTwilightMat;
    private Material _skyAbyssMat;
    private Material _matDungeonAtlas;
    private Material _matMedievalAtlas;
    private Material _matPortalGlow;
    private Material _matPortalBeam;
    private readonly List<Transform> _clouds = new List<Transform>();
    private readonly List<Transform> _act3Crystals = new List<Transform>();
    private readonly List<Transform> _floatingMotes = new List<Transform>();
    private readonly List<Collider>[] _actWalkableColliders =
    {
        new List<Collider>(),
        new List<Collider>(),
        new List<Collider>(),
        new List<Collider>()
    };
    private readonly List<Material> _allocatedMaterials = new List<Material>();
    private readonly List<Light> _mutedSceneDirectionalLights = new List<Light>();
    private Light _sunKeyLight;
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
    private HEndingHeroPuppet _puppet;

    // 카메라 제어
    private Vector3 _camFocusPos;
    private Vector3 _camOffset;
    private float _camSmoothSpeed = 6.0f;

    // UI 요소
    private TextMeshProUGUI _episodeBannerText;
    private RectTransform _bottomNarrationBar;
    private Image _portraitImg;
    private TextMeshProUGUI _speakerTagText;
    private TextMeshProUGUI _subtitleText;
    private TextMeshProUGUI _pageDotsText;
    private Button _nextButton;
    private TextMeshProUGUI _nextBtnText;
    private Button _skipButton;

    // 에셋 캐시
    private HRenewUIThemeAssets _theme;
    private Sprite _spriteGuide;

    // 콜백 & 상태
    private Action _onTitle;
    private Action _onReplay;
    private Action _onRanking;
    private Action _onReplayComplete;
    private HStageClearResult _clearResult;
    private HClearRankResult _rankResult;

    private bool _isReplayMode = false;
    private bool _isPlaying = false;
    private bool _isInResults = false;
    private bool _isTyping = false;
    private bool _canAdvanceManually = false;
    private int _currentSlideIndex = 0;

    private Coroutine _sequenceRoutine;
    private Coroutine _typewriterRoutine;
    private Coroutine _actMotionRoutine;
    private Coroutine _curtainRoutine;
    private bool _curtainInteractive = false;
    private bool _rouletteCompleted = false;
    private bool _curtainTransitioningOut = false;
    private float _savedTimeScale = 1f;
    private bool _hasSavedTimeScale = false;

    private static readonly Vector3 StageOrigin = new Vector3(0f, 2500f, 0f);

    private struct EndingSlide
    {
        public int actNumber;
        public string episodeTag;
        public string episodeTitle;
        public string speaker;
        public string subtitle;
        public string soundCue;
        public string voiceCue;
    }

    private static readonly EndingSlide[] Slides = new EndingSlide[]
    {
        new EndingSlide
        {
            actNumber = 1,
            episodeTag = "EPISODE 01",
            episodeTitle = "마왕성의 출구",
            speaker = "수습 기사 토마스",
            subtitle = "지휘관님, 저 문 너머 황혼빛 좀 보세요!\n우리가 마침내... 이 지긋지긋한 마왕성을 탈출했어요!",
            soundCue = "Ending_GateEscape",
            voiceCue = "Vo_Ending_Act1"
        },
        new EndingSlide
        {
            actNumber = 2,
            episodeTag = "EPISODE 02",
            episodeTitle = "드넓은 자유의 길",
            speaker = "수습 기사 토마스",
            subtitle = "와, 상쾌한 바깥 바람! 이제 함정도 용암도 없어요!\n이렇게 마음껏 달릴 수 있다니 정말 꿈만 같아요!",
            soundCue = "Ending_PeacefulBreeze",
            voiceCue = "Vo_Ending_Act2"
        },
        new EndingSlide
        {
            actNumber = 3,
            episodeTag = "EPISODE 03",
            episodeTitle = "갑작스러운 차원 균열",
            speaker = "수습 기사 토마스",
            subtitle = "이제 지휘관님과 평화롭게 쉬면서... 어, 어라? 발밑에 웬 빛이...?\n잠깐만요, 몸이 빨려 들어— 으아아아악!!",
            soundCue = null,
            voiceCue = "Vo_Ending_Act3"
        },
        new EndingSlide
        {
            actNumber = 4,
            episodeTag = "EPISODE 04",
            episodeTitle = "미지의 다음 던전",
            speaker = "수습 기사 토마스",
            subtitle = "아야야... 여, 여긴 또 어디죠?! 분명 탈출했는데...!\n{PLAYER} 님! 아무래도 새로운 던전으로 끌려온 것 같아요!",
            soundCue = null,
            voiceCue = "Vo_Ending_Act4"
        }
    };

    /// <summary>
    /// 5스테이지 실제 클리어 시 호출: 4막 3D 애니메이션 엔딩 재생 후 최종 탈출 요약 창을 엽니다.
    /// </summary>
    public static void ShowEnding(HStageClearResult clearResult, HClearRankResult rankResult, Action onTitle, Action onReplay, Action onRanking)
    {
        EnsureInstance();
        _instance._isReplayMode = false;
        _instance._clearResult = clearResult;
        _instance._rankResult = rankResult;
        _instance._onTitle = onTitle;
        _instance._onReplay = onReplay;
        _instance._onRanking = onRanking;
        _instance._onReplayComplete = null;
        _instance.StartEndingSequence();
    }

    /// <summary>
    /// 로비/설정에서 엔딩 다시보기 시 호출: 4막 3D 애니메이션 엔딩 재생 후 결과 창 없이 깔끔하게 종료합니다.
    /// </summary>
    public static void ShowEndingReplay(Action onComplete = null)
    {
        EnsureInstance();
        _instance._isReplayMode = true;
        _instance._clearResult = default;
        _instance._rankResult = default;
        _instance._onTitle = null;
        _instance._onReplay = null;
        _instance._onRanking = null;
        _instance._onReplayComplete = onComplete;
        _instance.StartEndingSequence();
    }

    /// <summary>무응답 타임아웃 등 외부 요청 시 콜백 없이 엔딩 컷신·커튼콜·3D 무대를 즉시 종료합니다.</summary>
    public static void ForceAbortIfPlaying()
    {
        if (_instance == null || (!_instance._isPlaying && !_instance._isInResults)) return;
        _instance._onTitle = null;
        _instance._onReplayComplete = null;
        _instance.CloseEnding();
    }

    private static void EnsureInstance()
    {
        if (_instance == null)
        {
            var existing = FindFirstObjectByType<HDungeonEndingCutscene>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
            }
            else
            {
                var go = new GameObject("HDungeonEndingCutscene");
                _instance = go.AddComponent<HDungeonEndingCutscene>();
            }
        }
        if (!_instance.gameObject.activeSelf)
            _instance.gameObject.SetActive(true);
        if (Application.isPlaying)
            DontDestroyOnLoad(_instance.gameObject);
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        CleanupResources();
    }

    private void EnsureAssets()
    {
        if (koreanFont == null || koreanFont.name.Contains("Maplestory"))
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (koreanFont == null)
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (headerFont == null)
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");

        _theme = HRenewUIThemeAssets.Load();
        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
    }

    private void StartEndingSequence()
    {
        StopRunningRoutines();
        CleanupResources();
        EnsureAssets();

        if (!_hasSavedTimeScale)
        {
            _savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            _hasSavedTimeScale = true;
        }
        Time.timeScale = 0f;

        _isPlaying = true;
        _isInResults = false;
        _isTyping = false;
        _currentSlideIndex = 0;

        Build3DEndingStage();
        BuildEndingUI();

        if (!_isReplayMode)
        {
            HSoundMng.PlayEffectIfExists(SoundClipNames.StageClear);
        }
        if (HSoundMng.I != null)
        {
            HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 1.0f);
        }

        _sequenceRoutine = StartCoroutine(EndingCutsceneRoutine());
    }

    private void StopRunningRoutines()
    {
        if (_sequenceRoutine != null) { StopCoroutine(_sequenceRoutine); _sequenceRoutine = null; }
        if (_typewriterRoutine != null) { StopCoroutine(_typewriterRoutine); _typewriterRoutine = null; }
        if (_actMotionRoutine != null) { StopCoroutine(_actMotionRoutine); _actMotionRoutine = null; }
        if (_curtainRoutine != null) { StopCoroutine(_curtainRoutine); _curtainRoutine = null; }
        HSoundMng.StopVoice();
    }

    // =========================================================================
    // 1. 실시간 3D 엔딩 무대 생성 (4막 세트 + 주인공 ch 퍼펫)
    // =========================================================================

    private void Build3DEndingStage()
    {
        _stageRoot = new GameObject("EndingDioramaStage");
        _stageRoot.transform.position = StageOrigin;

        _renderTexture = CreateEndingRenderTexture();

        _skyTwilightMat = Resources.Load<Material>("EndingAssets/Materials/Sky_TwilightSunset");
        _skyAbyssMat = Resources.Load<Material>("EndingAssets/Materials/Sky_AbyssTeleport");
        _matDungeonAtlas = Resources.Load<Material>("EndingAssets/Materials/M_Ending_DungeonAtlas");
        _matMedievalAtlas = Resources.Load<Material>("EndingAssets/Materials/M_Ending_MedievalAtlas");

        // 전용 3D 카메라 (월드 씬과 완전히 떨어진 Y=+2500 공간만 촬영, 카메라 전용 Skybox 사용)
        var camObj = new GameObject("EndingStageCamera", typeof(Camera));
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
            _stageCamera.backgroundColor = new Color(0.28f, 0.20f, 0.38f, 1f);
        }
        _stageCamera.fieldOfView = 40f;
        _stageCamera.nearClipPlane = 0.3f;
        _stageCamera.farClipPlane = 180f;
        _stageCamera.targetTexture = _renderTexture;
        if (_renderTexture != null && _renderTexture.height > 0)
            _stageCamera.aspect = (float)_renderTexture.width / _renderTexture.height;
        _stageCamera.depth = -10f;

        _camFocusPos = StageOrigin + new Vector3(0f, 1.15f, 0.8f);
        _camOffset = new Vector3(2.4f, 2.25f, 9.2f);

        // 씬의 기존 Directional Light를 컷신 동안만 임시 비활성화 후 복원 (URP Forward+ 과노출 방지)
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
        RenderSettings.ambientLight = new Color(0.56f, 0.48f, 0.68f, 1f);
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 68f;
        RenderSettings.fogColor = new Color(0.46f, 0.34f, 0.54f, 1f);

        _sunKeyLight = CreateDirectionalLight("SunKeyLight", new Vector3(32f, 152f, 0f), new Color(1.0f, 0.82f, 0.62f), 1.15f);

        Shader litShader = ResolveSafeLitShader();
        Shader unlitShader = ResolveSafeUnlitShader();
        _matPortalGlow = Resources.Load<Material>("EndingAssets/Materials/M_Ending_PortalGlow")
            ?? CreateColorMaterial(unlitShader, new Color(0.66f, 0.36f, 1.0f, 1f), new Color(1.25f, 0.55f, 2.0f, 1f));
        Shader beamShader = Shader.Find("Sprites/Default") ?? unlitShader;
        _matPortalBeam = new Material(beamShader);
        _matPortalBeam.color = new Color(0.62f, 0.35f, 1.0f, 0.34f);
        _allocatedMaterials.Add(_matPortalBeam);

        BuildAct1StageSet(litShader);
        BuildAct2StageSet();
        BuildAct3StageSet(unlitShader);
        BuildAct4StageSet(unlitShader);

        // 주인공 3D 캐릭터(ch) 로드 및 퍼펫 부착
        _puppet = HCutsceneStageHelper.CreateHeroPuppet(_stageRoot.transform);
        Physics.SyncTransforms();
    }

    private static Shader ResolveSafeLitShader() => HCutsceneStageHelper.ResolveSafeLitShader();
    private static Shader ResolveSafeUnlitShader() => HCutsceneStageHelper.ResolveSafeUnlitShader();

    private Material CreateColorMaterial(Shader shader, Color color, Color? emission = null)
        => HCutsceneStageHelper.CreateColorMaterial(shader, color, emission, _allocatedMaterials);

    private GameObject CreateDecorPrimitive(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, Vector3? euler = null)
        => HCutsceneStageHelper.CreateDecorPrimitive(type, parent, name, localPos, localScale, mat, euler);

    private Light CreateDirectionalLight(string name, Vector3 euler, Color col, float intensity)
        => HCutsceneStageHelper.CreateDirectionalLight(_stageRoot.transform, name, euler, col, intensity);

    private RenderTexture CreateEndingRenderTexture()
        => HCutsceneStageHelper.CreateStageRenderTexture(out _rtWidth, out _rtHeight, "RT_EndingDiorama");

    private void SyncRenderTextureToScreenAspect()
        => HCutsceneStageHelper.SyncRenderTextureToScreenAspect(_stageCamera, _stageRawImage, ref _renderTexture, ref _rtWidth, ref _rtHeight, "RT_EndingDiorama");

    private GameObject SpawnEndingAsset(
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

    private void AddTorchFlame(Transform parent, Vector3 localPos, Color lightColor, float intensity, float range, float flameScale = 0.72f)
        => HCutsceneStageHelper.AddTorchFlame(parent, localPos, lightColor, intensity, range, flameScale);

    private GameObject SpawnAbyssCrystal(Transform parent, Vector3 localPos, float scale, Vector3? euler = null)
    {
        if (_matCrystalGlow == null)
            _matCrystalGlow = CreateColorMaterial(ResolveSafeLitShader(), new Color(0.32f, 0.85f, 1.0f, 1f), new Color(0.24f, 0.72f, 1.45f, 1f));
        if (_crystalSpireMesh == null)
            _crystalSpireMesh = HCutsceneStageHelper.CreateCrystalSpireMesh();
        return HCutsceneStageHelper.SpawnCrystalCluster(parent, localPos, scale, euler, _crystalSpireMesh, _matCrystalGlow);
    }

    private void BuildHexGroundGrid(Transform parent, int minQ, int maxQ, int minR, int maxR, float tileScale, int roadRowR = int.MinValue, int walkableActIndex = 0, Rect? excludeLocalXZ = null)
    {
        var list = (walkableActIndex >= 1 && walkableActIndex <= _actWalkableColliders.Length)
            ? _actWalkableColliders[walkableActIndex - 1]
            : null;
        HCutsceneStageHelper.BuildHexGroundGrid(parent, minQ, maxQ, minR, maxR, tileScale, _matMedievalAtlas, roadRowR, list, excludeLocalXZ);
    }

    private Transform CreateRuneCircleRing(Transform parent, string name, float radius, float thickness, Material mat)
        => HCutsceneStageHelper.CreateRuneCircleRing(parent, name, radius, thickness, mat);

    // --- 1막: 마왕성 내부에서 나무 성문을 밀고 열어 황혼빛 대지로 탈출 ---
    private void BuildAct1StageSet(Shader lit)
    {
        _act1Group = new GameObject("Act1_GateEscape");
        _act1Group.transform.SetParent(_stageRoot.transform, false);

        // 지평선 및 미세 틈새 차단용 광역 초원 지반 언더레이
        HCutsceneStageHelper.SpawnGroundUnderlay(_act1Group.transform, "Act1GrassUnderlay",
            new Vector3(0f, -0.16f, 6f), new Vector2(130f, 110f), new Color(0.18f, 0.28f, 0.16f, 1f), _allocatedMaterials);

        // 성 내부 + 문지방 석판 타일 (3.88m 겹침 배치로 이음새 틈 제거, 윗면 y=+0.035로 잔디 위 z-fighting 완전 방지)
        for (int gx = -1; gx <= 1; gx++)
        {
            for (int gz = -2; gz <= 0; gz++)
            {
                SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act1Group.transform, $"CastleFloor_{gx}_{gz}",
                    new Vector3(gx * 3.88f, -0.015f, gz * 3.88f), Vector3.one, null, _matDungeonAtlas, walkableActIndex: 1);
            }
        }

        // 어두운 마왕성 내부 회랑 (측면 아치 뒤까지 석벽으로 감싸 빈 하늘 노출 방지)
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InteriorBackL", new Vector3(-2.0f, 0f, -7.8f), new Vector3(1.1f, 1.15f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InteriorBackR", new Vector3(2.0f, 0f, -7.8f), new Vector3(1.1f, 1.15f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_corner", _act1Group.transform, "InteriorSideL", new Vector3(-4.4f, 0f, -3.2f), new Vector3(1f, 1.15f, 1f), new Vector3(0f, 90f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_corner", _act1Group.transform, "InteriorSideR", new Vector3(5.6f, 0f, -3.2f), new Vector3(1f, 1.15f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InteriorArchBackL", new Vector3(-4.6f, 0f, -1.6f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act1Group.transform, "InteriorArchBackR", new Vector3(4.6f, 0f, -1.6f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/crates_stacked", _act1Group.transform, "InteriorCrates", new Vector3(-2.6f, 0f, -3.2f), Vector3.one * 0.9f, new Vector3(0f, 20f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/keg_decorated", _act1Group.transform, "InteriorKeg", new Vector3(3.0f, 0f, -3.5f), Vector3.one * 0.9f, null, _matDungeonAtlas);

        // 메인 마왕성 출구 목제 성문 & 좌우 아치 성벽 (포탈 빛기둥 착시 제거)
        var doorway = SpawnEndingAsset("EndingAssets/Dungeon/wall_doorway", _act1Group.transform, "GateDoorway", new Vector3(0f, 0f, 0f), new Vector3(1.18f, 1.18f, 1.1f), null, _matDungeonAtlas);
        _act1DoorMain = doorway != null ? doorway.transform.Find("wall_doorway_door") : null;
        if (_act1DoorMain != null) _act1DoorMain.localRotation = Quaternion.identity;

        SpawnEndingAsset("EndingAssets/Dungeon/wall_arched", _act1Group.transform, "GateWingL", new Vector3(-4.6f, 0f, -0.1f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_arched", _act1Group.transform, "GateWingR", new Vector3(4.6f, 0f, -0.1f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_pillar", _act1Group.transform, "GateOuterL", new Vector3(-8.4f, 0f, 0.3f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_pillar", _act1Group.transform, "GateOuterR", new Vector3(8.4f, 0f, 0.3f), new Vector3(1.15f, 1.18f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/pillar_decorated", _act1Group.transform, "GatePillarL", new Vector3(-2.65f, 0f, 0.55f), new Vector3(0.92f, 1.15f, 0.92f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/pillar_decorated", _act1Group.transform, "GatePillarR", new Vector3(2.65f, 0f, 0.55f), new Vector3(0.92f, 1.15f, 0.92f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/banner_shield_red", _act1Group.transform, "GateBannerL", new Vector3(-4.6f, 0.6f, 0.55f), Vector3.one * 0.88f, null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/banner_shield_red", _act1Group.transform, "GateBannerR", new Vector3(4.6f, 0.6f, 0.55f), Vector3.one * 0.88f, null, _matDungeonAtlas);

        // 성문 안쪽 벽면 은은한 횃불 (포탈처럼 과도하게 빛나지 않게 성 내부 측면에만 배치)
        SpawnEndingAsset("EndingAssets/Dungeon/torch_mounted", _act1Group.transform, "GateTorchInL", new Vector3(-2.2f, 2.25f, -0.68f), Vector3.one * 1.0f, new Vector3(0f, 180f, 0f), _matDungeonAtlas);
        AddTorchFlame(_act1Group.transform, new Vector3(-2.2f, 2.60f, -0.88f), new Color(1.0f, 0.68f, 0.34f), 0.62f, 6.0f, 0.45f);
        SpawnEndingAsset("EndingAssets/Dungeon/torch_mounted", _act1Group.transform, "GateTorchInR", new Vector3(2.2f, 2.25f, -0.68f), Vector3.one * 1.0f, new Vector3(0f, 180f, 0f), _matDungeonAtlas);
        AddTorchFlame(_act1Group.transform, new Vector3(2.2f, 2.60f, -0.88f), new Color(1.0f, 0.68f, 0.34f), 0.62f, 6.0f, 0.45f);

        // 성문 밖 전방위(-4..8) 황혼 초원 & 숲·원경 산맥 (우측 측면 카메라 시야까지 지면 완전 연속)
        BuildHexGroundGrid(_act1Group.transform, -9, 9, -4, 8, 2.3f, walkableActIndex: 1, excludeLocalXZ: new Rect(-3.6f, -9.0f, 7.2f, 9.2f));
        SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act1Group.transform, "ExitStep0", new Vector3(0f, -0.02f, 2.0f), new Vector3(0.85f, 1f, 0.85f), null, _matDungeonAtlas, walkableActIndex: 1);
        SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act1Group.transform, "ExitStep1", new Vector3(0f, -0.02f, 4.8f), new Vector3(0.95f, 1f, 0.95f), null, _matDungeonAtlas, walkableActIndex: 1);
        SpawnEndingAsset("EndingAssets/Medieval/trees_A_large", _act1Group.transform, "OutsideTreesL", new Vector3(-6.2f, 0f, 5.4f), Vector3.one * 2.5f, new Vector3(0f, 25f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_B_large", _act1Group.transform, "OutsideTreesMidL", new Vector3(-9.5f, 0f, 3.8f), Vector3.one * 2.6f, new Vector3(0f, -20f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_A_large", _act1Group.transform, "OutsideTreesFarL", new Vector3(-11.8f, 0f, 8.2f), Vector3.one * 2.8f, new Vector3(0f, 55f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_B_large", _act1Group.transform, "OutsideTreesR", new Vector3(7.6f, 0f, 9.0f), Vector3.one * 2.5f, new Vector3(0f, -40f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_A_large", _act1Group.transform, "OutsideTreesBackL", new Vector3(-13.5f, 0f, -3.5f), Vector3.one * 2.7f, new Vector3(0f, 15f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/rock_single_A", _act1Group.transform, "OutsideRockL", new Vector3(-3.8f, 0f, 4.4f), Vector3.one * 2.4f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/rock_single_B", _act1Group.transform, "OutsideRockR", new Vector3(3.2f, 0f, 6.6f), Vector3.one * 2.2f, new Vector3(0f, 65f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_A_trees", _act1Group.transform, "HorizonHillSide", new Vector3(-24f, -0.8f, 8f), Vector3.one * 4.5f, new Vector3(0f, 75f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_B_trees", _act1Group.transform, "HorizonHillBackSide", new Vector3(-22f, -0.9f, -10f), Vector3.one * 4.6f, new Vector3(0f, 110f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/mountain_B_grass_trees", _act1Group.transform, "HorizonMountSide", new Vector3(-32f, -1.2f, 16f), Vector3.one * 5.5f, new Vector3(0f, 62f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_A_trees", _act1Group.transform, "HorizonHillL", new Vector3(-12f, -1.0f, 28f), Vector3.one * 4.8f, new Vector3(0f, 20f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/mountain_A_grass_trees", _act1Group.transform, "HorizonMountR", new Vector3(10f, -1.0f, 32f), Vector3.one * 5.8f, new Vector3(0f, -35f, 0f), _matMedievalAtlas);
    }

    // --- 2막: 황혼빛 아래 자유의 길 · 숲과 다리를 건너며 만끽하는 해방감 ---
    private void BuildAct2StageSet()
    {
        _act2Group = new GameObject("Act2_FreedomRoad");
        _act2Group.transform.SetParent(_stageRoot.transform, false);

        HCutsceneStageHelper.SpawnGroundUnderlay(_act2Group.transform, "Act2GrassUnderlay",
            new Vector3(0f, -0.16f, 4f), new Vector2(150f, 110f), new Color(0.18f, 0.28f, 0.16f, 1f), _allocatedMaterials);

        // 가로로 길게 이어지는 6각 잔디 대지 + 중앙 모험길 + 중세 다리 (카메라 좌우 패닝 전역 커버)
        BuildHexGroundGrid(_act2Group.transform, -8, 9, -5, 6, 2.4f, roadRowR: 0, walkableActIndex: 2);
        SpawnEndingAsset("EndingAssets/Medieval/building_bridge_A", _act2Group.transform, "FreedomBridge",
            new Vector3(3.0f, 0.04f, 0f), Vector3.one * 2.4f, new Vector3(0f, -60f, 0f), _matMedievalAtlas, walkableActIndex: 2);

        // 길 앞뒤 울타리·바위·숲 나무 배치 (도로·다리를 가리지 않도록 외곽 배치)
        float[] propX = { -21f, -15f, -9.5f, -4.5f, 0f, 6.5f, 11.5f, 16.5f, 22f };
        for (int i = 0; i < propX.Length; i++)
        {
            string treeAsset = (i % 2 == 0) ? "EndingAssets/Medieval/trees_A_large" : "EndingAssets/Medieval/trees_B_large";
            SpawnEndingAsset(treeAsset, _act2Group.transform, $"ForestBack_{i}",
                new Vector3(propX[i], 0f, 4.8f + (i % 2) * 1.4f), Vector3.one * (2.5f + (i % 3) * 0.3f),
                new Vector3(0f, i * 45f, 0f), _matMedievalAtlas);
            SpawnEndingAsset("EndingAssets/Medieval/rock_single_A", _act2Group.transform, $"PathRock_{i}",
                new Vector3(propX[i] + 1.4f, 0f, (i % 2 == 0) ? -2.9f : 3.0f), Vector3.one * 2.0f,
                new Vector3(0f, i * 70f, 0f), _matMedievalAtlas);
        }

        // 중경 중세 왕국 마을 & 성채 실루엣 (하늘·구름과 겹치지 않는 적정 원근)
        SpawnEndingAsset("EndingAssets/Medieval/building_castle_red", _act2Group.transform, "DistantDemonCastle",
            new Vector3(-15.5f, 0f, 12.5f), Vector3.one * 2.4f, new Vector3(0f, 25f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/building_tower_A_blue", _act2Group.transform, "TownTower",
            new Vector3(-6.2f, 0f, 11.5f), Vector3.one * 2.4f, new Vector3(0f, -15f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/building_tavern_red", _act2Group.transform, "TownTavern",
            new Vector3(1.5f, 0f, 11.0f), Vector3.one * 2.6f, new Vector3(0f, 12f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/building_home_A_red", _act2Group.transform, "TownHomeA",
            new Vector3(8.5f, 0f, 11.5f), Vector3.one * 2.6f, new Vector3(0f, -30f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/building_home_B_red", _act2Group.transform, "TownHomeB",
            new Vector3(14.5f, 0f, 12.0f), Vector3.one * 2.6f, new Vector3(0f, 40f, 0f), _matMedievalAtlas);

        // 원경 산맥 & 언덕 & 구름 (좌우 광폭 원경 포함)
        SpawnEndingAsset("EndingAssets/Medieval/hills_B_trees", _act2Group.transform, "FarHillOuterL", new Vector3(-36f, -1.2f, 24f), Vector3.one * 5.2f, new Vector3(0f, 35f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_A_trees", _act2Group.transform, "FarHillL", new Vector3(-22f, -1.2f, 38f), Vector3.one * 5.0f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/mountain_A_grass_trees", _act2Group.transform, "FarMountC", new Vector3(-2f, -1.2f, 44f), Vector3.one * 5.8f, new Vector3(0f, 18f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/mountain_B_grass_trees", _act2Group.transform, "FarMountR", new Vector3(19f, -1.2f, 41f), Vector3.one * 5.6f, new Vector3(0f, -24f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_A_trees", _act2Group.transform, "FarHillOuterR", new Vector3(34f, -1.2f, 26f), Vector3.one * 5.2f, new Vector3(0f, -40f, 0f), _matMedievalAtlas);

        for (int c = 0; c < 5; c++)
        {
            string cloudAsset = (c % 2 == 0) ? "EndingAssets/Medieval/cloud_big" : "EndingAssets/Medieval/cloud_small";
            var cl = SpawnEndingAsset(cloudAsset, _act2Group.transform, $"SkyCloud_{c}",
                new Vector3(-18f + c * 9f, 7.2f + (c % 2) * 1.2f, 26f + (c % 3) * 2.5f), Vector3.one * 1.6f,
                null, _matMedievalAtlas);
            if (cl != null) _clouds.Add(cl.transform);
        }
    }

    // --- 3막: 평화로운 고대 광장에서 기뻐하던 찰나, 발밑 룬 포탈이 폭발하며 강제 텔포 ---
    private void BuildAct3StageSet(Shader unlit)
    {
        _act3Group = new GameObject("Act3_TeleportTrap");
        _act3Group.transform.SetParent(_stageRoot.transform, false);
        _act3Crystals.Clear();

        HCutsceneStageHelper.SpawnGroundUnderlay(_act3Group.transform, "Act3GrassUnderlay",
            new Vector3(0f, -0.16f, 4f), new Vector2(130f, 110f), new Color(0.18f, 0.28f, 0.16f, 1f), _allocatedMaterials);

        // 외곽 대지 + 중앙 석조 유적 광장 (모두 바닥 콜라이더 등록)
        BuildHexGroundGrid(_act3Group.transform, -7, 7, -5, 7, 2.3f, walkableActIndex: 3);
        for (int gx = -1; gx <= 1; gx++)
        {
            for (int gz = -1; gz <= 1; gz++)
            {
                SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act3Group.transform, $"PlazaSlab_{gx}_{gz}",
                    new Vector3(gx * 3.88f, -0.02f, gz * 3.88f), Vector3.one, null, _matDungeonAtlas, walkableActIndex: 3);
            }
        }

        // 마을 쉼터 소품 (우물·집·울타리) & 고대 기둥 + 반짝이는 차원 수정 4기
        SpawnEndingAsset("EndingAssets/Medieval/building_well_blue", _act3Group.transform, "SanctuaryWell", new Vector3(-4.8f, 0f, 4.6f), Vector3.one * 2.5f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/building_home_B_red", _act3Group.transform, "SanctuaryHome", new Vector3(6.2f, 0f, 6.2f), Vector3.one * 2.8f, new Vector3(0f, -35f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_A_large", _act3Group.transform, "SanctuaryTreeL", new Vector3(-6.4f, 0f, 5.2f), Vector3.one * 2.8f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_B_large", _act3Group.transform, "SanctuaryTreeR", new Vector3(6.8f, 0f, 2.4f), Vector3.one * 2.6f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/trees_A_large", _act3Group.transform, "SanctuaryTreeM", new Vector3(-1.8f, 0f, 9.6f), Vector3.one * 2.6f, new Vector3(0f, 35f, 0f), _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/hills_B_trees", _act3Group.transform, "SanctuaryHill", new Vector3(-12f, -1.4f, 32f), Vector3.one * 5.2f, null, _matMedievalAtlas);
        SpawnEndingAsset("EndingAssets/Medieval/mountain_A_grass_trees", _act3Group.transform, "SanctuaryMount", new Vector3(11f, -1.4f, 35f), Vector3.one * 5.6f, new Vector3(0f, -20f, 0f), _matMedievalAtlas);

        Vector3[] pillarSpots = {
            new Vector3(-3.8f, 0f, 3.3f), new Vector3(3.8f, 0f, 3.3f),
            new Vector3(-4.6f, 0f, -1.8f), new Vector3(4.6f, 0f, -1.8f)
        };
        for (int i = 0; i < pillarSpots.Length; i++)
        {
            SpawnEndingAsset("EndingAssets/Dungeon/pillar_decorated", _act3Group.transform, $"AncientPillar_{i}",
                pillarSpots[i], Vector3.one * 0.85f, new Vector3(0f, i * 90f, 0f), _matDungeonAtlas);
            var crystal = SpawnAbyssCrystal(_act3Group.transform,
                Vector3.Lerp(Vector3.zero, pillarSpots[i], 0.65f), 0.72f, new Vector3(0f, i * 45f, 0f));
            if (crystal != null) _act3Crystals.Add(crystal.transform);
        }

        // 발밑 차원 룬 마법진 & 상승 빛기둥 (PlazaSlab 윗면 y=0.03 위로 0.036에 평면 배치)
        var portalObj = new GameObject("TeleportRuneCircle");
        portalObj.transform.SetParent(_act3Group.transform, false);
        portalObj.transform.localPosition = new Vector3(0f, 0.036f, 0f);
        portalObj.transform.localScale = Vector3.zero;
        _act3PortalGroup = portalObj.transform;

        Material cyanRune = CreateColorMaterial(unlit, new Color(0.32f, 0.92f, 1.0f, 1f), new Color(0.55f, 1.4f, 2.0f, 1f));
        _act3RuneOuter = CreateRuneCircleRing(portalObj.transform, "OuterRuneRing", 2.05f, 0.14f, _matPortalGlow);
        _act3RuneInner = CreateRuneCircleRing(portalObj.transform, "InnerRuneRing", 1.25f, 0.10f, cyanRune);

        var beamGo = CreateDecorPrimitive(PrimitiveType.Cylinder, portalObj.transform, "PortalVortexBeam",
            new Vector3(0f, 4.0f, 0f), new Vector3(2.1f, 4.2f, 2.1f), _matPortalBeam);
        _act3PortalBeam = beamGo.transform;
        _act3PortalBeam.gameObject.SetActive(false);

        var pLightObj = new GameObject("PortalArcaneLight", typeof(Light));
        pLightObj.transform.SetParent(portalObj.transform, false);
        pLightObj.transform.localPosition = new Vector3(0f, 1.4f, 0f);
        _act3PortalLight = pLightObj.GetComponent<Light>();
        _act3PortalLight.type = LightType.Point;
        _act3PortalLight.color = new Color(0.62f, 0.38f, 1.0f);
        _act3PortalLight.intensity = 0f;
        _act3PortalLight.range = 12f;
        _act3PortalLight.shadows = LightShadows.None;
    }

    // --- 4막: 비대칭 심연 던전 폐허 & 우측 상향 계단 유적 (1막 성문과 완전히 다른 구도) ---
    private void BuildAct4StageSet(Shader unlit)
    {
        _act4Group = new GameObject("Act4_UnknownDungeon");
        _act4Group.transform.SetParent(_stageRoot.transform, false);
        _floatingMotes.Clear();

        HCutsceneStageHelper.SpawnGroundUnderlay(_act4Group.transform, "Act4AbyssUnderlay",
            new Vector3(0f, -0.20f, 4f), new Vector2(110f, 110f), new Color(0.06f, 0.04f, 0.12f, 1f), _allocatedMaterials);

        // 확장된 수평 석판 + 깨진 석판 (3.90m 겹침 배치로 틈/바닥 구멍 완전 제거 & walkableActIndex=4)
        for (int gx = -4; gx <= 4; gx++)
        {
            for (int gz = -2; gz <= 4; gz++)
            {
                bool useBroken = (Mathf.Abs(gx) >= 2 || (gx + gz) % 2 != 0);
                string tileAsset = useBroken ? "EndingAssets/Dungeon/floor_tile_small_broken_A" : "EndingAssets/Dungeon/floor_tile_large";
                Vector3 tileScale = useBroken ? new Vector3(2f, 1f, 2f) : Vector3.one;
                SpawnEndingAsset(tileAsset, _act4Group.transform, $"AbyssTile_{gx}_{gz}",
                    new Vector3(gx * 3.90f, -0.05f, gz * 3.90f), tileScale, null, _matDungeonAtlas, walkableActIndex: 4);
            }
        }

        // 우측 전방 대각선으로 뻗어 오르는 거대한 심연 계단 & 기둥으로 받쳐진 상층 폐허 단상
        SpawnEndingAsset("EndingAssets/Dungeon/stairs_wide", _act4Group.transform, "AbyssStairs",
            new Vector3(2.4f, -0.05f, 7.6f), new Vector3(1.15f, 1.05f, 1.15f), new Vector3(0f, 162f, 0f), _matDungeonAtlas, walkableActIndex: 4);
        SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act4Group.transform, "UpperLandingL",
            new Vector3(0.4f, 3.42f, 12.6f), new Vector3(1.15f, 1f, 1.05f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/floor_tile_large", _act4Group.transform, "UpperLandingR",
            new Vector3(3.8f, 3.42f, 12.2f), new Vector3(1.15f, 1f, 1.05f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_pillar", _act4Group.transform, "UpperSupportL",
            new Vector3(-0.6f, -0.05f, 12.6f), new Vector3(1.0f, 0.90f, 1.0f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_pillar", _act4Group.transform, "UpperSupportR",
            new Vector3(4.8f, -0.05f, 12.0f), new Vector3(1.0f, 0.90f, 1.0f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "UpperAbyssBackdropL",
            new Vector3(-1.2f, 0f, 15.0f), new Vector3(1.4f, 2.2f, 1f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "UpperAbyssBackdropR",
            new Vector3(3.6f, 0f, 14.8f), new Vector3(1.4f, 2.2f, 1f), null, _matDungeonAtlas);

        SpawnEndingAsset("EndingAssets/Dungeon/wall_arched", _act4Group.transform, "DistantAbyssArch",
            new Vector3(0.4f, 3.45f, 12.8f), new Vector3(1.30f, 1.30f, 1.1f), new Vector3(0f, 14f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_broken", _act4Group.transform, "DistantAbyssWall",
            new Vector3(3.8f, 3.45f, 12.2f), new Vector3(1.35f, 1.35f, 1.1f), new Vector3(0f, -18f, 0f), _matDungeonAtlas);
        var upperGlow = new GameObject("UpperAbyssGlow", typeof(Light));
        upperGlow.transform.SetParent(_act4Group.transform, false);
        upperGlow.transform.localPosition = new Vector3(2.0f, 5.2f, 11.2f);
        var gl = upperGlow.GetComponent<Light>();
        gl.type = LightType.Point;
        gl.color = new Color(0.48f, 0.36f, 1.0f);
        gl.intensity = 2.8f;
        gl.range = 14f;
        gl.shadows = LightShadows.None;

        // 좌우 비대칭 붕괴 성벽·기둥·잔해 (창문 뒤 외벽 보강으로 허공 구멍 차단)
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "AbyssWallLBacking",
            new Vector3(-4.2f, 0f, 4.45f), new Vector3(1.25f, 1.25f, 1f), new Vector3(0f, 38f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_archedwindow_open", _act4Group.transform, "AbyssWallL",
            new Vector3(-4.8f, 0f, 3.6f), new Vector3(1.2f, 1.25f, 1f), new Vector3(0f, 38f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall_broken", _act4Group.transform, "AbyssWallR",
            new Vector3(6.2f, 0f, 3.6f), new Vector3(1.2f, 1.25f, 1f), new Vector3(0f, -64f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "AbyssPerimeterBackL",
            new Vector3(-6.8f, 0f, 9.6f), new Vector3(1.35f, 1.4f, 1f), new Vector3(0f, 22f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/wall", _act4Group.transform, "AbyssPerimeterBackR",
            new Vector3(8.2f, 0f, 9.2f), new Vector3(1.35f, 1.4f, 1f), new Vector3(0f, -32f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/pillar_decorated", _act4Group.transform, "AbyssPillarL",
            new Vector3(-3.6f, 0f, 1.8f), new Vector3(1.0f, 1.25f, 1.0f), null, _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/pillar_decorated", _act4Group.transform, "AbyssPillarR",
            new Vector3(5.4f, 0f, 4.4f), new Vector3(1.0f, 1.25f, 1.0f), new Vector3(0f, 30f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/rubble_large", _act4Group.transform, "AbyssRubbleL",
            new Vector3(-5.2f, 0f, -0.5f), Vector3.one * 0.56f, new Vector3(0f, 40f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/rubble_half", _act4Group.transform, "AbyssRubbleR",
            new Vector3(5.2f, 0f, -1.2f), Vector3.one * 0.62f, new Vector3(0f, -25f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/banner_triple_blue", _act4Group.transform, "Chapter2BannerL",
            new Vector3(-4.3f, 1.5f, 3.2f), Vector3.one * 0.78f, new Vector3(0f, 38f, 0f), _matDungeonAtlas);
        SpawnEndingAsset("EndingAssets/Dungeon/chest_gold", _act4Group.transform, "NextChest",
            new Vector3(-3.7f, 0f, 0.8f), Vector3.one * 0.76f, new Vector3(0f, 48f, 0f), _matDungeonAtlas);

        // 비대칭 푸른 심연 횃불 & 차원 수정 군락
        Vector3[] torchPos = { new Vector3(-3.2f, 0.35f, 2.8f), new Vector3(4.5f, 0.35f, 5.2f) };
        for (int i = 0; i < torchPos.Length; i++)
        {
            SpawnEndingAsset("EndingAssets/Dungeon/torch_lit", _act4Group.transform, $"AbyssTorch_{i}",
                torchPos[i], Vector3.one * 1.05f, null, _matDungeonAtlas);
            AddTorchFlame(_act4Group.transform, torchPos[i] + Vector3.up * 0.60f, new Color(0.50f, 0.72f, 1.0f), 1.6f, 10f, 0.68f);
        }
        SpawnAbyssCrystal(_act4Group.transform, new Vector3(-2.8f, 0f, 2.4f), 1.15f, new Vector3(0f, 20f, 0f));
        SpawnAbyssCrystal(_act4Group.transform, new Vector3(3.6f, 0f, 2.0f), 1.25f, new Vector3(0f, -25f, 0f));

        // 텔포 착지 바닥의 식어가는 포탈 잔광 룬 링 (바닥 y=0.015 밀착)
        _act4PortalRemnant = CreateRuneCircleRing(_act4Group.transform, "LandingPortalRemnant", 1.75f, 0.11f, _matPortalGlow);
        _act4PortalRemnant.localPosition = new Vector3(0f, 0.015f, 0f);
        var remLightObj = new GameObject("LandingPortalLight", typeof(Light));
        remLightObj.transform.SetParent(_act4Group.transform, false);
        remLightObj.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        _act4PortalLight = remLightObj.GetComponent<Light>();
        _act4PortalLight.type = LightType.Point;
        _act4PortalLight.color = new Color(0.55f, 0.34f, 1.0f);
        _act4PortalLight.intensity = 1.4f;
        _act4PortalLight.range = 8f;
        _act4PortalLight.shadows = LightShadows.None;

        // 부유하는 보라·은빛 심연 입자
        Material moteMat = CreateColorMaterial(unlit, new Color(0.75f, 0.62f, 1.0f), new Color(1.0f, 0.72f, 1.5f));
        for (int i = 0; i < 14; i++)
        {
            var m = CreateDecorPrimitive(PrimitiveType.Sphere, _act4Group.transform, $"AbyssMote_{i}",
                new Vector3(UnityEngine.Random.Range(-4.8f, 4.8f), UnityEngine.Random.Range(0.4f, 3.8f), UnityEngine.Random.Range(-1.2f, 5.2f)),
                Vector3.one * 0.08f, moteMat);
            _floatingMotes.Add(m.transform);
        }
    }

    // =========================================================================
    // 2. UI 캔버스 & 하단 5_Renew 자막 바 구성 (SafeArea & 노치 대응)
    // =========================================================================

    private void BuildEndingUI()
    {
        var ui = HCutsceneStageHelper.BuildCutsceneUIShell(
            "EndingCutscene_Canvas", 9999, "EndingModalRoot", "Ending3DStageView",
            _renderTexture, koreanFont, _theme, _spriteGuide,
            OnNextButtonClicked, OnSkipClicked);
        _canvas = ui.canvas;
        _modalRoot = ui.modalRoot;
        _canvasGroup = ui.canvasGroup;
        _stageRawImage = ui.stageRawImage;
        _teleportFlashImg = ui.teleportFlashImg;
        _episodeBannerText = ui.episodeBannerText;
        _skipButton = ui.skipButton;
        _bottomNarrationBar = ui.bottomNarrationBar;
        _portraitImg = ui.portraitImg;
        _speakerTagText = ui.speakerTagText;
        _pageDotsText = ui.pageDotsText;
        _subtitleText = ui.subtitleText;
        _nextButton = ui.nextButton;
        _nextBtnText = ui.nextBtnText;
    }

    // =========================================================================
    // 3. 컷신 시퀀스 재생 + 실시간 3D 무대/카메라/나비/연기 애니메이션
    // =========================================================================

    private void Update()
    {
        if (!_isPlaying) return;

        if (_isInResults)
        {
            var rkb = Keyboard.current;
            if (rkb != null && (rkb.spaceKey.wasPressedThisFrame || rkb.enterKey.wasPressedThisFrame || rkb.numpadEnterKey.wasPressedThisFrame || rkb.escapeKey.wasPressedThisFrame))
                OnCurtainClicked();
            return;
        }

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        SyncRenderTextureToScreenAspect();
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

    private float _camShakeTime = 0f;
    private float _camShakeDuration = 0.01f;
    private float _camShakeAmp = 0f;

    private void TriggerStageShake(float duration, float amplitude)
    {
        _camShakeTime = Mathf.Max(_camShakeTime, duration);
        _camShakeDuration = Mathf.Max(0.01f, _camShakeTime);
        _camShakeAmp = Mathf.Max(_camShakeAmp, amplitude);
    }

    private void UpdateCameraTracking(float dt)
    {
        if (_stageCamera == null || _puppet == null) return;
        Vector3 desiredTarget = _camFocusPos;
        if (_currentSlideIndex == 1) // 2막 자유의 길: 다리 위 높이까지 자연 추적, 발끝이 하단 자막에 가려지지 않게 프레이밍
        {
            float baseFocusY = StageOrigin.y + 0.70f;
            float heroFocusY = Mathf.Max(baseFocusY, _puppet.transform.position.y - 0.16f);
            desiredTarget = new Vector3(_puppet.transform.position.x + 0.45f, Mathf.Lerp(baseFocusY, heroFocusY, 0.55f), StageOrigin.z + 0.7f);
        }
        Vector3 currentLookTarget = Vector3.Lerp(_stageCamera.transform.position - _camOffset, desiredTarget, dt * _camSmoothSpeed);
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

        // 구름 이동 (2막)
        for (int i = 0; i < _clouds.Count; i++)
        {
            var c = _clouds[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            Vector3 p = c.localPosition;
            p.x += dt * (0.45f + (i % 2) * 0.25f);
            if (p.x > 26f) p.x = -26f;
            c.localPosition = p;
        }

        // 3막 차원 룬 마법진 & 수정 회전
        if (_act3Group != null && _act3Group.activeInHierarchy)
        {
            if (_act3RuneOuter != null) _act3RuneOuter.Rotate(0f, dt * 115f, 0f, Space.Self);
            if (_act3RuneInner != null) _act3RuneInner.Rotate(0f, -dt * 185f, 0f, Space.Self);
            if (_act3PortalBeam != null && _act3PortalBeam.gameObject.activeSelf)
            {
                float pulse = 1.0f + Mathf.Sin(t * 20f) * 0.12f;
                Vector3 bs = _act3PortalBeam.localScale;
                _act3PortalBeam.localScale = new Vector3(bs.x, 4.2f, bs.x) * 0.5f + new Vector3(1.1f * pulse, 2.1f, 1.1f * pulse);
            }
            for (int i = 0; i < _act3Crystals.Count; i++)
            {
                var cr = _act3Crystals[i];
                if (cr != null) cr.Rotate(0f, dt * (24f + i * 6f), 0f, Space.Self);
            }
        }

        // 4막 착지 포탈 잔광 회전 & 차원 입자 부유
        if (_act4Group != null && _act4Group.activeInHierarchy && _act4PortalRemnant != null)
        {
            _act4PortalRemnant.Rotate(0f, dt * 45f, 0f, Space.Self);
        }

        for (int i = 0; i < _floatingMotes.Count; i++)
        {
            var m = _floatingMotes[i];
            if (m == null || !m.gameObject.activeInHierarchy) continue;
            Vector3 p = m.localPosition;
            p.y += dt * (0.42f + (i % 3) * 0.14f);
            p.x += Mathf.Sin(t * 1.6f + i) * dt * 0.25f;
            if (p.y > 4.6f) p.y = 0.25f;
            m.localPosition = p;
        }
    }

    private IEnumerator EndingCutsceneRoutine()
    {
        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = 0f;
            _canvasGroup.DOFade(1f, 0.55f).SetUpdate(true);
        }

        for (int i = 0; i < Slides.Length; i++)
        {
            _currentSlideIndex = i;
            var slide = Slides[i];

            ApplyActVisuals(slide);

            if (!string.IsNullOrEmpty(slide.soundCue))
                HSoundMng.PlayEffectIfExists(slide.soundCue, 0.65f);
            if (!string.IsNullOrEmpty(slide.voiceCue))
                HSoundMng.PlayVoice(slide.voiceCue);

            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            _typewriterRoutine = StartCoroutine(TypewriterRoutine(FormatText(slide.subtitle)));

            _canAdvanceManually = false;
            _nextSlideRequested = false;
            float elapsed = 0f;

            // 최소 0.45초 후부터 클릭 진행 가능; 음성·자막이 끝나도 자동 전환하지 않고 사용자 입력(다음/클릭) 시에만 진행
            while (true)
            {
                if (_isInResults || !_isPlaying) yield break;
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

        CompleteCutsceneActs();
    }

    private bool _nextSlideRequested = false;

    private void ApplyActVisuals(EndingSlide slide)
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
        if (_teleportFlashImg != null && act != 4)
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
                Material skyMat = (act <= 3) ? _skyTwilightMat : (_skyAbyssMat ?? _skyTwilightMat);
                if (skyMat != null)
                {
                    _cameraSkybox.material = skyMat;
                    _stageCamera.clearFlags = CameraClearFlags.Skybox;
                }
            }

            switch (act)
            {
                case 1:
                    _stageCamera.fieldOfView = 48f;
                    _stageCamera.backgroundColor = new Color(0.28f, 0.22f, 0.38f, 1f);
                    _camFocusPos = StageOrigin + new Vector3(0f, 1.05f, 0.2f);
                    _camOffset = new Vector3(0.95f, 1.05f, -5.8f);
                    RenderSettings.ambientLight = new Color(0.56f, 0.50f, 0.68f, 1f);
                    RenderSettings.fogColor = new Color(0.46f, 0.34f, 0.52f, 1f);
                    RenderSettings.fogStartDistance = 20f;
                    RenderSettings.fogEndDistance = 70f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(32f, 152f, 0f);
                        _sunKeyLight.color = new Color(1.0f, 0.88f, 0.78f);
                        _sunKeyLight.intensity = 0.96f;
                    }
                    break;
                case 2:
                    _stageCamera.fieldOfView = 42f;
                    _stageCamera.backgroundColor = new Color(0.32f, 0.24f, 0.42f, 1f);
                    _camFocusPos = StageOrigin + new Vector3(-7.0f, 0.78f, 0.7f);
                    _camOffset = new Vector3(3.4f, 1.95f, -7.2f);
                    RenderSettings.ambientLight = new Color(0.54f, 0.48f, 0.66f, 1f);
                    RenderSettings.fogColor = new Color(0.44f, 0.34f, 0.54f, 1f);
                    RenderSettings.fogStartDistance = 22f;
                    RenderSettings.fogEndDistance = 76f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(32f, 24f, 0f);
                        _sunKeyLight.color = new Color(1.0f, 0.90f, 0.80f);
                        _sunKeyLight.intensity = 0.92f;
                    }
                    break;
                case 3:
                    _stageCamera.fieldOfView = 41f;
                    _stageCamera.backgroundColor = new Color(0.28f, 0.20f, 0.38f, 1f);
                    _camFocusPos = StageOrigin + new Vector3(0f, 1.05f, 0.5f);
                    _camOffset = new Vector3(-1.4f, 2.25f, -8.4f);
                    RenderSettings.ambientLight = new Color(0.54f, 0.48f, 0.66f, 1f);
                    RenderSettings.fogColor = new Color(0.42f, 0.32f, 0.54f, 1f);
                    RenderSettings.fogStartDistance = 20f;
                    RenderSettings.fogEndDistance = 68f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(34f, 26f, 0f);
                        _sunKeyLight.color = new Color(1.0f, 0.88f, 0.76f);
                        _sunKeyLight.intensity = 0.94f;
                    }
                    break;
                case 4:
                    _stageCamera.fieldOfView = 46f;
                    _stageCamera.backgroundColor = new Color(0.10f, 0.06f, 0.18f, 1f);
                    _camFocusPos = StageOrigin + new Vector3(0.6f, 0.92f, 1.8f);
                    _camOffset = new Vector3(-3.4f, 1.75f, -6.2f);
                    RenderSettings.ambientLight = new Color(0.28f, 0.25f, 0.48f, 1f);
                    RenderSettings.fogColor = new Color(0.12f, 0.08f, 0.22f, 1f);
                    RenderSettings.fogStartDistance = 14f;
                    RenderSettings.fogEndDistance = 52f;
                    if (_sunKeyLight != null)
                    {
                        _sunKeyLight.transform.localRotation = Quaternion.Euler(38f, 18f, 0f);
                        _sunKeyLight.color = new Color(0.84f, 0.78f, 1.0f);
                        _sunKeyLight.intensity = 0.72f;
                    }
                    break;
            }
            _stageCamera.transform.position = _camFocusPos + _camOffset;
            _stageCamera.transform.LookAt(_camFocusPos);
        }

        if (_episodeBannerText != null)
            _episodeBannerText.text = $"<color=#FFB35C>{slide.episodeTag}</color>  ·  {slide.episodeTitle}";
        if (_speakerTagText != null)
            _speakerTagText.text = $"<color=#FFB35C>◆</color> {slide.speaker}  <color=#D9BF8C>|  {slide.episodeTitle}</color>";
        if (_nextBtnText != null)
            _nextBtnText.text = (act == Slides.Length) ? "엔딩 마침  ▶" : "다음  ▶";
        UpdatePageDots(act - 1);

        if (_actMotionRoutine != null) StopCoroutine(_actMotionRoutine);
        switch (act)
        {
            case 1: _actMotionRoutine = StartCoroutine(RoutineAct1_GateEscape()); break;
            case 2: _actMotionRoutine = StartCoroutine(RoutineAct2_FreedomRun()); break;
            case 3: _actMotionRoutine = StartCoroutine(RoutineAct3_TeleportTrap()); break;
            case 4: _actMotionRoutine = StartCoroutine(RoutineAct4_UnknownDungeon()); break;
        }
    }

    // --- 1막: 성 내부에서 문 앞으로 걸어가 나무 성문을 직접 열고, 황혼빛 들판으로 탈출 ---
    private IEnumerator RoutineAct1_GateEscape()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        if (_act1DoorMain != null) _act1DoorMain.localRotation = Quaternion.identity;

        Vector3 corridorStart = StageOrigin + new Vector3(0f, 0f, -2.2f);
        corridorStart.y = SampleActFloorY(1, corridorStart) + 1.0f;
        Vector3 doorFront = StageOrigin + new Vector3(0f, 0f, -0.95f);
        doorFront.y = SampleActFloorY(1, doorFront) + 1.0f;
        Vector3 throughDoor = StageOrigin + new Vector3(0f, 0f, 1.35f);
        throughDoor.y = SampleActFloorY(1, throughDoor) + 1.0f;
        Vector3 outsidePos = StageOrigin + new Vector3(0f, 0f, 3.6f);
        outsidePos.y = SampleActFloorY(1, outsidePos) + 1.0f;
        Vector3 strollEndPos = StageOrigin + new Vector3(0.25f, 0f, 4.4f);
        strollEndPos.y = SampleActFloorY(1, strollEndPos) + 1.0f;

        _puppet.transform.position = corridorStart;
        _puppet.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        // 1) 성 안에서 닫힌 나무 성문 앞까지 걸어감 (카메라 여유 거리 확보로 투구가 화면 가리지 않음)
        float approachDur = 0.85f;
        float t = 0f;
        _puppet.SetLocomotion(isGrounded: true, speedRatio: 0.56f, vertSpeed: 0f);
        while (t < approachDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / approachDur);
            Vector3 pos = Vector3.Lerp(corridorStart, doorFront, p);
            pos.y = SampleActFloorY(1, pos) + 1.0f;
            _puppet.transform.position = pos;
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.05f, 0.2f), StageOrigin + new Vector3(0f, 1.05f, 0.8f), p);
            _camOffset = Vector3.Lerp(new Vector3(0.95f, 1.05f, -5.8f), new Vector3(0.55f, 1.05f, -5.0f), p);
            yield return null;
        }

        // 2) 닫힌 나무 성문 경첩(+92도, 바깥 +Z 방향)을 밀어 활짝 열림 (0.85 ~ 1.75s)
        _puppet.SetLocomotion(isGrounded: true, speedRatio: 0f, vertSpeed: 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Stretch);
        float openDur = 0.90f;
        t = 0f;
        while (t < openDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / openDur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            if (_act1DoorMain != null) _act1DoorMain.localRotation = Quaternion.Euler(0f, 92f * ease, 0f);
            yield return null;
        }
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        // 3) 열린 아치 사이로 성 밖 황혼빛 초원을 향해 달려 나가고, 카메라가 문 밖을 통과해 3/4 측면으로 빠짐 (1.75 ~ 3.25s)
        float runOutDur = 1.50f;
        t = 0f;
        _puppet.SetLocomotion(isGrounded: true, speedRatio: 0.92f, vertSpeed: 0f);
        while (t < runOutDur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / runOutDur);
            Vector3 pos = (p < 0.48f)
                ? Vector3.Lerp(doorFront, throughDoor, p / 0.48f)
                : Vector3.Lerp(throughDoor, outsidePos, (p - 0.48f) / 0.52f);
            pos.y = SampleActFloorY(1, pos) + 1.0f;
            _puppet.transform.position = pos;

            // 전반: 열린 아치 구멍을 안전하게 통과 (camZ: -4.2 -> +1.4, 캐릭터와 >=2.4m 유지)
            // 후반: 성벽 밖(camZ >= 1.4)으로 나온 뒤에만 우측 3/4 측면 구도로 전개 (성문 왼쪽·황혼 풍경 오른쪽)
            if (p <= 0.55f)
            {
                float c1 = Mathf.SmoothStep(0f, 1f, p / 0.55f);
                _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 1.05f, 0.8f), StageOrigin + new Vector3(0f, 0.92f, 3.6f), c1);
                _camOffset = Vector3.Lerp(new Vector3(0.55f, 1.05f, -5.0f), new Vector3(0.30f, 1.05f, -2.2f), c1);
            }
            else
            {
                float c2 = Mathf.SmoothStep(0f, 1f, (p - 0.55f) / 0.45f);
                _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0f, 0.92f, 3.6f), StageOrigin + new Vector3(0f, 0.88f, 2.6f), c2);
                _camOffset = Vector3.Lerp(new Vector3(0.30f, 1.05f, -2.2f), new Vector3(5.8f, 1.25f, 1.4f), c2);
            }
            yield return null;
        }

        // 4) 멈춰 서서 해방감 만끽 후 기쁨의 만세 도약 & 한 걸음 내디딤 (3.25 ~ 5.6s)
        _puppet.SetLocomotion(isGrounded: true, speedRatio: 0f, vertSpeed: 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Stretch);
        yield return new WaitForSecondsRealtime(0.70f);

        yield return SingleJumpArc(outsidePos, 0.88f, 0.68f, HEndingHeroPuppet.EPoseMode.Cheer, actNumber: 1);
        _puppet.TriggerLandSquash(7.5f);

        yield return WalkBetween(outsidePos, strollEndPos, 0.95f, 0.44f, HEndingHeroPuppet.EPoseMode.OpenArmsRun, actNumber: 1);
        _puppet.SetLocomotion(isGrounded: true, speedRatio: 0f, vertSpeed: 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
    }

    // --- 2막: 황혼빛 아래 자유의 길 · 숲과 다리 위를 건너며 만끽하는 해방감 ---
    private IEnumerator RoutineAct2_FreedomRun()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();

        Vector3 pA = StageOrigin + new Vector3(-12.5f, 0f, 0f);
        pA.y = SampleActFloorY(2, pA) + 1.0f;
        Vector3 pB = StageOrigin + new Vector3(13.5f, 0f, 0f);
        pB.y = SampleActFloorY(2, pB) + 1.0f;
        _puppet.transform.position = pA;
        _puppet.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

        float runTotal = 7.2f;
        float t = 0f;
        while (t < runTotal)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float p = Mathf.Clamp01(t / runTotal);
            float easeOutTail = (p > 0.85f) ? 1f - Mathf.Pow((p - 0.85f) / 0.15f, 2f) * 0.25f : 1f;
            Vector3 horiz = Vector3.Lerp(pA, pB, Mathf.SmoothStep(0f, 1f, p * 0.96f));
            horiz.y = SampleActFloorY(2, horiz) + 1.0f;

            float jumpArc = 0f;
            bool airborne = false;
            float vertVel = 0f;
            float locoSpeed = (p > 0.86f) ? Mathf.Lerp(0.92f, 0.15f, (p - 0.86f) / 0.14f) : 0.94f * easeOutTail;

            // Jump 1: 다리 앞 평지 구간 (x ≈ -10.5 ~ -7.3), 중앙 FreedomBridge(x ≈ 0.6~5.4)는 두 발로 밟고 올라섬
            if (p > 0.16f && p < 0.29f)
            {
                float jp = (p - 0.16f) / 0.13f;
                jumpArc = Mathf.Sin(jp * Mathf.PI) * 1.05f;
                airborne = true;
                vertVel = Mathf.Lerp(8f, -8f, jp);
                _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Cheer);
            }
            else if (p > 0.71f && p < 0.84f)
            {
                float jp = (p - 0.71f) / 0.13f;
                jumpArc = Mathf.Sin(jp * Mathf.PI) * 1.10f;
                airborne = true;
                vertVel = Mathf.Lerp(8.5f, -8.5f, jp);
                _puppet.SetPose(HEndingHeroPuppet.EPoseMode.OpenArmsRun);
            }
            else if (p > 0.34f && p <= 0.86f)
            {
                _puppet.SetPose(HEndingHeroPuppet.EPoseMode.OpenArmsRun);
            }
            else
            {
                _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
            }

            _puppet.transform.position = horiz + Vector3.up * jumpArc;
            _puppet.SetLocomotion(!airborne, locoSpeed, vertVel);
            yield return null;
        }

        Vector3 pEnd = Vector3.Lerp(pA, pB, 0.96f);
        pEnd.y = SampleActFloorY(2, pEnd) + 1.0f;
        _puppet.transform.position = pEnd;
        _puppet.SetLocomotion(true, 0f, 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Stretch);
        Quaternion lookFront = Quaternion.LookRotation(new Vector3(0.4f, 0f, -1f).normalized, Vector3.up);
        float holdT = 0f;
        while (holdT < 1.2f)
        {
            holdT += Time.unscaledDeltaTime;
            _puppet.transform.rotation = Quaternion.Slerp(_puppet.transform.rotation, lookFront, Time.unscaledDeltaTime * 4f);
            yield return null;
        }
    }

    // --- 3막: 자유를 기뻐하던 찰나 발밑 차원 룬이 발동해 다음 맵으로 텔포 당하는 반전 ---
    private IEnumerator RoutineAct3_TeleportTrap()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();

        if (_act3PortalGroup != null) _act3PortalGroup.localScale = Vector3.zero;
        if (_act3PortalBeam != null) _act3PortalBeam.gameObject.SetActive(false);
        if (_act3PortalLight != null) _act3PortalLight.intensity = 0f;

        Vector3 centerPos = StageOrigin;
        centerPos.y = SampleActFloorY(3, centerPos) + 1.0f;
        _puppet.transform.position = centerPos;
        _puppet.transform.rotation = Quaternion.LookRotation(new Vector3(0.25f, 0f, -1f).normalized, Vector3.up);

        // 1) 처음 2.4초: 행복하게 손 흔들며 기쁨의 폴짝 도약
        _puppet.SetLocomotion(true, 0f, 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Wave);
        yield return new WaitForSecondsRealtime(1.1f);
        yield return SingleJumpArc(centerPos, 0.72f, 0.56f, HEndingHeroPuppet.EPoseMode.Cheer, actNumber: 3);
        _puppet.TriggerLandSquash(7.0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Cheer);
        yield return new WaitForSecondsRealtime(0.75f);

        // 2) 갑작스러운 이상 징후! 발밑에 보라·청록 룬 마법진이 열리고 당황함 (은은한 흔들림)
        HSoundMng.PlayEffectIfExists("etfx_shoot_mystic", 0.80f);
        TriggerStageShake(0.28f, 0.032f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Shocked);
        _puppet.SetLocomotion(true, 0f, 0f);

        float openTime = 0.42f;
        float ot = 0f;
        Vector3 stepBackEnd = centerPos + new Vector3(0f, 0f, -0.25f);
        stepBackEnd.y = SampleActFloorY(3, stepBackEnd) + 1.0f;
        while (ot < openTime)
        {
            ot += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(ot / openTime);
            float popScale = Mathf.Sin(p * Mathf.PI * 0.5f) * 1.12f;
            if (p > 0.75f) popScale = Mathf.Lerp(1.12f, 1.0f, (p - 0.75f) / 0.25f);
            if (_act3PortalGroup != null) _act3PortalGroup.localScale = Vector3.one * popScale;
            if (_act3PortalLight != null) _act3PortalLight.intensity = Mathf.Lerp(0f, 3.2f, p);
            _puppet.transform.position = Vector3.Lerp(centerPos, stepBackEnd, p);
            yield return null;
        }

        // 주위 마력 변화를 두리번거리며 웅성 (1.3s)
        float lookT = 0f;
        while (lookT < 1.35f)
        {
            lookT += Time.unscaledDeltaTime;
            float yaw = Mathf.Sin(lookT * 7.5f) * 42f;
            _puppet.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
            _camFocusPos = Vector3.Lerp(_camFocusPos, StageOrigin + new Vector3(0f, 1.15f, 0.2f), Time.unscaledDeltaTime * 3.5f);
            yield return null;
        }

        // 3) 폭주하는 포탈 소용돌이 속으로 공중에 빨려 올라가며 섬광과 함께 소실! (잔잔한 감쇠 진동)
        HSoundMng.PlayEffectIfExists("etfx_explosion_mystic", 0.85f);
        HSoundMng.PlayEffectIfExists("Intro_AbyssFall", 0.70f);
        TriggerStageShake(0.45f, 0.045f);
        if (_act3PortalBeam != null) _act3PortalBeam.gameObject.SetActive(true);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.PanicFlail);
        _puppet.SetLocomotion(false, 0.9f, 5f);
        RenderSettings.ambientLight = new Color(0.45f, 0.34f, 0.68f, 1f);
        RenderSettings.fogColor = new Color(0.32f, 0.20f, 0.56f, 1f);

        float pullDur = 1.95f;
        float pt = 0f;
        Vector3 pullStart = _puppet.transform.position;
        Vector3 pullApex = StageOrigin + new Vector3(0f, 3.8f, 0f);
        while (pt < pullDur)
        {
            float dt = Time.unscaledDeltaTime;
            pt += dt;
            float p = Mathf.Clamp01(pt / pullDur);
            float ease = p * p;

            _puppet.transform.position = Vector3.Lerp(pullStart, pullApex, ease);
            _puppet.transform.Rotate(0f, dt * Mathf.Lerp(260f, 920f, p), 0f, Space.World);
            float shrink = (p > 0.65f) ? Mathf.Lerp(1f, 0.06f, (p - 0.65f) / 0.35f) : 1f;
            _puppet.transform.localScale = Vector3.one * shrink;
            if (_act3PortalLight != null) _act3PortalLight.intensity = Mathf.Lerp(3.2f, 5.4f, p);
            _camOffset = Vector3.Lerp(new Vector3(-1.4f, 2.25f, -8.4f), new Vector3(0f, 2.3f, -6.8f), p);

            if (_teleportFlashImg != null && p > 0.68f)
            {
                float fp = (p - 0.68f) / 0.32f;
                Color fc = _teleportFlashImg.color;
                fc.a = Mathf.Lerp(0f, 0.94f, fp * fp);
                _teleportFlashImg.color = fc;
            }
            yield return null;
        }

        // 순간이동 완료: 캐릭터 소실 & 포탈 붕괴
        _puppet.gameObject.SetActive(false);
        if (_act3PortalBeam != null) _act3PortalBeam.gameObject.SetActive(false);
        if (_act3PortalGroup != null) _act3PortalGroup.localScale = Vector3.zero;
    }

    // --- 4막: 비대칭 심연 폐허 & 상향 계단 유적 불시착 → 주변 경계 → 결연한 경례 ---
    private IEnumerator RoutineAct4_UnknownDungeon()
    {
        if (_puppet == null) yield break;
        _puppet.ResetMotion();
        _puppet.gameObject.SetActive(true);
        _puppet.transform.localScale = Vector3.one;

        // 텔레포트 섬광에서 빠져나오며 어두운 던전 폐허 바닥으로 추락!
        if (_teleportFlashImg != null)
        {
            Color fc = _teleportFlashImg.color;
            fc.a = 0.94f;
            _teleportFlashImg.color = fc;
            _teleportFlashImg.DOFade(0f, 0.55f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        HSoundMng.PlayEffectIfExists("etfx_explosion_mystic02", 0.75f);

        float landFloorY = SampleActFloorY(4, StageOrigin);
        Vector3 dropTop = new Vector3(StageOrigin.x, landFloorY + 5.2f, StageOrigin.z);
        Vector3 landPos = new Vector3(StageOrigin.x, landFloorY + 1.0f, StageOrigin.z);
        _puppet.transform.position = dropTop;
        _puppet.transform.rotation = Quaternion.LookRotation(new Vector3(0.28f, 0f, 1f).normalized, Vector3.up);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.PanicFlail);
        _puppet.SetLocomotion(false, 0.8f, -8f);

        float dropDur = 0.58f;
        float dtSum = 0f;
        while (dtSum < dropDur)
        {
            dtSum += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(dtSum / dropDur);
            _puppet.transform.position = Vector3.Lerp(dropTop, landPos, p * p);
            yield return null;
        }

        // 쿵! 바닥 착지 충돌 연출 (은은한 충격 진동, 바닥 위 정확한 접지)
        _puppet.transform.position = landPos;
        _puppet.SetLocomotion(true, 0f, 0f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Shocked);
        _puppet.TriggerLandSquash(9.0f);
        HSoundMng.PlayEffectIfExists("Intro_CrashLand", 0.80f);
        HSoundMng.PlayEffectIfExists(SoundClipNames.PlayerLand, 0.70f);
        TriggerStageShake(0.32f, 0.055f);
        HVfxManager.SpawnParticleBurst(new Vector3(StageOrigin.x, landFloorY + 0.08f, StageOrigin.z),
            new Color(0.68f, 0.58f, 0.90f), new Color(0.35f, 0.30f, 0.45f), 20, 1.6f, 3.8f, 0.14f, 0.30f, 0.48f, false);

        // 2) 일어나 좌측 붕괴 성벽 & 우측 대각선 심연 계단 유적을 올려다보며 두리번
        yield return new WaitForSecondsRealtime(0.45f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);

        Quaternion lookLeft = Quaternion.LookRotation(new Vector3(-0.85f, 0f, 0.40f).normalized, Vector3.up);
        Quaternion lookRight = Quaternion.LookRotation(new Vector3(0.82f, 0f, 0.35f).normalized, Vector3.up);
        Quaternion lookStairs = Quaternion.LookRotation(new Vector3(0.32f, 0f, 1f).normalized, Vector3.up);

        yield return RotatePuppetOver(lookLeft, 0.55f);
        yield return RotatePuppetOver(lookRight, 0.65f);
        yield return RotatePuppetOver(lookStairs, 0.55f);
        yield return new WaitForSecondsRealtime(0.35f);

        // 3) 지휘관(좌전방 카메라) 쪽으로 돌아서서 결의의 경례 → 서서히 줌아웃하며 심연 계단 전경 비춤
        Quaternion faceCommander = Quaternion.LookRotation(new Vector3(-0.42f, 0f, -1f).normalized, Vector3.up);
        yield return RotatePuppetOver(faceCommander, 0.65f);
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Salute);

        float zoomDur = 3.2f;
        float zt = 0f;
        Vector3 zoomStartOffset = new Vector3(-3.4f, 1.75f, -6.2f);
        Vector3 zoomEndOffset = new Vector3(-4.4f, 2.45f, -8.8f);
        while (zt < zoomDur)
        {
            zt += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(zt / zoomDur);
            _camOffset = Vector3.Lerp(zoomStartOffset, zoomEndOffset, Mathf.SmoothStep(0f, 1f, p));
            _camFocusPos = Vector3.Lerp(StageOrigin + new Vector3(0.6f, 0.92f, 1.8f), StageOrigin + new Vector3(0.8f, 1.20f, 2.8f), p);
            if (_act4PortalLight != null)
                _act4PortalLight.intensity = Mathf.Lerp(1.4f, 0.35f, p);
            yield return null;
        }
        _puppet.SetPose(HEndingHeroPuppet.EPoseMode.Normal);
    }

    private IEnumerator RotatePuppetOver(Quaternion targetRot, float duration)
        => HCutsceneStageHelper.RotatePuppetOver(_puppet, targetRot, duration);

    private IEnumerator SingleJumpArc(Vector3 basePos, float height, float duration, HEndingHeroPuppet.EPoseMode pose, int actNumber = 0)
    {
        var cols = (actNumber >= 1 && actNumber <= _actWalkableColliders.Length) ? _actWalkableColliders[actNumber - 1] : null;
        yield return HCutsceneStageHelper.SingleJumpArc(_puppet, cols, StageOrigin, basePos, height, duration, pose);
    }

    private IEnumerator WalkBetween(Vector3 from, Vector3 to, float duration, float speedRatio, HEndingHeroPuppet.EPoseMode pose, int actNumber = 0)
    {
        var cols = (actNumber >= 1 && actNumber <= _actWalkableColliders.Length) ? _actWalkableColliders[actNumber - 1] : null;
        yield return HCutsceneStageHelper.WalkBetween(_puppet, cols, StageOrigin, from, to, duration, speedRatio, pose);
    }

    private string FormatText(string raw) => HCutsceneStageHelper.FormatPlayerTag(raw);

    private IEnumerator TypewriterRoutine(string fullText)
    {
        if (_subtitleText == null) yield break;
        _isTyping = true;
        _subtitleText.text = fullText;
        _subtitleText.maxVisibleCharacters = 0;
        _subtitleText.ForceMeshUpdate();

        int totalChars = _subtitleText.textInfo != null ? _subtitleText.textInfo.characterCount : fullText.Length;
        for (int i = 1; i <= totalChars; i++)
        {
            if (_subtitleText == null) yield break;
            _subtitleText.maxVisibleCharacters = i;
            yield return new WaitForSecondsRealtime(0.02f);
        }

        if (_subtitleText != null) _subtitleText.maxVisibleCharacters = int.MaxValue;
        _isTyping = false;
    }

    private void UpdatePageDots(int currentIndex)
    {
        if (_pageDotsText == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < Slides.Length; i++)
        {
            sb.Append(i == currentIndex ? "<color=#FBBF24>●</color> " : "<color=#635342>○</color> ");
        }
        sb.Append($"  <color=#C4B093>[{currentIndex + 1} / {Slides.Length}]</color>");
        _pageDotsText.text = sb.ToString();
    }

    private void OnNextButtonClicked()
    {
        if (!_isPlaying || _isInResults) return;
        HSoundMng.PlayButtonClick();

        if (_isTyping)
        {
            if (_typewriterRoutine != null) StopCoroutine(_typewriterRoutine);
            if (_subtitleText != null) _subtitleText.maxVisibleCharacters = int.MaxValue;
            _isTyping = false;
            return;
        }

        if (_canAdvanceManually)
            _nextSlideRequested = true;
    }

    private void OnSkipClicked()
    {
        if (!_isPlaying || _isInResults) return;
        HSoundMng.PlayButtonClick();
        CompleteCutsceneActs();
    }

    private void CompleteCutsceneActs()
    {
        if (!_isPlaying || _isInResults) return;
        StopRunningRoutines();
        ShowEndingCurtainCall();
    }

    // =========================================================================
    // 4. 엔딩 암전 커튼콜 (TraitFall + 총 시간 카지노 룰렛 + 다음 챕터 예고 -> 클릭 시 타이틀)
    // =========================================================================

    private struct RouletteDrum
    {
        public RectTransform stripRect;
        public RectTransform frameRect;
        public Image frameOutlineImg;
        public int targetDigit;
        public float rowHeight;
        public float lockDelay;
        public bool locked;
    }

    private readonly List<RouletteDrum> _rouletteDrums = new List<RouletteDrum>();
    private Transform _curtainTitleTransform;
    private CanvasGroup _curtainHintGroup;

    private void ShowEndingCurtainCall()
    {
        _isInResults = true;
        _curtainInteractive = false;
        _rouletteCompleted = false;
        _curtainTransitioningOut = false;
        _rouletteDrums.Clear();

        if (_episodeBannerText != null && _episodeBannerText.transform.parent != null)
            _episodeBannerText.transform.parent.gameObject.SetActive(false);
        if (_skipButton != null)
            _skipButton.gameObject.SetActive(false);
        if (_bottomNarrationBar != null)
            _bottomNarrationBar.gameObject.SetActive(false);

        // 1) 전체 화면 암전 배경 + 어디를 눌러도 진행되는 클릭 버튼 (노치 영역까지 빈틈없이 채움)
        var curtainObj = new GameObject("EndingCurtainOverlay", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HRenewFullScreenRect));
        curtainObj.transform.SetParent(_modalRoot.transform, false);
        var cRect = curtainObj.GetComponent<RectTransform>();
        cRect.anchorMin = Vector2.zero;
        cRect.anchorMax = Vector2.one;
        cRect.offsetMin = Vector2.zero;
        cRect.offsetMax = Vector2.zero;

        var cImg = curtainObj.GetComponent<Image>();
        cImg.color = new Color(0.015f, 0.012f, 0.028f, 0f);
        cImg.raycastTarget = true;
        // Linear/URP 감마 보정 상 alpha < 1.0 이면 뒤쪽 벽돌이 밝게 비치므로 완전 불투명(1.0f)으로 암전
        cImg.DOFade(1.0f, 0.95f).SetEase(Ease.InOutQuad).SetUpdate(true);

        var cBtn = curtainObj.GetComponent<Button>();
        cBtn.transition = Selectable.Transition.None;
        cBtn.onClick.AddListener(OnCurtainClicked);

        // 2) SafeArea 내 콘텐츠 컨테이너 (암전 뒤 서서히 페이드 인)
        var safeContent = new GameObject("CurtainContent", typeof(RectTransform), typeof(CanvasGroup));
        safeContent.transform.SetParent(curtainObj.transform, false);
        var scRect = safeContent.GetComponent<RectTransform>();
        scRect.anchorMin = Vector2.zero;
        scRect.anchorMax = Vector2.one;
        scRect.offsetMin = Vector2.zero;
        scRect.offsetMax = Vector2.zero;
        var scCg = safeContent.GetComponent<CanvasGroup>();
        scCg.alpha = 0f;
        scCg.DOFade(1f, 0.75f).SetDelay(0.32f).SetEase(Ease.OutQuad).SetUpdate(true);

        // 3) 중앙 TraitFall 타이틀 로고
        var titleObj = new GameObject("CurtainTraitFallTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(safeContent.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0.68f);
        tRect.anchorMax = new Vector2(0.5f, 0.68f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.sizeDelta = new Vector2(1200f, 160f);

        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        if (headerFont != null) tTmp.font = headerFont;
        else if (koreanFont != null) tTmp.font = koreanFont;
        tTmp.text = "TraitFall";
        tTmp.fontSize = 144f;
        tTmp.fontStyle = FontStyles.Bold;
        tTmp.characterSpacing = 3f;
        tTmp.alignment = TextAlignmentOptions.Center;
        tTmp.color = new Color(0.99f, 0.90f, 0.66f, 1f);
        tTmp.raycastTarget = false;

        var titleOutline = titleObj.AddComponent<Outline>();
        titleOutline.effectColor = new Color(0.22f, 0.13f, 0.04f, 0.90f);
        titleOutline.effectDistance = new Vector2(3f, -3f);

        _curtainTitleTransform = titleObj.transform;
        titleObj.transform.localScale = Vector3.one * 0.90f;
        titleObj.transform.DOScale(1.0f, 1.0f).SetDelay(0.32f).SetEase(Ease.OutCubic).SetUpdate(true)
            .OnComplete(() =>
            {
                if (titleObj != null)
                    titleObj.transform.DOScale(1.025f, 2.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            });

        // 황금 구분선
        var divObj = new GameObject("CurtainDivider", typeof(RectTransform), typeof(Image));
        divObj.transform.SetParent(safeContent.transform, false);
        var dRect = divObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0.5f, 0.565f);
        dRect.anchorMax = new Vector2(0.5f, 0.565f);
        dRect.pivot = new Vector2(0.5f, 0.5f);
        dRect.sizeDelta = new Vector2(440f, 3f);
        var dImg = divObj.GetComponent<Image>();
        dImg.color = new Color(0.90f, 0.72f, 0.36f, 0.65f);
        dImg.raycastTarget = false;

        // 4) 총 클리어 시간 카지노 슬롯 룰렛 보드
        float totalSeconds = ResolveTotalClearSeconds();
        BuildTotalTimeRouletteBoard(safeContent.transform, totalSeconds);

        // 5) 하단 '다음 챕터에서 계속...' 문구 & 클릭 유도 안내
        var nextChapObj = new GameObject("NextChapterText", typeof(RectTransform), typeof(TextMeshProUGUI));
        nextChapObj.transform.SetParent(safeContent.transform, false);
        var ncRect = nextChapObj.GetComponent<RectTransform>();
        ncRect.anchorMin = new Vector2(0.5f, 0.145f);
        ncRect.anchorMax = new Vector2(0.5f, 0.145f);
        ncRect.pivot = new Vector2(0.5f, 0.5f);
        ncRect.sizeDelta = new Vector2(1000f, 60f);

        var ncTmp = nextChapObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ncTmp.font = koreanFont;
        ncTmp.text = "다음 챕터에서 계속...";
        ncTmp.fontSize = 34f;
        ncTmp.fontStyle = FontStyles.Bold;
        ncTmp.characterSpacing = 4f;
        ncTmp.alignment = TextAlignmentOptions.Center;
        ncTmp.color = new Color(0.96f, 0.91f, 0.80f, 1f);
        ncTmp.raycastTarget = false;

        var hintObj = new GameObject("CurtainClickHint", typeof(RectTransform), typeof(CanvasGroup), typeof(TextMeshProUGUI));
        hintObj.transform.SetParent(safeContent.transform, false);
        var hRect = hintObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.075f);
        hRect.anchorMax = new Vector2(0.5f, 0.075f);
        hRect.pivot = new Vector2(0.5f, 0.5f);
        hRect.sizeDelta = new Vector2(900f, 40f);
        _curtainHintGroup = hintObj.GetComponent<CanvasGroup>();
        _curtainHintGroup.alpha = 0f;

        var hTmp = hintObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) hTmp.font = koreanFont;
        hTmp.text = "화면을 클릭하면 타이틀로 이동합니다";
        hTmp.fontSize = 20f;
        hTmp.alignment = TextAlignmentOptions.Center;
        hTmp.color = new Color(0.76f, 0.67f, 0.52f, 1f);
        hTmp.raycastTarget = false;

        _curtainRoutine = StartCoroutine(CurtainRouletteRoutine());
    }

    private float ResolveTotalClearSeconds()
    {
        float sumStages = 0f;
        int countedStages = 0;
        for (int st = 1; st <= 5; st++)
        {
            var rec = HStageRecordStore.Get(st);
            if (rec != null && rec.clearCount > 0 && rec.bestTime > 0f)
            {
                sumStages += rec.bestTime;
                countedStages++;
            }
        }

        float rankingTotal = 0f;
        int rankingCount = 0;
        try
        {
            var overall = HClearRecordBoard.GetOverallRanking();
            if (overall != null && overall.mine != null && overall.mine.item != null)
            {
                rankingTotal = overall.mine.item.totalTime;
                rankingCount = overall.mine.item.clearedCount;
            }
        }
        catch (Exception) { }

        if (rankingCount >= countedStages && rankingTotal > 0f)
            return rankingTotal;
        if (sumStages > 0f)
            return sumStages;
        if (_clearResult.clearTime > 0f)
            return _clearResult.clearTime;
        return 0f;
    }

    private void BuildTotalTimeRouletteBoard(Transform parent, float totalSeconds)
    {
        totalSeconds = Mathf.Max(0f, totalSeconds);
        int totalCentis = Mathf.RoundToInt(totalSeconds * 100f);
        int centis = totalCentis % 100;
        int totalWholeSec = totalCentis / 100;
        int secs = totalWholeSec % 60;
        int mins = totalWholeSec / 60;

        bool threeDigitMin = mins >= 100;
        int[] digits = threeDigitMin
            ? new[] { (mins / 100) % 10, (mins / 10) % 10, mins % 10, secs / 10, secs % 10, centis / 10, centis % 10 }
            : new[] { (mins / 10) % 10, mins % 10, secs / 10, secs % 10, centis / 10, centis % 10 };

        float boardW = threeDigitMin ? 640f : 560f;
        var boardObj = new GameObject("TotalTimeRouletteBoard", typeof(RectTransform), typeof(Image));
        boardObj.transform.SetParent(parent, false);
        var bRect = boardObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0.37f);
        bRect.anchorMax = new Vector2(0.5f, 0.37f);
        bRect.pivot = new Vector2(0.5f, 0.5f);
        bRect.sizeDelta = new Vector2(boardW, 162f);
        HDungeonUITheme.StylePanel(boardObj.GetComponent<Image>(), 1.0f);

        var capObj = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
        capObj.transform.SetParent(boardObj.transform, false);
        var cpRect = capObj.GetComponent<RectTransform>();
        cpRect.anchorMin = new Vector2(0.5f, 1f);
        cpRect.anchorMax = new Vector2(0.5f, 1f);
        cpRect.pivot = new Vector2(0.5f, 1f);
        cpRect.anchoredPosition = new Vector2(0f, -14f);
        cpRect.sizeDelta = new Vector2(boardW - 40f, 34f);
        var cpTmp = capObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) cpTmp.font = koreanFont;
        cpTmp.text = "<b><color=#FDE68A>총 클리어 시간</color></b>  <color=#9E8B70><size=16>TOTAL RECORD</size></color>";
        cpTmp.fontSize = 21f;
        cpTmp.alignment = TextAlignmentOptions.Center;
        cpTmp.raycastTarget = false;

        var rowObj = new GameObject("SlotReelRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowObj.transform.SetParent(boardObj.transform, false);
        var rRect = rowObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 0f);
        rRect.anchorMax = new Vector2(0.5f, 0f);
        rRect.pivot = new Vector2(0.5f, 0f);
        rRect.anchoredPosition = new Vector2(0f, 22f);
        rRect.sizeDelta = new Vector2(boardW - 36f, 82f);

        var layout = rowObj.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        int minDigits = threeDigitMin ? 3 : 2;
        for (int i = 0; i < digits.Length; i++)
        {
            if (i == minDigits)
                CreateRouletteSeparator(rowObj.transform, ":");
            else if (i == minDigits + 2)
                CreateRouletteSeparator(rowObj.transform, ".");

            float lockTime = 1.25f + i * 0.30f;
            _rouletteDrums.Add(CreateSlotDigitDrum(rowObj.transform, digits[i], lockTime));
        }
    }

    private RouletteDrum CreateSlotDigitDrum(Transform parent, int targetDigit, float lockDelay)
    {
        const float cellW = 58f;
        const float cellH = 78f;

        var cellObj = new GameObject("SlotDrum", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(LayoutElement));
        cellObj.transform.SetParent(parent, false);
        var cRect = cellObj.GetComponent<RectTransform>();
        cRect.sizeDelta = new Vector2(cellW, cellH);

        var le = cellObj.GetComponent<LayoutElement>();
        le.minWidth = cellW;
        le.preferredWidth = cellW;
        le.minHeight = cellH;
        le.preferredHeight = cellH;

        var cellImg = cellObj.GetComponent<Image>();
        cellImg.color = new Color(0.055f, 0.042f, 0.092f, 0.98f);
        cellImg.raycastTarget = false;

        // 카지노 슬롯 금장 외곽 테두리
        var rimOutline = cellObj.AddComponent<Outline>();
        rimOutline.effectColor = new Color(0.66f, 0.50f, 0.24f, 0.85f);
        rimOutline.effectDistance = new Vector2(2f, -2f);

        // 릴 회전 시 반짝이는 금빛 하이라이트 오버레이
        var borderObj = new GameObject("GoldTrim", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(cellObj.transform, false);
        var bRect = borderObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        var bImg = borderObj.GetComponent<Image>();
        bImg.color = new Color(0.95f, 0.78f, 0.30f, 0.0f);
        bImg.raycastTarget = false;

        // 세로 회전 스트립: 0과 9 경계 오버슈트에도 끊김이 없도록 [9, 0..9, 0] 총 12칸 정밀 배치
        var stripObj = new GameObject("DigitStrip", typeof(RectTransform));
        stripObj.transform.SetParent(cellObj.transform, false);
        var sRect = stripObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0.5f, 0.5f);
        sRect.anchorMax = new Vector2(0.5f, 0.5f);
        sRect.pivot = new Vector2(0.5f, 0.5f);
        sRect.sizeDelta = new Vector2(cellW, cellH);
        sRect.anchoredPosition = Vector2.zero;

        TMP_FontAsset digitFont = headerFont != null ? headerFont : koreanFont;
        for (int row = -1; row <= 10; row++)
        {
            int val = (row + 10) % 10;
            var dObj = new GameObject($"D_{row}", typeof(RectTransform), typeof(TextMeshProUGUI));
            dObj.transform.SetParent(stripObj.transform, false);
            var dr = dObj.GetComponent<RectTransform>();
            dr.anchorMin = new Vector2(0.5f, 0.5f);
            dr.anchorMax = new Vector2(0.5f, 0.5f);
            dr.pivot = new Vector2(0.5f, 0.5f);
            dr.sizeDelta = new Vector2(cellW, cellH);
            // row 증가 방향이 아래(-Y)이므로 strip을 +row*cellH 위로 올리면 해당 숫자가 중앙에 위치
            dr.anchoredPosition = new Vector2(0f, -row * cellH);

            var tmp = dObj.GetComponent<TextMeshProUGUI>();
            if (digitFont != null) tmp.font = digitFont;
            tmp.text = val.ToString();
            tmp.fontSize = 48f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.94f, 0.76f, 1f);
            tmp.raycastTarget = false;
        }

        // 원통형 슬롯 드럼 입체감을 위한 상/하단 암영 띠
        CreateDrumVignetteBand(cellObj.transform, "TopShade", true);
        CreateDrumVignetteBand(cellObj.transform, "BottomShade", false);

        return new RouletteDrum
        {
            stripRect = sRect,
            frameRect = cRect,
            frameOutlineImg = bImg,
            targetDigit = Mathf.Clamp(targetDigit, 0, 9),
            rowHeight = cellH,
            lockDelay = lockDelay,
            locked = false
        };
    }

    private static void CreateDrumVignetteBand(Transform parent, string name, bool isTop)
    {
        var band = new GameObject(name, typeof(RectTransform), typeof(Image));
        band.transform.SetParent(parent, false);
        var br = band.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0f, isTop ? 1f : 0f);
        br.anchorMax = new Vector2(1f, isTop ? 1f : 0f);
        br.pivot = new Vector2(0.5f, isTop ? 1f : 0f);
        br.anchoredPosition = Vector2.zero;
        br.sizeDelta = new Vector2(0f, 14f);
        var bi = band.GetComponent<Image>();
        bi.color = new Color(0.01f, 0.01f, 0.02f, 0.58f);
        bi.raycastTarget = false;
    }

    private void CreateRouletteSeparator(Transform parent, string symbol)
    {
        var sepObj = new GameObject($"Sep_{symbol}", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        sepObj.transform.SetParent(parent, false);
        sepObj.GetComponent<RectTransform>().sizeDelta = new Vector2(20f, 78f);
        var le = sepObj.GetComponent<LayoutElement>();
        le.minWidth = 20f;
        le.preferredWidth = 20f;
        le.minHeight = 78f;
        le.preferredHeight = 78f;

        var tmp = sepObj.GetComponent<TextMeshProUGUI>();
        if (headerFont != null) tmp.font = headerFont;
        else if (koreanFont != null) tmp.font = koreanFont;
        tmp.text = symbol;
        tmp.fontSize = 46f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = HDungeonUITheme.Gold;
        tmp.raycastTarget = false;
    }

    private IEnumerator CurtainRouletteRoutine()
    {
        float elapsed = 0f;
        float lastTickSound = -1f;
        int totalDrums = _rouletteDrums.Count;
        float maxEnd = totalDrums > 0 ? _rouletteDrums[totalDrums - 1].lockDelay : 2.0f;

        // 각 릴이 멈추기 전까지 총 회전할 칸 수 (10의 배수 + 목표 숫자)
        int[] endRows = new int[totalDrums];
        for (int i = 0; i < totalDrums; i++)
            endRows[i] = (2 + i) * 10 + _rouletteDrums[i].targetDigit;

        while (true)
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.1f) dt = 0.016f;
            elapsed += dt;

            if (elapsed >= 0.45f)
                _curtainInteractive = true;

            bool anySpinning = false;
            for (int i = 0; i < totalDrums; i++)
            {
                var d = _rouletteDrums[i];
                if (d.locked) continue;

                float spinStart = 0.35f;
                if (elapsed < spinStart)
                {
                    anySpinning = true;
                    continue;
                }

                float span = Mathf.Max(0.4f, d.lockDelay - spinStart);
                float p = Mathf.Clamp01((elapsed - spinStart) / span);

                // 앞부분 빠르게 등속 회전 후 마지막 32% 구간에서 감속 + 미세 탄성(오버슈트 후 착지)
                float ease;
                if (p < 0.68f)
                {
                    ease = p * 1.15f;
                }
                else
                {
                    float tail = (p - 0.68f) / 0.32f;
                    float baseVal = 0.68f * 1.15f;
                    // Smooth OutBack settle from 0.782 -> 1.000
                    float c1 = 1.65f;
                    float t1 = tail - 1f;
                    float back = 1f + (c1 + 1f) * t1 * t1 * t1 + c1 * t1 * t1;
                    ease = Mathf.Lerp(baseVal, 1.0f, back);
                }

                float rowVal = endRows[i] * ease;
                // [9, 0..9, 0] 범위 내 끊김 없는 모듈러 래핑 (마지막 1칸 도달 직전엔 목표 숫자 기준 오버슈트 허용)
                float wrapped = (endRows[i] - rowVal < 1.2f)
                    ? d.targetDigit + (rowVal - endRows[i])
                    : Mathf.Repeat(rowVal, 10f);

                if (d.stripRect != null)
                    d.stripRect.anchoredPosition = new Vector2(0f, wrapped * d.rowHeight);

                if (p >= 1f)
                {
                    LockSingleDrum(i);
                }
                else
                {
                    anySpinning = true;
                }
            }

            if (anySpinning && elapsed >= 0.40f && elapsed - lastTickSound >= 0.085f)
            {
                lastTickSound = elapsed;
                HSoundMng.PlayEffectIfExists(SoundClipNames.ButtonClick, 0.22f);
            }

            if (!anySpinning && elapsed >= maxEnd + 0.05f)
                break;

            yield return null;
        }

        CompleteRoulettePresentation();
    }

    private void LockSingleDrum(int index)
    {
        if (index < 0 || index >= _rouletteDrums.Count) return;
        var d = _rouletteDrums[index];
        d.locked = true;
        _rouletteDrums[index] = d;

        if (d.stripRect != null)
            d.stripRect.anchoredPosition = new Vector2(0f, d.targetDigit * d.rowHeight);
        if (d.frameRect != null)
        {
            d.frameRect.DOKill();
            d.frameRect.localScale = Vector3.one;
            d.frameRect.DOPunchScale(Vector3.one * 0.14f, 0.26f, 6, 0.5f).SetUpdate(true);
        }
        if (d.frameOutlineImg != null)
        {
            d.frameOutlineImg.DOKill();
            d.frameOutlineImg.color = new Color(0.98f, 0.80f, 0.28f, 0.42f);
            d.frameOutlineImg.DOFade(0.06f, 0.45f).SetUpdate(true);
        }
        HSoundMng.PlayEffectIfExists(SoundClipNames.ButtonClick, 0.52f);
    }

    private void CompleteRoulettePresentation()
    {
        for (int i = 0; i < _rouletteDrums.Count; i++)
        {
            if (!_rouletteDrums[i].locked)
                LockSingleDrum(i);
        }

        _curtainInteractive = true;
        _rouletteCompleted = true;

        if (_curtainHintGroup != null)
        {
            _curtainHintGroup.DOKill();
            _curtainHintGroup.alpha = 0f;
            _curtainHintGroup.DOFade(0.95f, 0.45f).SetUpdate(true).OnComplete(() =>
            {
                if (_curtainHintGroup != null)
                    _curtainHintGroup.DOFade(0.35f, 1.1f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            });
        }
    }

    private void OnCurtainClicked()
    {
        if (!_isInResults || !_curtainInteractive || _curtainTransitioningOut) return;

        // 룰렛 회전 도중 클릭하면 즉시 최종 기록 확정, 그다음 클릭 시 타이틀로 이동
        if (!_rouletteCompleted)
        {
            if (_curtainRoutine != null)
            {
                StopCoroutine(_curtainRoutine);
                _curtainRoutine = null;
            }
            CompleteRoulettePresentation();
            return;
        }

        _curtainTransitioningOut = true;
        HSoundMng.PlayButtonClick();

        Action onTitle = _onTitle;
        Action onReplayComplete = _onReplayComplete;
        bool wasReplay = _isReplayMode;

        if (_canvasGroup != null)
        {
            _canvasGroup.DOKill();
            _canvasGroup.DOFade(0f, 0.35f).SetUpdate(true).OnComplete(() => FinishCurtainReturnToTitle(wasReplay, onTitle, onReplayComplete));
        }
        else
        {
            FinishCurtainReturnToTitle(wasReplay, onTitle, onReplayComplete);
        }
    }

    private void FinishCurtainReturnToTitle(bool wasReplay, Action onTitle, Action onReplayComplete)
    {
        CloseEnding();
        if (!wasReplay && onTitle != null)
        {
            onTitle.Invoke();
            return;
        }
        if (onReplayComplete != null)
        {
            onReplayComplete.Invoke();
            return;
        }
        if (HDungeonStageSelectHUD.Instance != null)
            HDungeonStageSelectHUD.Instance.ShowTitle();
    }

    private void CloseEnding()
    {
        _isPlaying = false;
        _isInResults = false;
        StopRunningRoutines();
        CleanupResources();

        if (_hasSavedTimeScale)
        {
            Time.timeScale = _savedTimeScale;
            _hasSavedTimeScale = false;
        }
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

        if (_curtainTitleTransform != null)
        {
            _curtainTitleTransform.DOKill();
            _curtainTitleTransform = null;
        }
        if (_curtainHintGroup != null)
            _curtainHintGroup.DOKill();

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
            // Destroy는 프레임 말 지연 파괴이므로 즉시 비활성화해 같은 프레임 재생 시 잔영 겹침 방지
            _stageRoot.SetActive(false);
            Destroy(_stageRoot);
            _stageRoot = null;
        }
        if (_crystalSpireMesh != null)
        {
            Destroy(_crystalSpireMesh);
            _crystalSpireMesh = null;
        }
        if (_renderTexture != null)
        {
            _renderTexture.Release();
            Destroy(_renderTexture);
            _renderTexture = null;
        }
        for (int i = 0; i < _allocatedMaterials.Count; i++)
        {
            if (_allocatedMaterials[i] != null)
                Destroy(_allocatedMaterials[i]);
        }
        _allocatedMaterials.Clear();
        _rouletteDrums.Clear();
        _curtainHintGroup = null;
        _teleportFlashImg = null;
        _cameraSkybox = null;
        _act1DoorMain = null;
        _matCrystalGlow = null;
        _act3PortalGroup = null;
        _act3PortalBeam = null;
        _act3RuneOuter = null;
        _act3RuneInner = null;
        _act3PortalLight = null;
        _act4PortalRemnant = null;
        _act4PortalLight = null;
        _clouds.Clear();
        _act3Crystals.Clear();
        _floatingMotes.Clear();
        for (int i = 0; i < _actWalkableColliders.Length; i++)
            _actWalkableColliders[i].Clear();
        _stageCamera = null;
        _stageRawImage = null;
        _puppet = null;
    }
}

/// <summary>
/// 인트로/엔딩 3D 컷신이 공용으로 사용하는 무대 에셋 스폰·바닥 접지 레이캐스트·RenderTexture·5_Renew 자막 바 UI 유틸리티.
/// </summary>
internal static class HCutsceneStageHelper
{
    public struct CutsceneUIShell
    {
        public Canvas canvas;
        public GameObject modalRoot;
        public CanvasGroup canvasGroup;
        public RawImage stageRawImage;
        public Image teleportFlashImg;
        public TextMeshProUGUI episodeBannerText;
        public Button skipButton;
        public RectTransform bottomNarrationBar;
        public Image portraitImg;
        public TextMeshProUGUI speakerTagText;
        public TextMeshProUGUI pageDotsText;
        public TextMeshProUGUI subtitleText;
        public Button nextButton;
        public TextMeshProUGUI nextBtnText;
    }

    public static void MuteSceneDirectionalLights(Transform stageRoot, List<Light> mutedList)
    {
        mutedList.Clear();
        var sceneLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneLights.Length; i++)
        {
            var sl = sceneLights[i];
            if (sl != null && sl.enabled && sl.type == LightType.Directional && (stageRoot == null || !sl.transform.IsChildOf(stageRoot)))
            {
                sl.enabled = false;
                mutedList.Add(sl);
            }
        }
    }

    public static void RestoreSceneDirectionalLights(List<Light> mutedList)
    {
        for (int i = 0; i < mutedList.Count; i++)
        {
            var sl = mutedList[i];
            if (sl != null) sl.enabled = true;
        }
        mutedList.Clear();
    }

    public static HEndingHeroPuppet CreateHeroPuppet(Transform parent)
    {
        var puppetObj = new GameObject("CutsceneHeroPuppet");
        puppetObj.transform.SetParent(parent, false);
        GameObject chSource = FindCharacterModelSource();
        if (chSource != null)
        {
            var chClone = UnityEngine.Object.Instantiate(chSource, puppetObj.transform);
            chClone.name = "ch";
            chClone.SetActive(true);
        }
        else
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.name = "ch";
            fallback.transform.SetParent(puppetObj.transform, false);
            var col = fallback.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            var mr = fallback.GetComponent<MeshRenderer>();
            if (mr != null)
                mr.sharedMaterial = CreateColorMaterial(ResolveSafeLitShader(), new Color(0.55f, 0.58f, 0.68f, 1f));
        }

        var puppet = puppetObj.AddComponent<HEndingHeroPuppet>();
        puppet.Initialize();
        return puppet;
    }

    public static GameObject FindCharacterModelSource()
    {
        var resCh = Resources.Load<GameObject>("Characters/ch");
        if (resCh != null) return resCh;
        if (HPlatformerPlayer.I != null)
        {
            var chTr = HPlatformerPlayer.I.transform.Find("ch");
            if (chTr != null) return chTr.gameObject;
        }
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Jong/ch.fbx");
#else
        return null;
#endif
    }

    public static Shader ResolveSafeLitShader()
    {
        var brick = Resources.Load<Material>("Materials/M_DungeonBrickPlatform");
        if (brick != null && brick.shader != null) return brick.shader;
        return Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
    }

    public static Shader ResolveSafeUnlitShader()
    {
        var portal = Resources.Load<Material>("EndingAssets/Materials/M_Ending_PortalGlow");
        if (portal != null && portal.shader != null) return portal.shader;
        return Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
    }

    public static Material CreateColorMaterial(Shader shader, Color color, Color? emission = null, List<Material> tracker = null)
    {
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", color);
        if (mat.HasProperty("_ShadowColor"))
        {
            Color sh = Color.Lerp(color * 0.60f, new Color(0.24f, 0.24f, 0.38f, 1f), 0.32f);
            sh.a = 1f;
            mat.SetColor("_ShadowColor", sh);
        }
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.05f, 0.05f, 0.08f, 1f));
        if (mat.HasProperty("_AmbientStrength")) mat.SetFloat("_AmbientStrength", 0.38f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
        if (emission.HasValue && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        tracker?.Add(mat);
        return mat;
    }

    public static GameObject CreateDecorPrimitive(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, Vector3? euler = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.layer = 0;
        var col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    public static Light CreateDirectionalLight(Transform parent, string name, Vector3 euler, Color col, float intensity)
    {
        var obj = new GameObject(name, typeof(Light));
        obj.transform.SetParent(parent, false);
        obj.transform.localRotation = Quaternion.Euler(euler);
        var l = obj.GetComponent<Light>();
        l.type = LightType.Directional;
        l.color = col;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    public static RenderTexture CreateStageRenderTexture(out int rtWidth, out int rtHeight, string rtName)
    {
        RenderTextureFormat fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)
            ? RenderTextureFormat.ARGB32
            : RenderTextureFormat.Default;

        float screenW = Mathf.Max(1f, Screen.width);
        float screenH = Mathf.Max(1f, Screen.height);
        float targetAspect = Mathf.Clamp(screenW / screenH, 0.5f, 3.0f);

        int h = Application.isMobilePlatform ? 900 : 1080;
        int w = Mathf.Clamp(Mathf.RoundToInt(h * targetAspect), 640, 3840);
        rtWidth = w;
        rtHeight = h;

        foreach (int depth in new[] { 24, 16 })
        {
            var rt = new RenderTexture(w, h, depth, fmt);
            rt.name = rtName;
            rt.antiAliasing = 1;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            rt.filterMode = FilterMode.Bilinear;
            if (rt.Create()) return rt;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
        }

        rtWidth = 1280;
        rtHeight = 720;
        var fallback = new RenderTexture(rtWidth, rtHeight, 16);
        fallback.antiAliasing = 1;
        fallback.Create();
        return fallback;
    }

    public static void SyncRenderTextureToScreenAspect(
        Camera stageCamera,
        RawImage stageRawImage,
        ref RenderTexture renderTexture,
        ref int rtWidth,
        ref int rtHeight,
        string rtName)
    {
        if (stageCamera == null || stageRawImage == null || renderTexture == null) return;
        float screenW = Mathf.Max(1f, Screen.width);
        float screenH = Mathf.Max(1f, Screen.height);
        float screenAspect = Mathf.Clamp(screenW / screenH, 0.5f, 3.0f);
        float currentRtAspect = rtHeight > 0 ? (float)rtWidth / rtHeight : 16f / 9f;
        if (Mathf.Abs(screenAspect - currentRtAspect) <= 0.025f) return;

        var oldRt = renderTexture;
        renderTexture = CreateStageRenderTexture(out rtWidth, out rtHeight, rtName);
        stageCamera.targetTexture = renderTexture;
        stageCamera.aspect = rtHeight > 0 ? (float)rtWidth / rtHeight : screenAspect;
        stageRawImage.texture = renderTexture;

        if (oldRt != null)
        {
            oldRt.Release();
            UnityEngine.Object.Destroy(oldRt);
        }
    }

    public static GameObject SpawnStageAsset(
        string resourcePath,
        Transform parent,
        string objName,
        Vector3 localPos,
        Vector3 localScale,
        Vector3? euler = null,
        Material overrideMat = null,
        List<Collider> walkableList = null)
    {
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) return null;

        var go = UnityEngine.Object.Instantiate(prefab, parent, false);
        go.name = objName;
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);

        foreach (var tr in go.GetComponentsInChildren<Transform>(true))
        {
            tr.gameObject.layer = 0;
            tr.gameObject.isStatic = false;
        }
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.Destroy(col);
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (overrideMat != null) mr.sharedMaterial = overrideMat;
        }

        if (walkableList != null)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                walkableList.Add(mc);
            }
        }
        return go;
    }

    public static float SampleFloorY(List<Collider> colliders, Vector3 stageOrigin, Vector3 worldPos)
    {
        if (colliders == null || colliders.Count == 0)
            return stageOrigin.y;

        Ray downRay = new Ray(new Vector3(worldPos.x, stageOrigin.y + 6.0f, worldPos.z), Vector3.down);
        float bestY = float.MinValue;
        float minValidY = stageOrigin.y - 1.5f;
        float maxValidY = stageOrigin.y + 5.0f;

        for (int i = 0; i < colliders.Count; i++)
        {
            var col = colliders[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (col.Raycast(downRay, out RaycastHit hit, 12.0f))
            {
                if (hit.normal.y >= 0.45f && hit.point.y >= minValidY && hit.point.y <= maxValidY && hit.point.y > bestY)
                    bestY = hit.point.y;
            }
        }
        return bestY > float.MinValue ? bestY : stageOrigin.y;
    }

    public static void AddTorchFlame(Transform parent, Vector3 localPos, Color lightColor, float intensity, float range, float flameScale = 0.72f)
    {
        var firePrefab = Resources.Load<GameObject>("Prefabs/DungeonDiorama/Fire_Effect");
        if (firePrefab != null)
        {
            var fire = UnityEngine.Object.Instantiate(firePrefab, parent, false);
            fire.name = "TorchFireFX";
            fire.transform.localPosition = localPos;
            fire.transform.localScale = Vector3.one * flameScale;
        }

        var lightObj = new GameObject("TorchGlowLight", typeof(Light));
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = localPos + Vector3.up * 0.25f;
        var l = lightObj.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = lightColor;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    public static Mesh CreateCrystalSpireMesh()
    {
        var mesh = new Mesh { name = "StylizedCrystalSpire" };
        const int sides = 6;
        var verts = new Vector3[sides * 2 + 2];
        var uvs = new Vector2[verts.Length];
        verts[0] = new Vector3(0f, 1.0f, 0f);
        uvs[0] = new Vector2(0.5f, 1f);
        for (int i = 0; i < sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            verts[1 + i] = new Vector3(Mathf.Cos(a) * 0.20f, 0.58f, Mathf.Sin(a) * 0.20f);
            verts[1 + sides + i] = new Vector3(Mathf.Cos(a) * 0.24f, 0f, Mathf.Sin(a) * 0.24f);
            uvs[1 + i] = new Vector2(i / (float)sides, 0.6f);
            uvs[1 + sides + i] = new Vector2(i / (float)sides, 0f);
        }
        verts[verts.Length - 1] = Vector3.zero;
        uvs[verts.Length - 1] = new Vector2(0.5f, 0f);

        var tris = new List<int>(sides * 12);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            tris.Add(0); tris.Add(1 + next); tris.Add(1 + i);
            tris.Add(1 + i); tris.Add(1 + next); tris.Add(1 + sides + next);
            tris.Add(1 + i); tris.Add(1 + sides + next); tris.Add(1 + sides + i);
        }
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static GameObject SpawnCrystalCluster(Transform parent, Vector3 localPos, float scale, Vector3? euler, Mesh spireMesh, Material crystalMat)
    {
        var cluster = new GameObject("ArcaneCrystalCluster");
        cluster.transform.SetParent(parent, false);
        cluster.transform.localPosition = localPos;
        cluster.transform.localScale = Vector3.one * scale;
        if (euler.HasValue) cluster.transform.localRotation = Quaternion.Euler(euler.Value);

        Vector3[] offsets = { Vector3.zero, new Vector3(-0.22f, 0f, 0.14f), new Vector3(0.24f, 0f, -0.10f) };
        Vector3[] rots = { new Vector3(4f, 15f, -3f), new Vector3(14f, 65f, 22f), new Vector3(-16f, -40f, -20f) };
        Vector3[] scales = { new Vector3(1.0f, 1.45f, 1.0f), new Vector3(0.72f, 0.95f, 0.72f), new Vector3(0.66f, 0.82f, 0.66f) };
        for (int i = 0; i < 3; i++)
        {
            var shard = new GameObject($"Shard_{i}", typeof(MeshFilter), typeof(MeshRenderer));
            shard.transform.SetParent(cluster.transform, false);
            shard.transform.localPosition = offsets[i];
            shard.transform.localRotation = Quaternion.Euler(rots[i]);
            shard.transform.localScale = scales[i];
            shard.GetComponent<MeshFilter>().sharedMesh = spireMesh;
            var mr = shard.GetComponent<MeshRenderer>();
            mr.sharedMaterial = crystalMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return cluster;
    }

    public static void BuildHexGroundGrid(
        Transform parent,
        int minQ,
        int maxQ,
        int minR,
        int maxR,
        float tileScale,
        Material medievalMat,
        int roadRowR = int.MinValue,
        List<Collider> walkableList = null,
        Rect? excludeLocalXZ = null)
    {
        // 인접 육각 타일의 외곽 베벨 틈·미세 실선까지 완전히 없애기 위해 윗면보다 1% 안쪽으로 겹쳐 맞물림
        float pitchX = 1.88f * tileScale;
        float pitchZ = 1.628f * tileScale;
        for (int r = minR; r <= maxR; r++)
        {
            float rowOffset = (Mathf.Abs(r) % 2 == 1) ? pitchX * 0.5f : 0f;
            for (int q = minQ; q <= maxQ; q++)
            {
                Vector3 tilePos = new Vector3(q * pitchX + rowOffset, 0f, r * pitchZ);
                if (excludeLocalXZ.HasValue && excludeLocalXZ.Value.Contains(new Vector2(tilePos.x, tilePos.z)))
                    continue;

                bool isRoad = (r == roadRowR);
                string asset = isRoad
                    ? "EndingAssets/Medieval/hex_road_A"
                    : "EndingAssets/Medieval/hex_grass";
                SpawnStageAsset(asset, parent, $"Hex_{q}_{r}",
                    tilePos,
                    Vector3.one * tileScale, Vector3.zero, medievalMat, walkableList);
            }
        }
    }

    public static GameObject SpawnGroundUnderlay(
        Transform parent,
        string name,
        Vector3 localPos,
        Vector2 sizeXZ,
        Color color,
        List<Material> matTracker = null)
    {
        Shader litShader = ResolveSafeLitShader();
        Material underlayMat = CreateColorMaterial(litShader, color, color * 0.14f, matTracker);
        return CreateDecorPrimitive(
            PrimitiveType.Quad, parent, name, localPos,
            new Vector3(sizeXZ.x, sizeXZ.y, 1f), underlayMat, new Vector3(90f, 0f, 0f));
    }

    public static Transform CreateRuneCircleRing(Transform parent, string name, float radius, float thickness, Material mat)
    {
        var ring = new GameObject(name);
        ring.transform.SetParent(parent, false);
        const int segments = 12;
        float stepDeg = 360f / segments;
        float segLength = 2f * radius * Mathf.Tan(Mathf.PI / segments) * 0.88f;
        for (int i = 0; i < segments; i++)
        {
            float rad = stepDeg * i * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(rad) * radius, 0f, Mathf.Cos(rad) * radius);
            CreateDecorPrimitive(PrimitiveType.Cube, ring.transform, $"Seg_{i}", p,
                new Vector3(segLength, 0.03f, thickness), mat, new Vector3(0f, stepDeg * i, 0f));
        }
        return ring.transform;
    }

    public static IEnumerator RotatePuppetOver(HEndingHeroPuppet puppet, Quaternion targetRot, float duration)
    {
        if (puppet == null) yield break;
        Quaternion startRot = puppet.transform.rotation;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
            puppet.transform.rotation = Quaternion.Slerp(startRot, targetRot, p);
            yield return null;
        }
        puppet.transform.rotation = targetRot;
    }

    public static IEnumerator SingleJumpArc(
        HEndingHeroPuppet puppet,
        List<Collider> floorCols,
        Vector3 stageOrigin,
        Vector3 basePos,
        float height,
        float duration,
        HEndingHeroPuppet.EPoseMode pose)
    {
        if (puppet == null) yield break;
        if (floorCols != null) basePos.y = SampleFloorY(floorCols, stageOrigin, basePos) + 1.0f;
        puppet.SetPose(pose);
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float jp = Mathf.Clamp01(t / duration);
            float arc = Mathf.Sin(jp * Mathf.PI) * height;
            puppet.transform.position = basePos + Vector3.up * arc;
            puppet.SetLocomotion(false, 0.1f, Mathf.Lerp(7f, -7f, jp));
            yield return null;
        }
        puppet.transform.position = basePos;
        puppet.SetLocomotion(true, 0f, 0f);
    }

    public static IEnumerator WalkBetween(
        HEndingHeroPuppet puppet,
        List<Collider> floorCols,
        Vector3 stageOrigin,
        Vector3 from,
        Vector3 to,
        float duration,
        float speedRatio,
        HEndingHeroPuppet.EPoseMode pose)
    {
        if (puppet == null) yield break;
        puppet.SetPose(pose);
        puppet.SetLocomotion(true, speedRatio, 0f);
        Vector3 dir = to - from;
        dir.y = 0f;
        Quaternion lookRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : puppet.transform.rotation;

        float t = 0f;
        while (t < duration)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float p = Mathf.Clamp01(t / duration);
            Vector3 nextPos = Vector3.Lerp(from, to, p);
            if (floorCols != null) nextPos.y = SampleFloorY(floorCols, stageOrigin, nextPos) + 1.0f;
            puppet.transform.position = nextPos;
            puppet.transform.rotation = Quaternion.Slerp(puppet.transform.rotation, lookRot, dt * 8f);
            yield return null;
        }
    }

    public static string FormatPlayerTag(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        string name = HClearRecordBoard.HasNickName
            ? $"<color=#FDE047><b>{HClearRecordBoard.NickName}</b></color>"
            : "<color=#FDE047><b>지휘관</b></color>";
        return raw.Replace("{PLAYER}", name)
                  .Replace("{PLAYER_NAME}", name)
                  .Replace("{NAME}", name);
    }

    public static CutsceneUIShell BuildCutsceneUIShell(
        string canvasName,
        int sortingOrder,
        string modalRootName,
        string rawViewName,
        RenderTexture rt,
        TMP_FontAsset koreanFont,
        HRenewUIThemeAssets theme,
        Sprite portraitSprite,
        UnityEngine.Events.UnityAction onNextClicked,
        UnityEngine.Events.UnityAction onSkipClicked)
    {
        var ui = new CutsceneUIShell();

        var canvasObj = new GameObject(canvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        ui.canvas = canvasObj.GetComponent<Canvas>();
        ui.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        ui.canvas.sortingOrder = sortingOrder;

        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        ui.modalRoot = new GameObject(modalRootName, typeof(RectTransform), typeof(CanvasGroup));
        ui.modalRoot.transform.SetParent(canvasObj.transform, false);
        var mrRect = ui.modalRoot.GetComponent<RectTransform>();
        mrRect.anchorMin = Vector2.zero;
        mrRect.anchorMax = Vector2.one;
        mrRect.offsetMin = Vector2.zero;
        mrRect.offsetMax = Vector2.zero;

        ui.canvasGroup = ui.modalRoot.GetComponent<CanvasGroup>();
        ui.canvasGroup.alpha = 0f;

        // 노치 바깥까지 빈틈없이 채우는 다크 웜 배경
        var bgObj = new GameObject("CutsceneBG", typeof(RectTransform), typeof(Image), typeof(HRenewFullScreenRect));
        bgObj.transform.SetParent(ui.modalRoot.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        bgObj.GetComponent<Image>().color = new Color(0.06f, 0.045f, 0.08f, 1f);

        // 화면 전체 3D 애니메이션 무대 RawImage
        var rawObj = new GameObject(rawViewName, typeof(RectTransform), typeof(RawImage), typeof(Button), typeof(HRenewFullScreenRect));
        rawObj.transform.SetParent(ui.modalRoot.transform, false);
        var rvRect = rawObj.GetComponent<RectTransform>();
        rvRect.anchorMin = Vector2.zero;
        rvRect.anchorMax = Vector2.one;
        rvRect.offsetMin = Vector2.zero;
        rvRect.offsetMax = Vector2.zero;
        ui.stageRawImage = rawObj.GetComponent<RawImage>();
        ui.stageRawImage.texture = rt;
        ui.stageRawImage.color = Color.white;
        var tapAdvance = rawObj.GetComponent<Button>();
        tapAdvance.transition = Selectable.Transition.None;
        tapAdvance.onClick.AddListener(onNextClicked);

        // 전환 섬광/암전 오버레이
        var flashObj = new GameObject("TeleportFlashOverlay", typeof(RectTransform), typeof(Image), typeof(HRenewFullScreenRect));
        flashObj.transform.SetParent(ui.modalRoot.transform, false);
        var flRect = flashObj.GetComponent<RectTransform>();
        flRect.anchorMin = Vector2.zero;
        flRect.anchorMax = Vector2.one;
        flRect.offsetMin = Vector2.zero;
        flRect.offsetMax = Vector2.zero;
        ui.teleportFlashImg = flashObj.GetComponent<Image>();
        ui.teleportFlashImg.color = new Color(0.84f, 0.72f, 1.0f, 0f);
        ui.teleportFlashImg.raycastTarget = false;

        // 상단 좌측 에피소드 배너
        var topBannerObj = new GameObject("EpisodeBanner", typeof(RectTransform), typeof(Image));
        topBannerObj.transform.SetParent(ui.modalRoot.transform, false);
        var tbRect = topBannerObj.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0.04f, 0.945f);
        tbRect.anchorMax = new Vector2(0.04f, 0.945f);
        tbRect.pivot = new Vector2(0f, 0.5f);
        tbRect.sizeDelta = new Vector2(540f, 52f);
        HDungeonUITheme.StyleHeader(topBannerObj.GetComponent<Image>(), 1.35f);

        var btObj = new GameObject("BannerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        btObj.transform.SetParent(topBannerObj.transform, false);
        var btRect = btObj.GetComponent<RectTransform>();
        btRect.anchorMin = Vector2.zero;
        btRect.anchorMax = Vector2.one;
        btRect.offsetMin = new Vector2(20f, 2f);
        btRect.offsetMax = new Vector2(-20f, -2f);
        ui.episodeBannerText = btObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ui.episodeBannerText.font = koreanFont;
        ui.episodeBannerText.fontSize = 21f;
        ui.episodeBannerText.fontStyle = FontStyles.Bold;
        ui.episodeBannerText.alignment = TextAlignmentOptions.Left;
        ui.episodeBannerText.color = new Color(1f, 0.96f, 0.86f);

        // 우상단 건너뛰기 버튼
        var skipObj = new GameObject("Btn_Skip", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        skipObj.transform.SetParent(ui.modalRoot.transform, false);
        var sbRect = skipObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.96f, 0.945f);
        sbRect.anchorMax = new Vector2(0.96f, 0.945f);
        sbRect.pivot = new Vector2(1f, 0.5f);
        sbRect.sizeDelta = new Vector2(180f, 50f);
        HDungeonUITheme.StyleButton(skipObj.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Secondary, 1.35f);
        ui.skipButton = skipObj.GetComponent<Button>();
        ui.skipButton.onClick.AddListener(onSkipClicked);

        var skTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        skTextObj.transform.SetParent(skipObj.transform, false);
        var sktRect = skTextObj.GetComponent<RectTransform>();
        sktRect.anchorMin = Vector2.zero;
        sktRect.anchorMax = Vector2.one;
        sktRect.offsetMin = Vector2.zero;
        sktRect.offsetMax = Vector2.zero;
        var skTmp = skTextObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) skTmp.font = koreanFont;
        skTmp.fontSize = 18f;
        skTmp.fontStyle = FontStyles.Bold;
        skTmp.alignment = TextAlignmentOptions.Center;
        skTmp.color = HDungeonUITheme.Gold;
        skTmp.text = "건너뛰기 ▶▶";

        // 하단 시네마틱 자막 바
        var barObj = new GameObject("BottomNarrationBar", typeof(RectTransform), typeof(Image), typeof(Button));
        barObj.transform.SetParent(ui.modalRoot.transform, false);
        ui.bottomNarrationBar = barObj.GetComponent<RectTransform>();
        ui.bottomNarrationBar.anchorMin = new Vector2(0.05f, 0.03f);
        ui.bottomNarrationBar.anchorMax = new Vector2(0.95f, 0.22f);
        ui.bottomNarrationBar.offsetMin = Vector2.zero;
        ui.bottomNarrationBar.offsetMax = Vector2.zero;
        HDungeonUITheme.StylePanel(barObj.GetComponent<Image>(), 1.15f);
        var barBtn = barObj.GetComponent<Button>();
        barBtn.transition = Selectable.Transition.None;
        barBtn.onClick.AddListener(onNextClicked);

        var frameObj = new GameObject("PortraitMedallion", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(barObj.transform, false);
        var pfRect = frameObj.GetComponent<RectTransform>();
        pfRect.anchorMin = new Vector2(0f, 0.5f);
        pfRect.anchorMax = new Vector2(0f, 0.5f);
        pfRect.pivot = new Vector2(0f, 0.5f);
        pfRect.anchoredPosition = new Vector2(26f, 0f);
        pfRect.sizeDelta = new Vector2(130f, 130f);
        var pfImg = frameObj.GetComponent<Image>();
        if (theme != null && theme.cardMedallion != null)
        {
            pfImg.sprite = theme.cardMedallion;
            pfImg.preserveAspect = true;
        }
        else
        {
            HDungeonUITheme.StylePanel(pfImg, 1.4f);
        }

        var portObj = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
        portObj.transform.SetParent(frameObj.transform, false);
        var portRect = portObj.GetComponent<RectTransform>();
        portRect.anchorMin = new Vector2(0.5f, 0.5f);
        portRect.anchorMax = new Vector2(0.5f, 0.5f);
        portRect.pivot = new Vector2(0.5f, 0.5f);
        portRect.sizeDelta = new Vector2(98f, 98f);
        ui.portraitImg = portObj.GetComponent<Image>();
        ui.portraitImg.sprite = portraitSprite;
        ui.portraitImg.preserveAspect = true;

        var spBadgeObj = new GameObject("SpeakerRibbon", typeof(RectTransform), typeof(Image));
        spBadgeObj.transform.SetParent(barObj.transform, false);
        var spRect = spBadgeObj.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0f, 1f);
        spRect.anchorMax = new Vector2(0f, 1f);
        spRect.pivot = new Vector2(0f, 1f);
        spRect.anchoredPosition = new Vector2(178f, -14f);
        spRect.sizeDelta = new Vector2(450f, 34f);
        HDungeonUITheme.StyleHeader(spBadgeObj.GetComponent<Image>(), 1.4f);

        var spTextObj = new GameObject("SpeakerTag", typeof(RectTransform), typeof(TextMeshProUGUI));
        spTextObj.transform.SetParent(spBadgeObj.transform, false);
        var sptRect = spTextObj.GetComponent<RectTransform>();
        sptRect.anchorMin = Vector2.zero;
        sptRect.anchorMax = Vector2.one;
        sptRect.offsetMin = new Vector2(14f, 2f);
        sptRect.offsetMax = new Vector2(-14f, -2f);
        ui.speakerTagText = spTextObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ui.speakerTagText.font = koreanFont;
        ui.speakerTagText.fontSize = 18f;
        ui.speakerTagText.fontStyle = FontStyles.Bold;
        ui.speakerTagText.alignment = TextAlignmentOptions.Left;
        ui.speakerTagText.color = HDungeonUITheme.Gold;

        var dotsObj = new GameObject("PageDots", typeof(RectTransform), typeof(TextMeshProUGUI));
        dotsObj.transform.SetParent(barObj.transform, false);
        var dRect = dotsObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(1f, 1f);
        dRect.anchorMax = new Vector2(1f, 1f);
        dRect.pivot = new Vector2(1f, 1f);
        dRect.anchoredPosition = new Vector2(-30f, -18f);
        dRect.sizeDelta = new Vector2(220f, 28f);
        ui.pageDotsText = dotsObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ui.pageDotsText.font = koreanFont;
        ui.pageDotsText.fontSize = 17f;
        ui.pageDotsText.alignment = TextAlignmentOptions.Right;
        ui.pageDotsText.color = new Color(0.88f, 0.76f, 0.42f, 0.95f);

        var msgObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(barObj.transform, false);
        var mRect = msgObj.GetComponent<RectTransform>();
        mRect.anchorMin = Vector2.zero;
        mRect.anchorMax = Vector2.one;
        mRect.offsetMin = new Vector2(180f, 18f);
        mRect.offsetMax = new Vector2(-264f, -60f);
        ui.subtitleText = msgObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ui.subtitleText.font = koreanFont;
        ui.subtitleText.fontSize = 23f;
        ui.subtitleText.enableAutoSizing = true;
        ui.subtitleText.fontSizeMax = 24f;
        ui.subtitleText.fontSizeMin = 17f;
        ui.subtitleText.lineSpacing = 8f;
        ui.subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
        ui.subtitleText.color = HDungeonUITheme.TextBody;
        ui.subtitleText.richText = true;

        var nextBtnObj = new GameObject("Btn_Next", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        nextBtnObj.transform.SetParent(barObj.transform, false);
        var nbRect = nextBtnObj.GetComponent<RectTransform>();
        nbRect.anchorMin = new Vector2(1f, 0.40f);
        nbRect.anchorMax = new Vector2(1f, 0.40f);
        nbRect.pivot = new Vector2(1f, 0.5f);
        nbRect.anchoredPosition = new Vector2(-28f, 0f);
        nbRect.sizeDelta = new Vector2(210f, 60f);
        HDungeonUITheme.StyleButton(nextBtnObj.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Primary, 1.2f);
        ui.nextButton = nextBtnObj.GetComponent<Button>();
        ui.nextButton.onClick.AddListener(onNextClicked);

        var ntObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        ntObj.transform.SetParent(nextBtnObj.transform, false);
        var ntRect = ntObj.GetComponent<RectTransform>();
        ntRect.anchorMin = Vector2.zero;
        ntRect.anchorMax = Vector2.one;
        ntRect.offsetMin = Vector2.zero;
        ntRect.offsetMax = Vector2.zero;
        ui.nextBtnText = ntObj.GetComponent<TextMeshProUGUI>();
        if (koreanFont != null) ui.nextBtnText.font = koreanFont;
        ui.nextBtnText.fontSize = 20f;
        ui.nextBtnText.fontStyle = FontStyles.Bold;
        ui.nextBtnText.alignment = TextAlignmentOptions.Center;
        ui.nextBtnText.color = HDungeonUITheme.Gold;
        ui.nextBtnText.text = "다음  ▶";

        return ui;
    }
}

/// <summary>
/// 엔딩 컷신 전용 3D 주인공 퍼펫(수습 기사 토마스 ch 본 기반).
/// HTutorialGhostPuppet과 동일한 바인드 포즈 위에 달리기·만세·기지개·경례·손인사 포즈를 부드럽게 블렌딩합니다.
/// </summary>
public class HEndingHeroPuppet : MonoBehaviour
{
    public enum EPoseMode
    {
        Normal,
        Cheer,
        OpenArmsRun,
        Stretch,
        Wave,
        Salute,
        Shocked,
        PanicFlail
    }

    private Transform _visualRoot;
    private Transform _boneSpine1;
    private Transform _boneSpine2;
    private Transform _boneHead;
    private Transform _boneShoulderL;
    private Transform _boneUpperArmL;
    private Transform _boneForearmL;
    private Transform _boneShoulderR;
    private Transform _boneUpperArmR;
    private Transform _boneForearmR;
    private Transform _boneThighL;
    private Transform _boneShinL;
    private Transform _boneThighR;
    private Transform _boneShinR;

    private static readonly Quaternion BindSpine1Rot = Quaternion.Euler(0f, 0f, 0.29f);
    private static readonly Quaternion BindSpine2Rot = Quaternion.Euler(0f, 0f, 359.06f);
    private static readonly Quaternion BindHeadRot = Quaternion.Euler(0f, 0f, 0.87f);
    private static readonly Quaternion BindShoulderLRot = Quaternion.Euler(0f, 0f, 97.91f);
    private static readonly Quaternion BindUpperArmLRot = Quaternion.Euler(0f, 0f, 9.04f);
    private static readonly Quaternion BindForearmLRot = Quaternion.Euler(0f, 0f, 4.05f);
    private static readonly Quaternion BindShoulderRRot = Quaternion.Euler(0f, 0f, 263.97f);
    private static readonly Quaternion BindUpperArmRRot = Quaternion.Euler(0f, 0f, 350.96f);
    private static readonly Quaternion BindForearmRRot = Quaternion.Euler(0f, 0f, 355.95f);
    private static readonly Quaternion BindThighLRot = Quaternion.Euler(0f, 0f, 125.56f);
    private static readonly Quaternion BindShinLRot = Quaternion.Euler(0f, 0f, 51.59f);
    private static readonly Quaternion BindThighRRot = Quaternion.Euler(0f, 0f, 235.03f);
    private static readonly Quaternion BindShinRRot = Quaternion.Euler(0f, 0f, 308.41f);

    private static readonly Vector3 VisualBaseScale = new Vector3(0.78f, 0.78f, 0.78f);
    // ch.fbx의 실제 피벗이 부츠 바닥 근처이므로 VisualBasePosY = -1.005f에서 부모 y=+1.0 기준 바닥면 위로 온전히 접지
    private const float VisualBasePosY = -1.005f;

    private EPoseMode _poseMode = EPoseMode.Normal;
    private bool _isGrounded = true;
    private float _speedRatio = 0f;
    private float _vertSpeed = 0f;
    private float _walkPhase = 0f;
    private float _landSquashTimer = 0f;
    private float _landImpactVel = 7f;

    public void Initialize()
    {
        _visualRoot = transform.Find("ch");
        if (_visualRoot == null && transform.childCount > 0)
            _visualRoot = transform.GetChild(0);
        if (_visualRoot == null) return;

        foreach (var tr in _visualRoot.GetComponentsInChildren<Transform>(true))
        {
            tr.gameObject.SetActive(true);
            tr.gameObject.layer = 0;
        }
        foreach (var anim in _visualRoot.GetComponentsInChildren<Animator>(true))
            anim.enabled = false;

        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);
        _visualRoot.localRotation = Quaternion.identity;
        _visualRoot.localScale = VisualBaseScale;

        foreach (var smr in _visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.enabled = true;
        }
        foreach (var mr in _visualRoot.GetComponentsInChildren<MeshRenderer>(true))
            mr.enabled = true;

        _boneSpine1 = _visualRoot.Find("Armature/Bone/hips/Spine.001");
        _boneSpine2 = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002");
        _boneHead = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Neck/Head");
        _boneShoulderL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L");
        _boneUpperArmL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L/UpperArm.L");
        _boneForearmL = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.L/UpperArm.L/Forearm.L");
        _boneShoulderR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R");
        _boneUpperArmR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R/UpperArm.R");
        _boneForearmR = _visualRoot.Find("Armature/Bone/hips/Spine.001/Spine.002/Shoulder.R/UpperArm.R/Forearm.R");
        _boneThighL = _visualRoot.Find("Armature/Bone/hips/Thigh.L");
        _boneShinL = _visualRoot.Find("Armature/Bone/hips/Thigh.L/Shin.L");
        _boneThighR = _visualRoot.Find("Armature/Bone/hips/Thigh.R");
        _boneShinR = _visualRoot.Find("Armature/Bone/hips/Thigh.R/Shin.R");

        ResetMotion();
    }

    public void ResetMotion()
    {
        _poseMode = EPoseMode.Normal;
        _isGrounded = true;
        _speedRatio = 0f;
        _vertSpeed = 0f;
        _walkPhase = 0f;
        _landSquashTimer = 0f;
        if (_visualRoot != null)
        {
            _visualRoot.localPosition = new Vector3(0f, VisualBasePosY, 0.037f);
            _visualRoot.localRotation = Quaternion.identity;
            _visualRoot.localScale = VisualBaseScale;
        }
    }

    public void SetPose(EPoseMode mode) => _poseMode = mode;

    public void SetLocomotion(bool isGrounded, float speedRatio, float vertSpeed)
    {
        _isGrounded = isGrounded;
        _speedRatio = Mathf.Clamp01(speedRatio);
        _vertSpeed = vertSpeed;
    }

    public void TriggerLandSquash(float impactVel = 7f)
    {
        _landImpactVel = impactVel;
        _landSquashTimer = 0.24f;
    }

    private void Update()
    {
        if (_visualRoot == null) return;
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        if (_landSquashTimer > 0f) _landSquashTimer -= dt;

        if (_isGrounded && _speedRatio > 0.05f)
            _walkPhase += dt * Mathf.Lerp(6.5f, 15.0f, _speedRatio);
        else if (!_isGrounded && _speedRatio > 0.15f)
            _walkPhase += dt * 6.5f;
        else
        {
            float w = Mathf.Repeat(_walkPhase, Mathf.PI * 2f);
            if (w > Mathf.PI) w -= Mathf.PI * 2f;
            _walkPhase = Mathf.MoveTowards(w, 0f, dt * 9f);
        }

        float swing = Mathf.Sin(_walkPhase) * _speedRatio;
        float t = Time.unscaledTime;
        float breath = Mathf.Sin(t * 2.6f);

        // 스쿼시 & 달리기 바운스
        float scaleX = VisualBaseScale.x, scaleY = VisualBaseScale.y, scaleZ = VisualBaseScale.z;
        float squashY = 0f;
        if (_landSquashTimer > 0f)
        {
            float lt = 1f - (_landSquashTimer / 0.24f);
            float bounce = Mathf.Sin(lt * Mathf.PI * 2f) * Mathf.Exp(-lt * 3.5f) * Mathf.Clamp(_landImpactVel / 10f, 0.4f, 1.1f);
            float sq = bounce * 0.16f;
            scaleY = VisualBaseScale.y * (1f - sq);
            scaleX = VisualBaseScale.x * (1f + sq * 0.45f);
            scaleZ = VisualBaseScale.z * (1f + sq * 0.45f);
            // ch 피벗이 부츠 하단에 위치하므로 음수 오프셋으로 발이 땅속에 파묻히지 않게 0 유지
            squashY = 0f;
        }
        _visualRoot.localScale = new Vector3(scaleX, scaleY, scaleZ);
        float runBob = (_isGrounded && _speedRatio > 0.05f) ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.045f * _speedRatio : 0f;
        _visualRoot.localPosition = new Vector3(0f, VisualBasePosY + runBob + squashY, 0.037f);

        // 상체 & 고개
        float spine1Lean = _speedRatio * 12f + breath * 1.2f;
        float spine1Twist = swing * 7f;
        float spine2Lean = _speedRatio * 5f;
        float spine2Twist = swing * 4f;
        float headPitch = -breath * 1.5f;
        float headTwist = -swing * 6f;

        if (_poseMode == EPoseMode.Stretch)
        {
            spine1Lean = -8f + breath * 2f;
            spine2Lean = -6f;
            headPitch = -14f + Mathf.Sin(t * 1.6f) * 4f;
        }
        else if (_poseMode == EPoseMode.Salute)
        {
            spine1Lean = -2f;
            headPitch = -5f;
        }

        // 양팔 기본값(보행/대기)
        float shZL = Mathf.Lerp(18f, 6f, _speedRatio);
        float shZR = -shZL;
        float upZL = Mathf.Lerp(44f, 16f, _speedRatio) + breath;
        float upZR = -Mathf.Lerp(44f, 16f, _speedRatio) - breath;
        float swXL = swing * 52f;
        float swXR = -swXL;
        float ebL = Mathf.Clamp(Mathf.Lerp(12f, 70f, _speedRatio) + swing * 20f, 12f, 92f);
        float ebR = Mathf.Clamp(Mathf.Lerp(12f, 70f, _speedRatio) - swing * 20f, 12f, 92f);
        float faL = 12f, faR = -12f;

        // 연출 포즈 오버라이드 (ch의 넓은 투구와 손/팔이 절대 겹치지 않도록 좌우·전방 간격 확보)
        switch (_poseMode)
        {
            case EPoseMode.Cheer:
                shZL = -20f; shZR = 20f;
                upZL = -52f + Mathf.Sin(t * 7f) * 8f; upZR = 52f - Mathf.Sin(t * 7f) * 8f;
                swXL = 14f; swXR = 14f;
                ebL = 10f; ebR = 10f;
                faL = 0f; faR = 0f;
                headPitch = -10f;
                break;
            case EPoseMode.OpenArmsRun:
                shZL = -12f; shZR = 12f;
                upZL = -28f + Mathf.Sin(t * 6f) * 6f;
                upZR = 28f - Mathf.Sin(t * 6f) * 6f;
                swXL = 18f; swXR = 18f;
                ebL = 12f; ebR = 12f;
                faL = 0f; faR = 0f;
                break;
            case EPoseMode.Stretch:
                shZL = -22f; shZR = 22f;
                upZL = -58f + Mathf.Sin(t * 2.2f) * 6f; upZR = 58f - Mathf.Sin(t * 2.2f) * 6f;
                swXL = 8f; swXR = 8f;
                ebL = 8f; ebR = 8f;
                faL = 0f; faR = 0f;
                break;
            case EPoseMode.Wave:
                float waveOsc = Mathf.Sin(t * 7.5f) * 14f;
                shZL = 16f; upZL = 46f; swXL = 0f; ebL = 14f;
                shZR = 12f; upZR = 34f + waveOsc; swXR = 26f; ebR = 24f; faR = -10f;
                headPitch = -6f + Mathf.Sin(t * 3.5f) * 3f;
                break;
            case EPoseMode.Salute:
                // 투구 챙 아래 가슴 중앙에 오른손을 얹는 명예 기사 경례 (투구 충돌/관통 방지)
                shZL = 18f; upZL = 46f; swXL = 0f; ebL = 14f;
                shZR = -12f; upZR = -28f; swXR = 68f; ebR = 72f; faR = 46f;
                break;
            case EPoseMode.Shocked:
                spine1Lean = -10f;
                spine2Lean = -6f;
                headPitch = 16f;
                headTwist = Mathf.Sin(t * 9.5f) * 26f;
                shZL = -12f; upZL = 12f; swXL = -18f; ebL = 62f; faL = 0f;
                shZR = 12f; upZR = -12f; swXR = -18f; ebR = 62f; faR = 0f;
                break;
            case EPoseMode.PanicFlail:
                float flail = Mathf.Sin(t * 22f) * 32f;
                spine1Lean = -14f;
                headPitch = -16f;
                shZL = -22f; upZL = -46f + flail; swXL = flail * 0.7f; ebL = 14f; faL = 0f;
                shZR = 22f; upZR = 46f + flail; swXR = -flail * 0.7f; ebR = 14f; faR = 0f;
                break;
        }

        float blend = dt * 12f;
        if (_boneSpine1 != null) _boneSpine1.localRotation = Quaternion.Slerp(_boneSpine1.localRotation, BindSpine1Rot * Quaternion.Euler(spine1Lean, spine1Twist, 0f), blend);
        if (_boneSpine2 != null) _boneSpine2.localRotation = Quaternion.Slerp(_boneSpine2.localRotation, BindSpine2Rot * Quaternion.Euler(spine2Lean, spine2Twist, 0f), blend);
        if (_boneHead != null) _boneHead.localRotation = Quaternion.Slerp(_boneHead.localRotation, BindHeadRot * Quaternion.Euler(headPitch, headTwist, 0f), blend);

        if (_boneShoulderL != null) _boneShoulderL.localRotation = Quaternion.Slerp(_boneShoulderL.localRotation, BindShoulderLRot * Quaternion.Euler(swXL * 0.22f, 0f, shZL), blend);
        if (_boneShoulderR != null) _boneShoulderR.localRotation = Quaternion.Slerp(_boneShoulderR.localRotation, BindShoulderRRot * Quaternion.Euler(swXR * 0.22f, 0f, shZR), blend);
        if (_boneUpperArmL != null) _boneUpperArmL.localRotation = Quaternion.Slerp(_boneUpperArmL.localRotation, BindUpperArmLRot * Quaternion.Euler(8f + swXL, 0f, upZL), blend);
        if (_boneUpperArmR != null) _boneUpperArmR.localRotation = Quaternion.Slerp(_boneUpperArmR.localRotation, BindUpperArmRRot * Quaternion.Euler(8f + swXR, 0f, upZR), blend);
        if (_boneForearmL != null) _boneForearmL.localRotation = Quaternion.Slerp(_boneForearmL.localRotation, BindForearmLRot * Quaternion.Euler(ebL, 0f, faL), blend);
        if (_boneForearmR != null) _boneForearmR.localRotation = Quaternion.Slerp(_boneForearmR.localRotation, BindForearmRRot * Quaternion.Euler(ebR, 0f, faR), blend);

        // 다리 애니메이션
        float thighL, thighR, shinL, shinR;
        if (_isGrounded)
        {
            thighL = -swing * 36f;
            thighR = swing * 36f;
            shinL = -swing * 30f + Mathf.Max(0f, swing) * 44f;
            shinR = swing * 30f + Mathf.Max(0f, -swing) * 44f;
        }
        else
        {
            float rf = Mathf.Clamp01(_vertSpeed / 8.5f);
            thighL = thighR = Mathf.Lerp(12f, 28f, rf);
            shinL = shinR = Mathf.Lerp(-16f, -38f, rf);
        }

        if (_boneThighL != null) _boneThighL.localRotation = Quaternion.Slerp(_boneThighL.localRotation, BindThighLRot * Quaternion.Euler(thighL, 0f, 0f), blend);
        if (_boneThighR != null) _boneThighR.localRotation = Quaternion.Slerp(_boneThighR.localRotation, BindThighRRot * Quaternion.Euler(thighR, 0f, 0f), blend);
        if (_boneShinL != null) _boneShinL.localRotation = Quaternion.Slerp(_boneShinL.localRotation, BindShinLRot * Quaternion.Euler(shinL, 0f, 0f), blend);
        if (_boneShinR != null) _boneShinR.localRotation = Quaternion.Slerp(_boneShinR.localRotation, BindShinRRot * Quaternion.Euler(shinR, 0f, 0f), blend);
    }
}
