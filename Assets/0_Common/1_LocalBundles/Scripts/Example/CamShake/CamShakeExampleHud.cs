using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CamShake 예제 HUD. 프로그레스 바로 세기를 맞춘 뒤 셰이크 버튼을 묶습니다.
/// </summary>
public class CamShakeExampleHud : MonoBehaviour
{
    [Header("[슬라이더]")]
    [Space(10f)]
    public Slider amountSlider;

    [Header("[실제 출력]")]
    [Space(10f)]
    public TMP_Text amountValueText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button shakeButton;

    private bool _isApplyingSlider;

    /// <summary>시작 시 슬라이더와 셰이크 버튼을 연결합니다.</summary>
    void Start()
    {
        Initialized();
    }

    /// <summary>파괴 시 리스너를 뗍니다.</summary>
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

    /// <summary>세기 슬라이더와 셰이크 버튼을 묶고 첫 값을 맞춥니다.</summary>
    public void Initialized()
    {
        if (shakeButton != null)
            shakeButton.onClick.AddListener(OnShakeClicked);
        if (amountSlider != null)
            amountSlider.onValueChanged.AddListener(OnAmountChanged);

        ApplySliderValueFromExample();
        RefreshValueText();
    }

    /// <summary>슬라이더·버튼 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        if (shakeButton != null)
            shakeButton.onClick.RemoveListener(OnShakeClicked);
        if (amountSlider != null)
            amountSlider.onValueChanged.RemoveListener(OnAmountChanged);
    }

    /// <summary>예제에 저장된 세기를 슬라이더에 넣습니다.</summary>
    void ApplySliderValueFromExample()
    {
        var camShakeExample = FindFirstObjectByType<CamShakeExample>();
        if (camShakeExample == null || amountSlider == null)
            return;

        _isApplyingSlider = true;
        amountSlider.value = camShakeExample.GetAmount();
        _isApplyingSlider = false;
    }

    /// <summary>현재 세기를 라벨에 씁니다.</summary>
    void RefreshValueText()
    {
        var camShakeExample = FindFirstObjectByType<CamShakeExample>();
        if (amountValueText == null)
            return;

        float amount = camShakeExample != null ? camShakeExample.GetAmount() : 0f;
        amountValueText.text = $"세기 {amount:0.00}";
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

    /// <summary>맞춰 둔 세기로 셰이크를 요청합니다.</summary>
    public void OnShakeClicked()
    {
        var camShakeExample = FindFirstObjectByType<CamShakeExample>();
        if (camShakeExample != null)
            camShakeExample.Shake();
    }

    /// <summary>슬라이더 세기를 예제에 저장하고 라벨을 갱신합니다.</summary>
    public void OnAmountChanged(float value)
    {
        if (_isApplyingSlider)
            return;

        var camShakeExample = FindFirstObjectByType<CamShakeExample>();
        if (camShakeExample == null)
            return;

        camShakeExample.SetAmount(value);
        RefreshValueText();
    }
}
