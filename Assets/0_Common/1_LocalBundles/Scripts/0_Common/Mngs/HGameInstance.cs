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

    protected HGameInstance() { }


    private void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = fixedFrame;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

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
        NetworkStateCheck();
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
                OnNetEvent("NO_NETWORK");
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