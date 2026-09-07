using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zip 예제 HUD. 원문/압축 크기와 왕복 결과를 보여 줍니다.
/// </summary>
public class ZipExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text rawCountText;
    public TMP_Text zippedCountText;
    public TMP_Text matchText;
    public TMP_Text restoredText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button compressButton;

    /// <summary>시작 시 압축 버튼과 결과 라벨을 연결합니다.</summary>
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

    /// <summary>압축 버튼을 묶고 첫 결과를 그립니다.</summary>
    public void Initialized()
    {
        if (compressButton != null)
            compressButton.onClick.AddListener(OnCompressClicked);
        RefreshTexts();
    }

    /// <summary>압축 버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (compressButton != null)
            compressButton.onClick.RemoveListener(OnCompressClicked);
    }

    /// <summary>원문/압축 바이트와 왕복 결과를 라벨에 씁니다.</summary>
    void RefreshTexts()
    {
        var zipExample = FindFirstObjectByType<ZipExample>();
        if (zipExample == null)
            return;

        if (rawCountText != null)
            rawCountText.text = "원문 바이트 = " + zipExample.rawByteCount;
        if (zippedCountText != null)
            zippedCountText.text = "압축 바이트 = " + zipExample.zippedByteCount;
        if (matchText != null)
            matchText.text = "왕복 일치 = " + (zipExample.isRoundTripSame ? "예" : "아니오");
        if (restoredText != null)
            restoredText.text = "복원 = " + zipExample.restoredText;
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

    /// <summary>샘플을 다시 압축하고 화면을 갱신합니다.</summary>
    public void OnCompressClicked()
    {
        var zipExample = FindFirstObjectByType<ZipExample>();
        if (zipExample == null)
            return;

        zipExample.CompressSample();
        RefreshTexts();
    }
}
