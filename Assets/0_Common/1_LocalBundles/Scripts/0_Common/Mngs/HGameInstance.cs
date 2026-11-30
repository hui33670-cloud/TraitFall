using System.Collections.Generic;
using kgsh.debug.log;
using UnityEngine;
using KGSHLib;
using System;

public enum E_CONTROL { JOYSTICK, MOUSE, KEYBOARD }
public enum E_DEBUG { LOCAL, SERVER, SERVER_LOCAL}
public enum E_ENCRYPT { NORMAL, ENCRYPT}
public enum E_NETWORK { NONE, NO_NETWORK, HANDPHONE, WIFI}
public enum E_LANGUAGE { KR,EN,JP,CH }


public class HGameInstance : Singleton<HGameInstance>
{
    /// <summary>
    /// 네트워크 상태 이벤트
    /// </summary>
    public delegate void OnNetworkStateEvent(string state);
    public static event OnNetworkStateEvent OnNetEvent;
    /// <summary>
    /// 고정프레임
    /// </summary>
    public int fixedFrame;
    /// <summary>
    /// 게임시작
    /// </summary>
    public bool isGameStarted;
    /// <summary>
    /// 잠시멈춤
    /// </summary>
    public bool isPaused;
    /// <summary>
    /// 보안키
    /// </summary>
    public string securityKey = string.Empty;
    /// <summary>
    /// 컨트롤 타입
    /// </summary>
    public E_CONTROL controlType;
    /// <summary>
    /// 인터넷 연결 상태
    /// </summary>
    public E_NETWORK networkType;
    /// <summary>
    /// 언어
    /// </summary>
    public E_LANGUAGE language;
    /// <summary>
    /// 에러 내용을 어디에 출력할것이냐?
    /// 1. 서버로 에러내용 보내기
    /// 2. 로컬에 Debug.Log로 출력하기
    /// 3. 서버로컬다 보내기
    /// </summary>
    public E_DEBUG debugType;
    /// <summary>
    /// 암호화 상태
    /// </summary>
    public E_ENCRYPT encryptType;

    [Header("[플레이어정보]")]
    /// <summary>
    /// 플레이어정보 저장 클래스
    /// </summary>
    public HPlayerInfo playerInfo;

    private const float NetworkCheckInterval = 3.0f;
    private float _nextNetworkCheckTime;

    protected HGameInstance() { }


    private void Awake()
    {
        ApplyRuntimePerformanceDefaults();
        if (fixedFrame > 0)
            Application.targetFrameRate = fixedFrame;

        if (m_Instance == null)
            m_Instance = this;
        else
            Destroy(gameObject);

        if (playerInfo == null)
        {
            playerInfo = new HPlayerInfo();
            playerInfo.Initialized();
        }

        HLocalDBMng.I.Initialize();

        var savedPlayer = HLocalDBMng.I.LoadJson<HPlayerInfo>(LocalDbCategory.Player, LocalDbRowKey.Main);

        if (savedPlayer != null)
            playerInfo = savedPlayer;

        KeyBindingMng.I.Initialize();

        SetAutoControlType();
    }

    void Start()
    {
        DontDestroyOnLoad(this);
        LogLibraryVersion();
    }


    private void Update()
    {
        if (Time.unscaledTime >= _nextNetworkCheckTime)
        {
            _nextNetworkCheckTime = Time.unscaledTime + NetworkCheckInterval;
            NetworkStateCheck();
        }
        CheckGlobalCheatKeys();
    }

    private void CheckGlobalCheatKeys()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame)
        {
            var hud = FindFirstObjectByType<HDungeonStageSelectHUD>();
            if (hud != null)
            {
                hud.TriggerClearRankingCheat();
            }
            else
            {
                HClearRecordBoard.ClearAllRankings();
                Debug.Log("[Cheat] F1 pressed: All rankings cleared successfully.");
            }
        }
    }

    private void OnEnable()
    {
        OnNetEvent += OnDisableNetwork;
    }

    private void OnDisable()
    {
        OnNetEvent -= OnDisableNetwork;
    }

    //[사용자 정의 함수]==================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    void LogLibraryVersion()
    {
        DebugMng.I.D($"[HGameInstance] KGSHLib {LibInfo.Version}");
    }

    /// <summary>
    /// 자동 컨트롤 선택
    /// </summary>
    private void SetAutoControlType()
    {
        if (Application.platform == RuntimePlatform.WebGLPlayer ||
            Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.WindowsEditor ||
            Application.platform == RuntimePlatform.OSXEditor)
        {
            controlType = E_CONTROL.KEYBOARD;
        }
        if (Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer)

        {
            controlType = E_CONTROL.JOYSTICK;
        }
    }



    /// <summary>
    /// 인터넷 상태체크
    /// </summary>
    private void NetworkStateCheck()
    {
        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            if (networkType != E_NETWORK.NO_NETWORK)
            {
                networkType = E_NETWORK.NO_NETWORK;
                OnNetEvent?.Invoke("NO_NETWORK");
            }
        }

        else if (Application.internetReachability == NetworkReachability.ReachableViaCarrierDataNetwork)
        {
            networkType = E_NETWORK.HANDPHONE;
        }
        else if (Application.internetReachability == NetworkReachability.ReachableViaLocalAreaNetwork)
        {
            networkType = E_NETWORK.WIFI;
        }
    }


    //[이벤트 함수]=========================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    /// <summary>
    /// 모바일 빌드 런타임에서 에디터/PC와 동일한 밝기·툰·아웃라인·메인 그림자 화질은 유지하되
    /// 과도한 4096 그림자 아틀라스와 장거리 그림자 연산만 완화해 프레임을 안정화합니다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyRuntimePerformanceDefaults()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        ApplyMobileRenderOptimizations();
#if !UNITY_EDITOR
        if (!Debug.isDebugBuild)
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            Debug.unityLogger.filterLogType = LogType.Error;
        }
#endif
    }

#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterReleaseSceneHooks()
    {
        if (Debug.isDebugBuild) return;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedRelease;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoadedRelease;
        StripReleaseDebugConsole();
    }

    private static void OnSceneLoadedRelease(
        UnityEngine.SceneManagement.Scene scene,
        UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        StripReleaseDebugConsole();
    }

    private static void StripReleaseDebugConsole()
    {
        if (Debug.isDebugBuild) return;
        var managers = UnityEngine.Object.FindObjectsByType<IngameDebugConsole.DebugLogManager>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
                UnityEngine.Object.Destroy(managers[i].gameObject);
        }
    }
#endif

    private static void ApplyMobileRenderOptimizations()
    {
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
        EnsureMobileSupportedQualityLevel();
        var urp = (QualitySettings.renderPipeline ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline)
            as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (urp != null)
        {
            if (urp.mainLightShadowmapResolution > 2048)
                urp.mainLightShadowmapResolution = 2048;
            if (urp.additionalLightsShadowmapResolution > 1024)
                urp.additionalLightsShadowmapResolution = 1024;
            if (urp.shadowDistance > 60f)
                urp.shadowDistance = 60f;
            if (urp.msaaSampleCount > 2)
                urp.msaaSampleCount = 2;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
        }
#endif
    }

#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
    /// <summary>
    /// 플랫폼 기본 품질이 누락되어 MainLight=Disabled/Additional=PerVertex(Very Low/Low)로 떨어져
    /// 툰 셰이더 전체가 검게 렌더링되는 것을 막기 위해 메인·포인트 픽셀 조명이 켜진 High 이상 품질을 보장합니다.
    /// </summary>
    private static void EnsureMobileSupportedQualityLevel()
    {
        var currentUrp = (QualitySettings.renderPipeline ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline)
            as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
        if (IsMobileSupportedLitPipeline(currentUrp))
            return;

        string[] qualityNames = QualitySettings.names;
        int targetIndex = -1;
        for (int i = 0; i < qualityNames.Length; i++)
        {
            var candidate = QualitySettings.GetRenderPipelineAssetAt(i)
                as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (!IsMobileSupportedLitPipeline(candidate))
                continue;

            if (string.Equals(qualityNames[i], "High", StringComparison.OrdinalIgnoreCase))
            {
                targetIndex = i;
                break;
            }

            if (targetIndex < 0)
                targetIndex = i;
        }

        if (targetIndex >= 0 && targetIndex != QualitySettings.GetQualityLevel())
            QualitySettings.SetQualityLevel(targetIndex, true);
    }

    private static bool IsMobileSupportedLitPipeline(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
    {
        return urp != null
            && urp.mainLightRenderingMode != UnityEngine.Rendering.Universal.LightRenderingMode.Disabled
            && urp.additionalLightsRenderingMode == UnityEngine.Rendering.Universal.LightRenderingMode.PerPixel;
    }
#endif

    /// <summary>
    /// 네트워크 비활성화 이벤트
    /// </summary>
    public void OnDisableNetwork(string message)
    {
        // 인터넷 연결이 안 되었을 때 팝업창을 출력해야 합니다.
    }
    //[조이스틱관련 함수]====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
}