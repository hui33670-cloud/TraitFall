using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// GameSoundMng 예제 HUD. 마스터 / 배경음 / 효과음 슬라이더와 재생 버튼을 묶습니다.
/// </summary>
public class GameSoundMngExampleHud : MonoBehaviour
{
    [Header("[슬라이더]")]
    [Space(10f)]
    public Slider masterSlider;
    public Slider bgmSlider;
    public Slider sfxSlider;

    [Header("[실제 출력]")]
    [Space(10f)]
    public TMP_Text masterValueText;
    public TMP_Text bgmValueText;
    public TMP_Text sfxValueText;

    [Header("[버튼]")]
    [Space(10f)]
    public Button playBgmButton;
    public Button pauseBgmButton;
    public Button resumeBgmButton;
    public Button stopBgmButton;
    public Button playSfxButton;

    private bool _isApplyingSlider;

    /// <summary>시작 시 슬라이더·버튼을 매니저에 연결합니다.</summary>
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

    /// <summary>버튼/슬라이더를 묶고 저장값을 화면에 맞춥니다.</summary>
    public void Initialized()
    {
        BindButtons();
        BindSliders();
        ApplySliderValuesFromManager();
        RefreshValueTexts();
    }

    /// <summary>버튼·슬라이더 리스너를 제거합니다.</summary>
    public void Destroy()
    {
        UnbindButtons();
        UnbindSliders();
    }

    /// <summary>BGM/SFX 버튼을 Play/Pause/Resume/Stop 에 연결합니다.</summary>
    void BindButtons()
    {
        if (playBgmButton != null)
            playBgmButton.onClick.AddListener(OnPlayBgmClicked);
        if (pauseBgmButton != null)
            pauseBgmButton.onClick.AddListener(OnPauseBgmClicked);
        if (resumeBgmButton != null)
            resumeBgmButton.onClick.AddListener(OnResumeBgmClicked);
        if (stopBgmButton != null)
            stopBgmButton.onClick.AddListener(OnStopBgmClicked);
        if (playSfxButton != null)
            playSfxButton.onClick.AddListener(OnPlaySfxClicked);
    }

    /// <summary>버튼 클릭 리스너를 뗍니다.</summary>
    void UnbindButtons()
    {
        if (playBgmButton != null)
            playBgmButton.onClick.RemoveListener(OnPlayBgmClicked);
        if (pauseBgmButton != null)
            pauseBgmButton.onClick.RemoveListener(OnPauseBgmClicked);
        if (resumeBgmButton != null)
            resumeBgmButton.onClick.RemoveListener(OnResumeBgmClicked);
        if (stopBgmButton != null)
            stopBgmButton.onClick.RemoveListener(OnStopBgmClicked);
        if (playSfxButton != null)
            playSfxButton.onClick.RemoveListener(OnPlaySfxClicked);
    }

    /// <summary>마스터 / BGM / SFX 슬라이더를 연결합니다.</summary>
    void BindSliders()
    {
        if (masterSlider != null)
            masterSlider.onValueChanged.AddListener(OnMasterChanged);
        if (bgmSlider != null)
            bgmSlider.onValueChanged.AddListener(OnBgmChanged);
        if (sfxSlider != null)
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
    }

    /// <summary>슬라이더 변경 리스너를 뗍니다.</summary>
    void UnbindSliders()
    {
        if (masterSlider != null)
            masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
        if (bgmSlider != null)
            bgmSlider.onValueChanged.RemoveListener(OnBgmChanged);
        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    /// <summary>매니저에 저장된 볼륨을 슬라이더에 넣습니다.</summary>
    void ApplySliderValuesFromManager()
    {
        if (GameSoundMngExample.I == null)
            return;

        _isApplyingSlider = true;
        if (masterSlider != null)
            masterSlider.value = GameSoundMngExample.I.GetMasterVolume();
        if (bgmSlider != null)
            bgmSlider.value = GameSoundMngExample.I.GetStoredBgmVolume();
        if (sfxSlider != null)
            sfxSlider.value = GameSoundMngExample.I.GetStoredSfxVolume();
        _isApplyingSlider = false;
    }

    /// <summary>저장값과 마스터×채널 실제 출력을 라벨에 씁니다.</summary>
    void RefreshValueTexts()
    {
        if (GameSoundMngExample.I == null)
            return;

        float master = GameSoundMngExample.I.GetMasterVolume();
        float bgm = GameSoundMngExample.I.GetStoredBgmVolume();
        float sfx = GameSoundMngExample.I.GetStoredSfxVolume();
        float effectiveBgm = GameSoundMngExample.I.GetEffectiveBgm();
        float effectiveSfx = GameSoundMngExample.I.GetEffectiveSfx();

        if (masterValueText != null)
            masterValueText.text = $"저장 {master:0.00}";
        if (bgmValueText != null)
            bgmValueText.text = $"저장 {bgm:0.00} / 실제 {effectiveBgm:0.00}";
        if (sfxValueText != null)
            sfxValueText.text = $"저장 {sfx:0.00} / 실제 {effectiveSfx:0.00}";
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

    /// <summary>BGM 재생을 요청합니다.</summary>
    public void OnPlayBgmClicked()
    {
        if (GameSoundMngExample.I != null)
            GameSoundMngExample.I.PlayBgm();
    }

    /// <summary>BGM 일시정지를 요청합니다.</summary>
    public void OnPauseBgmClicked()
    {
        if (GameSoundMngExample.I != null)
            GameSoundMngExample.I.PauseBgm();
    }

    /// <summary>멈춘 BGM 이어 재생을 요청합니다.</summary>
    public void OnResumeBgmClicked()
    {
        if (GameSoundMngExample.I != null)
            GameSoundMngExample.I.ResumeBgm();
    }

    /// <summary>BGM 정지를 요청합니다.</summary>
    public void OnStopBgmClicked()
    {
        if (GameSoundMngExample.I != null)
            GameSoundMngExample.I.StopBgm();
    }

    /// <summary>효과음 한 번 재생을 요청합니다.</summary>
    public void OnPlaySfxClicked()
    {
        if (GameSoundMngExample.I != null)
            GameSoundMngExample.I.PlaySfx();
    }

    /// <summary>마스터 볼륨을 바꾸고 실제 출력 라벨을 갱신합니다.</summary>
    public void OnMasterChanged(float value)
    {
        if (_isApplyingSlider || GameSoundMngExample.I == null)
            return;

        GameSoundMngExample.I.SetMasterVolume(value);
        RefreshValueTexts();
    }

    /// <summary>BGM 슬라이더 값을 저장하고 라벨을 갱신합니다.</summary>
    public void OnBgmChanged(float value)
    {
        if (_isApplyingSlider || GameSoundMngExample.I == null)
            return;

        GameSoundMngExample.I.SetVolume(value, true);
        RefreshValueTexts();
    }

    /// <summary>SFX 슬라이더 값을 저장하고 라벨을 갱신합니다.</summary>
    public void OnSfxChanged(float value)
    {
        if (_isApplyingSlider || GameSoundMngExample.I == null)
            return;

        GameSoundMngExample.I.SetVolume(value, false);
        RefreshValueTexts();
    }
}
