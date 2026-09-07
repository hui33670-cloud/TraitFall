using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fps 예제 HUD. 설명과 부하 켜기/끄기를 묶습니다. 시안색 숫자는 DLL Fps OnGUI 입니다.
/// </summary>
public class FpsExampleHud : MonoBehaviour
{
    [Header("[표시]")]
    [Space(10f)]
    public TMP_Text helpText;
    public TMP_Text loadText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button heavyOnButton;
    public Button heavyOffButton;

    /// <summary>시작 시 설명과 부하 버튼을 연결합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>현재 부하 루프 횟수를 라벨에 씁니다.</summary>
    void Update()
    {
        RefreshLoadText();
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

    /// <summary>부하 켜기/끄기 버튼을 묶고 안내 문구를 넣습니다.</summary>
    public void Initialized()
    {
        if (heavyOnButton != null)
            heavyOnButton.onClick.AddListener(OnHeavyOnClicked);
        if (heavyOffButton != null)
            heavyOffButton.onClick.AddListener(OnHeavyOffClicked);

        if (helpText != null)
            helpText.text = "위 시안색 숫자가 DLL Fps 입니다. 최저값은 1초마다 다시 잽니다.";
        RefreshLoadText();
    }

    /// <summary>부하 버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (heavyOnButton != null)
            heavyOnButton.onClick.RemoveListener(OnHeavyOnClicked);
        if (heavyOffButton != null)
            heavyOffButton.onClick.RemoveListener(OnHeavyOffClicked);
    }

    /// <summary>지금 도는 부하 루프 횟수를 표시합니다.</summary>
    void RefreshLoadText()
    {
        var fpsExample = FindFirstObjectByType<FpsExample>();
        if (loadText == null || fpsExample == null)
            return;

        loadText.text = "부하 루프 = " + fpsExample.busyLoopCount;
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

    /// <summary>부하를 켜 FPS 가 내려가게 합니다.</summary>
    public void OnHeavyOnClicked()
    {
        var fpsExample = FindFirstObjectByType<FpsExample>();
        if (fpsExample != null)
            fpsExample.SetHeavyLoad(true);
    }

    /// <summary>부하를 끄고 루프를 멈춥니다.</summary>
    public void OnHeavyOffClicked()
    {
        var fpsExample = FindFirstObjectByType<FpsExample>();
        if (fpsExample != null)
            fpsExample.SetHeavyLoad(false);
    }
}
