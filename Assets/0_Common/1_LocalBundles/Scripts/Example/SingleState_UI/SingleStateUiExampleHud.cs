using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SingleState_UI HUD. 홈/가방/상점 탭과 지금 화면 안내를 묶습니다.
/// </summary>
public class SingleStateUiExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text currentText;
    public TMP_Text hintText;

    [Header("[탭]")]
    [Space(10f)]
    public Button homeButton;
    public Button bagButton;
    public Button shopButton;

    private Color _idleTabColor = new Color(0.16f, 0.18f, 0.22f, 1f);
    private Color _selectedTabColor = new Color(0.28f, 0.48f, 0.85f, 1f);

    /// <summary>시작 시 탭 버튼을 연결합니다.</summary>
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

    /// <summary>홈/가방/상점 버튼을 묶고 첫 표시를 맞춥니다.</summary>
    public void Initialized()
    {
        if (homeButton != null)
            homeButton.onClick.AddListener(OnHomeClicked);
        if (bagButton != null)
            bagButton.onClick.AddListener(OnBagClicked);
        if (shopButton != null)
            shopButton.onClick.AddListener(OnShopClicked);

        RefreshTexts();
        RefreshTabs();
    }

    /// <summary>탭 버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (homeButton != null)
            homeButton.onClick.RemoveListener(OnHomeClicked);
        if (bagButton != null)
            bagButton.onClick.RemoveListener(OnBagClicked);
        if (shopButton != null)
            shopButton.onClick.RemoveListener(OnShopClicked);
    }

    /// <summary>지금 화면 이름과 힌트를 라벨에 씁니다.</summary>
    void RefreshTexts()
    {
        if (SingleStateUiExample.I == null)
            return;

        if (currentText != null)
            currentText.text = "지금 = " + SingleStateUiExample.I.GetCurrentStateLabel();
        if (hintText != null)
            hintText.text = SingleStateUiExample.I.GetCurrentStateHint();
    }

    /// <summary>켜진 화면 탭만 밝은 색으로 맞춥니다.</summary>
    void RefreshTabs()
    {
        if (SingleStateUiExample.I == null)
            return;

        var current = SingleStateUiExample.I.GetCurrentState();
        ApplyTabColor(homeButton, current is HomeState);
        ApplyTabColor(bagButton, current is BagState);
        ApplyTabColor(shopButton, current is ShopState);
    }

    /// <summary>탭 배경색을 선택 여부에 맞게 바꿉니다.</summary>
    void ApplyTabColor(Button button, bool isSelected)
    {
        if (button == null)
            return;

        var image = button.image;
        if (image == null)
            return;

        image.color = isSelected ? _selectedTabColor : _idleTabColor;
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

    /// <summary>홈 화면으로 전환합니다.</summary>
    public void OnHomeClicked()
    {
        if (SingleStateUiExample.I != null)
            SingleStateUiExample.I.GoHome();
        RefreshTexts();
        RefreshTabs();
    }

    /// <summary>가방 화면으로 전환합니다.</summary>
    public void OnBagClicked()
    {
        if (SingleStateUiExample.I != null)
            SingleStateUiExample.I.GoBag();
        RefreshTexts();
        RefreshTabs();
    }

    /// <summary>상점 화면으로 전환합니다.</summary>
    public void OnShopClicked()
    {
        if (SingleStateUiExample.I != null)
            SingleStateUiExample.I.GoShop();
        RefreshTexts();
        RefreshTabs();
    }
}
