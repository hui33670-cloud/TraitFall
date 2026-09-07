using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SingleState HUD. 방 전환과 히스토리 뒤/앞을 묶습니다.
/// </summary>
public class SingleStateExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text currentText;
    public TMP_Text historyText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button idleButton;
    public Button playButton;
    public Button resultButton;
    public Button backButton;
    public Button forwardButton;

    /// <summary>시작 시 방 버튼과 히스토리 버튼을 연결합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>지금 방과 히스토리, 뒤/앞 가능 여부를 갱신합니다.</summary>
    void Update()
    {
        RefreshTexts();
        RefreshButtons();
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

    /// <summary>대기/플레이/결과/뒤/앞 버튼을 묶고 첫 표시를 맞춥니다.</summary>
    public void Initialized()
    {
        if (idleButton != null)
            idleButton.onClick.AddListener(OnIdleClicked);
        if (playButton != null)
            playButton.onClick.AddListener(OnPlayClicked);
        if (resultButton != null)
            resultButton.onClick.AddListener(OnResultClicked);
        if (backButton != null)
            backButton.onClick.AddListener(OnBackClicked);
        if (forwardButton != null)
            forwardButton.onClick.AddListener(OnForwardClicked);

        RefreshTexts();
        RefreshButtons();
    }

    /// <summary>방·히스토리 버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (idleButton != null)
            idleButton.onClick.RemoveListener(OnIdleClicked);
        if (playButton != null)
            playButton.onClick.RemoveListener(OnPlayClicked);
        if (resultButton != null)
            resultButton.onClick.RemoveListener(OnResultClicked);
        if (backButton != null)
            backButton.onClick.RemoveListener(OnBackClicked);
        if (forwardButton != null)
            forwardButton.onClick.RemoveListener(OnForwardClicked);
    }

    /// <summary>지금 방 이름과 히스토리 문자열을 라벨에 씁니다.</summary>
    void RefreshTexts()
    {
        if (SingleStateExample.I == null)
            return;

        if (currentText != null)
            currentText.text = "지금 = " + SingleStateExample.I.GetCurrentRoomLabel();
        if (historyText != null)
            historyText.text = SingleStateExample.I.GetHistoryLabel();
    }

    /// <summary>뒤로/앞으로 갈 수 있을 때만 버튼을 켭니다.</summary>
    void RefreshButtons()
    {
        if (SingleStateExample.I == null)
            return;

        if (backButton != null)
            backButton.interactable = SingleStateExample.I.CanBack;
        if (forwardButton != null)
            forwardButton.interactable = SingleStateExample.I.CanForward;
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

    /// <summary>대기 방으로 전환합니다.</summary>
    public void OnIdleClicked()
    {
        if (SingleStateExample.I != null)
            SingleStateExample.I.GoIdle();
    }

    /// <summary>플레이 방으로 전환합니다.</summary>
    public void OnPlayClicked()
    {
        if (SingleStateExample.I != null)
            SingleStateExample.I.GoPlay();
    }

    /// <summary>결과 방으로 전환합니다.</summary>
    public void OnResultClicked()
    {
        if (SingleStateExample.I != null)
            SingleStateExample.I.GoResult();
    }

    /// <summary>히스토리에서 한 칸 전으로 갑니다. 쌓지 않습니다.</summary>
    public void OnBackClicked()
    {
        if (SingleStateExample.I != null)
            SingleStateExample.I.Back();
    }

    /// <summary>히스토리에서 한 칸 다음으로 갑니다. 쌓지 않습니다.</summary>
    public void OnForwardClicked()
    {
        if (SingleStateExample.I != null)
            SingleStateExample.I.Forward();
    }
}
