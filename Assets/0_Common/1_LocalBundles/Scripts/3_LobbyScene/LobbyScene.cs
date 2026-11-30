using System.Collections.Generic;
using KGSHLib;
using UnityEngine.SceneManagement;
using UnityEngine;



public class LobbyScene : Singleton<LobbyScene>
{   
    protected LobbyScene() { }

    [Header("[컨트롤러]")]
    [Space(10f)]
    /// <summary>
    /// 카메라 컨트롤
    /// </summary>
    public HLobbyCamCtrl lobbyCameraCtrl;

    
    private void Awake()
    {
        GotoLogoScene();
    }


    void Start()
    {
        Initialized();
    }

    void Update()
    {
        
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Destroy();
    }


    //[사용자 정의 함수]==================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    

    /// <summary>
    /// 클래스 초기화함수
    /// 선언은 Start()에서 선언해주세요!
    /// </summary>
    public void Initialized()
    {
        if (FindFirstObjectByType<HDungeonStageSelectHUD>() == null)
        {
            gameObject.AddComponent<HDungeonStageSelectHUD>();
        }
    }


    /// <summary>
    /// 로고씬으로 이동합니다 (빌드 환경에서만 강제).
    /// </summary>
    private void GotoLogoScene()
    {
#if !UNITY_EDITOR
        if (GameObject.Find("HGameInstance") == null && Application.CanStreamedLevelBeLoaded("1_LogoScene"))
            SceneManager.LoadScene("1_LogoScene");
#endif
    }

    public void Destroy()
    {
        

    }

    //[버튼 정의 함수]======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    public void GotoGameSceneBtn()
    {
        HSoundMng.PlayButtonClick();
        
        // [리뉴얼] 게임 씬을 5_RenewGameScene으로 (이름은 HRenewSceneNames에서 관리)
        HSceneLoadingOverlay.LoadScene(HRenewSceneNames.GameScene);
    }

    public void ExitBtn()
    {
        HSoundMng.PlayButtonClick();
        
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
