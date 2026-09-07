using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SecurityMng 예제 HUD. 평문/암호문/복원 결과를 보여 줍니다.
/// </summary>
public class SecurityMngExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text helpText;
    public TMP_Text plainText;
    public TMP_Text cipherText;
    public TMP_Text restoredText;
    public TMP_Text matchText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button encryptButton;

    /// <summary>시작 시 암호화 버튼과 결과 라벨을 연결합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>파괴 시 버튼 리스너를 뗍니다.</summary>
    void OnDestroy()
    {
        Destroy();
    }

    //[사용자 정의 함수]=====================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>암호화 버튼을 묶고 안내와 첫 결과를 그립니다.</summary>
    public void Initialized()
    {
        if (encryptButton != null)
            encryptButton.onClick.AddListener(OnEncryptClicked);
        if (helpText != null)
            helpText.text = "문자열 AES. int 전용/0~255 제한 없음.";
        RefreshTexts();
    }

    /// <summary>암호화 버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (encryptButton != null)
            encryptButton.onClick.RemoveListener(OnEncryptClicked);
    }

    /// <summary>평문 / 암호문 / 복원 / 왕복 일치를 라벨에 씁니다.</summary>
    void RefreshTexts()
    {
        if (SecurityMngExample.I == null)
            return;

        var security = SecurityMngExample.I;
        if (plainText != null)
            plainText.text = "평문 = " + security.plainText;
        if (cipherText != null)
            cipherText.text = "암호문 = " + security.cipherText;
        if (restoredText != null)
            restoredText.text = "복원 = " + security.restoredText;
        if (matchText != null)
            matchText.text = "왕복 일치 = " + (security.isRoundTripSame ? "예" : "아니오");
    }

    //[오버라이드 함수]======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================


    //[버튼 정의 함수]=======================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================
    //====================================================================================

    /// <summary>샘플을 다시 암호화하고 화면을 갱신합니다.</summary>
    public void OnEncryptClicked()
    {
        if (SecurityMngExample.I == null)
            return;

        SecurityMngExample.I.EncryptSample();
        RefreshTexts();
    }
}
