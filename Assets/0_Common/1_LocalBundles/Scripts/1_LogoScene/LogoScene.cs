using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using KGSHLib;

public class LogoScene : Singleton<LogoScene>
{
    /// <summary>
    /// 테이블 로딩 진행률 표시 바. Canvas/SafeAreaPanel/Loading Bar Yellow 할당.
    /// </summary>
    [SerializeField] private Image _imgProgress;
    [SerializeField] private TextMeshProUGUI _loadingText;

    private void Awake()
    {
        GotoLogoScene();
    }

    private async void Start()
    {
        //!< 테이블 로딩이 끝날 때까지 기다린다.
        await TableMng.LoadAllAsync(OnTableLoadProgress);
        //!< 테이블 로딩이 끝나면 바로 로그인씬으로 이동한다.
        GoToLoginScene();
    }

    void OnTableLoadProgress(TableLoadProgress progress)
    {
        SetLoadingBar(progress);
    }

    void SetLoadingBar(TableLoadProgress progress)
    {
        if(_imgProgress != null)
            _imgProgress.fillAmount = progress.Percent;

        if (_loadingText != null)
            _loadingText.text = $"{progress.alias} {progress.Percent * 100f:F0}% [{progress.currentIndex}/{progress.totalCount}]";
    }


    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    public void GoToLoginScene()
    {
        SceneManager.LoadScene("2_LoginScene");
    }


    /// <summary>
    /// 로고씬으로 이동합니다.
    /// </summary>
    private void GotoLogoScene()
    {
        if (GameObject.Find("HGameInstance") == null)
            SceneManager.LoadScene("1_LogoScene");
    }


    public void OnNetworkState()
    {

    }


}
