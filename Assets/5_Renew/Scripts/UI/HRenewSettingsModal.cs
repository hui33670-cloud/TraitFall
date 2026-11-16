using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 인게임 설정(일시정지) 메뉴. PF_R_SettingsModal 프리팹 루트에 붙이고 UIRoot의 NormalField 0에 둡니다.
///
/// 기존 HDungeonSettingsModal(코드로 창 생성)의 인게임 기능을 새로 구현합니다.
/// - 사운드: 배경음악/효과음 볼륨 슬라이더, 켜기/음소거 버튼 (HSoundMng 사용)
/// - 버튼: 계속하기 / 다시 도전 / 타이틀로(확인 메시지 박스 후 이동)
/// UICardInventoryHUD.OpenSettingsMenu()가 이 창이 있으면 이 창을, 없으면(로비 등) 기존 창을 엽니다.
/// ESC 열기/닫기는 UICardInventoryHUD가 처리합니다.
/// 모든 표시 요소는 인스펙터에서 연결하고, 버튼 이벤트는 코드에서 연결합니다. TMP 리치텍스트는 쓰지 않습니다.
/// </summary>
public class HRenewSettingsModal : MonoBehaviour
{
    private const string MutedLabel = "음소거";
    private const string OnLabel = "켜짐";
    private const string ExitConfirmMessage = "타이틀로 나갈까요?\n\n이번 도전의 시간과 추락 기록은 저장되지 않습니다.";
    private const string ExitConfirmLabel = "나가기";

    public static HRenewSettingsModal I { get; private set; }

    /// <summary>리뉴얼 설정 창이 열려 있는지.</summary>
    public static bool IsOpen => I != null && I._modalRoot != null && I._modalRoot.activeSelf;

    [Header("창")]
    [Tooltip("딤 배경 + 창 전체 (열고 닫을 때 켜고 끔)")]
    [SerializeField] private GameObject _modalRoot;
    [SerializeField] private Button _closeButton;

    [Header("배경음악")]
    [SerializeField] private Slider _bgmSlider;
    [SerializeField] private TextMeshProUGUI _bgmValueText;
    [SerializeField] private Button _bgmMuteButton;
    [SerializeField] private Image _bgmMuteImage;
    [SerializeField] private TextMeshProUGUI _bgmMuteText;

    [Header("효과음")]
    [SerializeField] private Slider _sfxSlider;
    [SerializeField] private TextMeshProUGUI _sfxValueText;
    [SerializeField] private Button _sfxMuteButton;
    [SerializeField] private Image _sfxMuteImage;
    [SerializeField] private TextMeshProUGUI _sfxMuteText;

    [Header("행동 버튼")]
    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _restartButton;
    [SerializeField] private Button _titleButton;

    [Header("색")]
    [SerializeField] private Color _valueColor = new Color32(253, 240, 214, 255);
    [SerializeField] private Color _mutedValueColor = new Color32(168, 151, 126, 255);
    [SerializeField] private Color _muteButtonOnColor = Color.white;
    [SerializeField] private Color _muteButtonMutedColor = new Color(1f, 0.55f, 0.48f, 1f);
    [SerializeField] private Color _muteTextOnColor = new Color32(60, 22, 30, 255);
    [SerializeField] private Color _muteTextMutedColor = new Color32(90, 20, 20, 255);

    private Action _onResume;
    private Action _onRestart;
    private Action _onExitToTitle;

    /// <summary>창을 엽니다. 리뉴얼 창이 씬에 없으면 false를 돌려줍니다(호출부가 기존 창으로 대체).</summary>
    public static bool Open(Action onResume, Action onRestart, Action onExitToTitle)
    {
        if (I == null) return false;
        I.OpenInternal(onResume, onRestart, onExitToTitle);
        return true;
    }

    /// <summary>열려 있으면 닫습니다.</summary>
    public static void Close()
    {
        if (IsOpen) I.CloseInternal(true);
    }

    private void Awake()
    {
        I = this;

        if (_closeButton != null) _closeButton.onClick.AddListener(OnClickResume);
        if (_resumeButton != null) _resumeButton.onClick.AddListener(OnClickResume);
        if (_restartButton != null) _restartButton.gameObject.SetActive(false);
        if (_titleButton != null) _titleButton.onClick.AddListener(OnClickTitle);
        if (_bgmMuteButton != null) _bgmMuteButton.onClick.AddListener(OnClickBgmMute);
        if (_sfxMuteButton != null) _sfxMuteButton.onClick.AddListener(OnClickSfxMute);
        if (_bgmSlider != null) _bgmSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
        if (_sfxSlider != null) _sfxSlider.onValueChanged.AddListener(OnSfxVolumeChanged);

        if (_modalRoot != null) _modalRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;

        if (_closeButton != null) _closeButton.onClick.RemoveListener(OnClickResume);
        if (_resumeButton != null) _resumeButton.onClick.RemoveListener(OnClickResume);
        if (_restartButton != null) _restartButton.onClick.RemoveListener(OnClickRestart);
        if (_titleButton != null) _titleButton.onClick.RemoveListener(OnClickTitle);
        if (_bgmMuteButton != null) _bgmMuteButton.onClick.RemoveListener(OnClickBgmMute);
        if (_sfxMuteButton != null) _sfxMuteButton.onClick.RemoveListener(OnClickSfxMute);
        if (_bgmSlider != null) _bgmSlider.onValueChanged.RemoveListener(OnBgmVolumeChanged);
        if (_sfxSlider != null) _sfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
    }

    private void OpenInternal(Action onResume, Action onRestart, Action onExitToTitle)
    {
        _onResume = onResume;
        _onRestart = onRestart;
        _onExitToTitle = onExitToTitle;

        _modalRoot.SetActive(true);
        transform.SetAsLastSibling();
        SyncFromSoundManager();
        if (HSoundMng.I != null) HSoundMng.PlayEffect(SoundClipNames.Open);
    }

    private void CloseInternal(bool isPlayingSound)
    {
        _modalRoot.SetActive(false);
        if (isPlayingSound) HSoundMng.PlayButtonClick();
    }

    // ------------------------------------------------------------------ buttons

    private void OnClickResume()
    {
        CloseInternal(true);
        _onResume?.Invoke();
    }

    private void OnClickRestart()
    {
        CloseInternal(true);
        _onRestart?.Invoke();
    }

    private void OnClickTitle()
    {
        HSoundMng.PlayButtonClick();
        // 진행 중인 기록이 사라지므로 메시지 박스로 한 번 더 확인 (메시지 박스를 띄울 수 없으면 바로 이동)
        if (!UIMng.ShowConfirm(ExitConfirmMessage, ExitToTitle, confirmLabel: ExitConfirmLabel))
            ExitToTitle();
    }

    private void ExitToTitle()
    {
        CloseInternal(false);
        _onExitToTitle?.Invoke();
    }

    // ------------------------------------------------------------------ sound

    private void OnClickBgmMute()
    {
        HSoundMng.SetBgmMute(!HSoundMng.IsBgmMuted());
        HSoundMng.PlayButtonClick();
        RefreshSoundLabels();
    }

    private void OnClickSfxMute()
    {
        HSoundMng.SetSfxMute(!HSoundMng.IsSfxMuted());
        HSoundMng.PlayButtonClick();
        RefreshSoundLabels();
    }

    private void OnBgmVolumeChanged(float volume)
    {
        HSoundMng.SetBgmVolume(volume);
        RefreshSoundLabels();
    }

    private void OnSfxVolumeChanged(float volume)
    {
        HSoundMng.SetSfxVolume(volume);
        RefreshSoundLabels();
    }

    private void SyncFromSoundManager()
    {
        RefreshSoundLabels();
    }

    private void RefreshSoundLabels()
    {
        ApplySoundRow(_bgmSlider, HSoundMng.GetBgmVolume(), HSoundMng.IsBgmMuted(), _bgmValueText, _bgmMuteImage, _bgmMuteText);
        ApplySoundRow(_sfxSlider, HSoundMng.GetSfxVolume(), HSoundMng.IsSfxMuted(), _sfxValueText, _sfxMuteImage, _sfxMuteText);
    }

    private void ApplySoundRow(Slider slider, float volume, bool isMuted, TextMeshProUGUI valueText, Image muteImage, TextMeshProUGUI muteText)
    {
        if (slider != null)
            slider.SetValueWithoutNotify(isMuted ? 0f : volume);

        if (valueText != null)
        {
            if (isMuted) valueText.text = MutedLabel;
            else valueText.SetText("{0}%", Mathf.RoundToInt(volume * 100f));
            valueText.color = isMuted ? _mutedValueColor : _valueColor;
        }
        if (muteImage != null)
        {
            Color targetColor = isMuted ? _muteButtonMutedColor : _muteButtonOnColor;
            muteImage.color = targetColor;
            var uiBtn = muteImage.GetComponent<HDungeonUIButton>();
            if (uiBtn != null) uiBtn.SetNormalColor(targetColor);
        }
        if (muteText != null)
        {
            muteText.text = isMuted ? MutedLabel : OnLabel;
            muteText.color = isMuted ? _muteTextMutedColor : _muteTextOnColor;
        }
    }
}
