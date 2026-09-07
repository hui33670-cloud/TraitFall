using UnityEngine;
using KGSHLib;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using System;
using Random = UnityEngine.Random;


public class GameScene : Singleton<GameScene>
{
    protected GameScene() { }
    
    [Header("[조이스틱]")]
    public HJoyStick leftJoystick;

    // /// <summary>
    // /// 입력 타입
    // /// </summary>
    // public E_CONTROL controlType;

    /// <summary>
    /// 카메라 컨트롤
    /// </summary>
    //public HCameraCtrl cameraCtrl;



    private void Awake()
    {
        GotoLogoScene();
    }

    private void Start()
    {
        AutoJoystickOnoff();

        Vector3 position = Vector3.zero;
        
        position.x = Random.Range(-5f, 5f);
        position.z = Random.Range(-5f, 5f);
        
        
    }

    void Update()
    {

    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        //DestroyAll();
    }

    /// <summary>
    /// TRUE 면 앱 잠시 내리기
    /// FALSE 면 앱 다시 열기
    /// 앱을 잠시 내리면 서버에서 연결을 끊어야 합니다.
    /// </summary>
    /// <param name="flag"></param>
    void OnApplicationPause(bool flag)
    {
        // 플랫폼이 안드로이드일 때는 연결을 끊습니다.
        if (Application.platform == RuntimePlatform.Android ||
            Application.platform == RuntimePlatform.IPhonePlayer ||
            Application.platform == RuntimePlatform.WebGLPlayer)
        {
            //GotoLobbySceneBtn();
        }
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================



    
    /// <summary>
    /// 로고씬으로 이동합니다.
    /// </summary>
    private void GotoLogoScene()
    {
        if (GameObject.Find("HGameInstance") == null)
            SceneManager.LoadScene("1_LogoScene");
    }


    /// <summary>
    /// 조이스틱 OnOff
    /// </summary>
    private void AutoJoystickOnoff()
    {
        switch(HGameInstance.I.controlType)
        {
            case E_CONTROL.JOYSTICK:
                leftJoystick.transform.parent.gameObject.SetActive(true);
                break;
            case E_CONTROL.KEYBOARD:
                leftJoystick.transform.parent.gameObject.SetActive(false);
                break;
        }        
    }

    
    //[버튼 정의 함수]====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    public void GotoLobbySceneBtn()
    {
        // 사운드 출력
        HSoundMng.I.Play("3 EatBullet");
        
        SceneManager.LoadScene("3_LobbyScene");
    }
}
