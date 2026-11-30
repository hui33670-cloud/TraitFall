using System;
using DG.Tweening;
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
    private const string OffLabel = "꺼짐";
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

    [Header("초보자 추천 배치")]
    [SerializeField] private Button _beginnerGuideToggleButton;
    [SerializeField] private Image _beginnerGuideToggleImage;
    [SerializeField] private TextMeshProUGUI _beginnerGuideToggleText;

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

    private const string FocusFrameResourcePath = "UI/Tutorial/Tut_FocusFrame_Card";
    private const string PointerArrowResourcePath = "UI/Tutorial/Tut_PointerArrow";

    internal sealed class BeginnerGuideHighlightState
    {
        public GameObject rootObject;
        public RectTransform focusRect;
        public Image focusImage;
        public RectTransform pulseRect;
        public Image pulseImage;
        public RectTransform arrowRect;
        public Image rowFocusImage;
        public Sequence pulseSequence;
    }

    private Action _onResume;
    private Action _onRestart;
    private Action _onExitToTitle;
    private BeginnerGuideHighlightState _beginnerGuideHighlight;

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

    /// <summary>초보자 추천 배치 토글 버튼 강조 연출을 켜거나 끕니다.</summary>
    public static void SetBeginnerGuideHighlight(bool isHighlighted)
    {
        if (I == null) return;
        ApplyBeginnerGuideHighlight(ref I._beginnerGuideHighlight, I._beginnerGuideToggleButton, isHighlighted);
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
        if (_beginnerGuideToggleButton != null) _beginnerGuideToggleButton.onClick.AddListener(OnClickBeginnerGuideToggle);
        HBeginnerGuideController.OnSettingChanged += OnBeginnerGuideSettingChanged;

        if (_modalRoot != null) _modalRoot.SetActive(false);
    }

    private void OnDisable()
    {
        StopBeginnerGuideHighlight(_beginnerGuideHighlight);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;

        CleanupBeginnerGuideHighlight(ref _beginnerGuideHighlight);
        HBeginnerGuideController.OnSettingChanged -= OnBeginnerGuideSettingChanged;

        if (_closeButton != null) _closeButton.onClick.RemoveListener(OnClickResume);
        if (_resumeButton != null) _resumeButton.onClick.RemoveListener(OnClickResume);
        if (_restartButton != null) _restartButton.onClick.RemoveListener(OnClickRestart);
        if (_titleButton != null) _titleButton.onClick.RemoveListener(OnClickTitle);
        if (_bgmMuteButton != null) _bgmMuteButton.onClick.RemoveListener(OnClickBgmMute);
        if (_sfxMuteButton != null) _sfxMuteButton.onClick.RemoveListener(OnClickSfxMute);
        if (_bgmSlider != null) _bgmSlider.onValueChanged.RemoveListener(OnBgmVolumeChanged);
        if (_sfxSlider != null) _sfxSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
        if (_beginnerGuideToggleButton != null) _beginnerGuideToggleButton.onClick.RemoveListener(OnClickBeginnerGuideToggle);
    }

    private void OpenInternal(Action onResume, Action onRestart, Action onExitToTitle)
    {
        _onResume = onResume;
        _onRestart = onRestart;
        _onExitToTitle = onExitToTitle;

        _modalRoot.SetActive(true);
        transform.SetAsLastSibling();
        StopBeginnerGuideHighlight(_beginnerGuideHighlight);
        SyncFromSoundManager();
        RefreshBeginnerGuideToggle();
        if (HSoundMng.I != null) HSoundMng.PlayEffect(SoundClipNames.Open);
    }

    private void CloseInternal(bool isPlayingSound)
    {
        StopBeginnerGuideHighlight(_beginnerGuideHighlight);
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

        string valueLabel = isMuted ? MutedLabel : $"{Mathf.RoundToInt(volume * 100f)}%";
        ApplyToggleRowVisuals(isInactive: isMuted, valueText, valueLabel, muteImage, muteText, isMuted ? MutedLabel : OnLabel);
    }

    // ------------------------------------------------------------------ beginner guide

    private void OnClickBeginnerGuideToggle()
    {
        bool nextEnabled = !HBeginnerGuideController.IsBeginnerGuideEnabled;
        HBeginnerGuideController.SetBeginnerGuideEnabled(nextEnabled);
        HSoundMng.PlayButtonClick();
        RefreshBeginnerGuideToggle();
    }

    private void OnBeginnerGuideSettingChanged(bool _)
    {
        RefreshBeginnerGuideToggle();
    }

    private void RefreshBeginnerGuideToggle()
    {
        bool isEnabled = HBeginnerGuideController.IsBeginnerGuideEnabled;
        string toggleLabel = isEnabled ? OnLabel : OffLabel;
        ApplyToggleRowVisuals(isInactive: !isEnabled, null, null, _beginnerGuideToggleImage, _beginnerGuideToggleText, toggleLabel);
    }

    private void ApplyToggleRowVisuals(
        bool isInactive,
        TextMeshProUGUI stateText,
        string stateLabel,
        Image toggleImage,
        TextMeshProUGUI toggleText,
        string toggleLabel)
    {
        if (stateText != null)
        {
            stateText.text = stateLabel;
            stateText.color = isInactive ? _mutedValueColor : _valueColor;
        }
        if (toggleImage != null)
        {
            Color targetColor = isInactive ? _muteButtonMutedColor : _muteButtonOnColor;
            toggleImage.color = targetColor;
            var uiBtn = toggleImage.GetComponent<HDungeonUIButton>();
            if (uiBtn != null) uiBtn.SetNormalColor(targetColor);
        }
        if (toggleText != null)
        {
            toggleText.text = toggleLabel;
            toggleText.color = isInactive ? _muteTextMutedColor : _muteTextOnColor;
        }
    }

    internal static void ApplyBeginnerGuideHighlight(ref BeginnerGuideHighlightState state, Button targetButton, bool isHighlighted)
    {
        if (!isHighlighted || targetButton == null)
        {
            StopBeginnerGuideHighlight(state);
            return;
        }

        if (state == null || state.rootObject == null)
            state = CreateBeginnerGuideHighlight(targetButton.transform);

        StopBeginnerGuideHighlight(state);
        state.rootObject.transform.SetAsLastSibling();
        state.rootObject.SetActive(true);

        if (state.focusRect != null)
        {
            state.focusRect.localScale = Vector3.one;
            state.focusRect.DOScale(1.06f, 0.62f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
        }
        if (state.focusImage != null)
        {
            state.focusImage.color = new Color(1f, 0.90f, 0.42f, 1f);
            state.focusImage.DOFade(0.68f, 0.62f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
        }
        if (state.rowFocusImage != null)
        {
            state.rowFocusImage.gameObject.SetActive(true);
            state.rowFocusImage.color = new Color(1f, 0.85f, 0.36f, 0.65f);
            state.rowFocusImage.DOFade(0.30f, 0.62f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
        }
        if (state.pulseRect != null && state.pulseImage != null)
        {
            BeginnerGuideHighlightState localState = state;
            localState.pulseRect.localScale = Vector3.one;
            localState.pulseImage.color = new Color(1f, 0.84f, 0.30f, 0.92f);
            localState.pulseSequence = DOTween.Sequence().SetLoops(-1).SetUpdate(true);
            localState.pulseSequence.AppendCallback(() =>
            {
                if (localState.pulseRect != null) localState.pulseRect.localScale = Vector3.one;
                if (localState.pulseImage != null) localState.pulseImage.color = new Color(1f, 0.84f, 0.30f, 0.92f);
            });
            localState.pulseSequence.Append(localState.pulseRect.DOScale(new Vector3(1.26f, 1.42f, 1f), 0.95f).SetEase(Ease.OutCubic));
            localState.pulseSequence.Join(localState.pulseImage.DOFade(0f, 0.95f).SetEase(Ease.OutQuad));
            localState.pulseSequence.AppendInterval(0.15f);
        }
        if (state.arrowRect != null)
        {
            state.arrowRect.anchoredPosition = new Vector2(-14f, 0f);
            state.arrowRect.DOAnchorPosX(-26f, 0.48f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true);
        }
    }

    internal static void StopBeginnerGuideHighlight(BeginnerGuideHighlightState state)
    {
        if (state == null) return;
        state.pulseSequence?.Kill();
        state.pulseSequence = null;

        if (state.focusRect != null)
        {
            state.focusRect.DOKill();
            state.focusRect.localScale = Vector3.one;
        }
        if (state.focusImage != null) state.focusImage.DOKill();
        if (state.rowFocusImage != null)
        {
            state.rowFocusImage.DOKill();
            state.rowFocusImage.gameObject.SetActive(false);
        }
        if (state.pulseRect != null)
        {
            state.pulseRect.DOKill();
            state.pulseRect.localScale = Vector3.one;
        }
        if (state.pulseImage != null) state.pulseImage.DOKill();
        if (state.arrowRect != null)
        {
            state.arrowRect.DOKill();
            state.arrowRect.anchoredPosition = new Vector2(-14f, 0f);
        }
        if (state.rootObject != null) state.rootObject.SetActive(false);
    }

    internal static void CleanupBeginnerGuideHighlight(ref BeginnerGuideHighlightState state)
    {
        if (state == null) return;
        StopBeginnerGuideHighlight(state);
        if (state.rowFocusImage != null) UnityEngine.Object.Destroy(state.rowFocusImage.gameObject);
        if (state.rootObject != null) UnityEngine.Object.Destroy(state.rootObject);
        state = null;
    }

    private static BeginnerGuideHighlightState CreateBeginnerGuideHighlight(Transform buttonTransform)
    {
        var state = new BeginnerGuideHighlightState();
        var rootObj = new GameObject("BeginnerGuideHighlight", typeof(RectTransform));
        rootObj.transform.SetParent(buttonTransform, false);
        var rootRect = rootObj.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        state.rootObject = rootObj;

        Sprite focusSprite = Resources.Load<Sprite>(FocusFrameResourcePath);
        if (buttonTransform.parent != null && focusSprite != null)
        {
            var rowRect = CreateFrameChild("BeginnerGuideRowHighlight", buttonTransform.parent, focusSprite, new Vector2(4f, 4f), 1.8f, out state.rowFocusImage);
            rowRect.SetSiblingIndex(Mathf.Min(1, buttonTransform.GetSiblingIndex()));
        }
        state.pulseRect = CreateFrameChild("OuterPulse", rootObj.transform, focusSprite, new Vector2(11f, 8f), 1.6f, out state.pulseImage);
        state.focusRect = CreateFrameChild("FocusBorder", rootObj.transform, focusSprite, new Vector2(11f, 8f), 1.6f, out state.focusImage);

        Sprite arrowSprite = Resources.Load<Sprite>(PointerArrowResourcePath);
        if (arrowSprite != null)
        {
            var arrowObj = new GameObject("PointerArrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(rootObj.transform, false);
            var arrowRect = arrowObj.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0f, 0.5f);
            arrowRect.anchorMax = new Vector2(0f, 0.5f);
            arrowRect.pivot = new Vector2(1f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(-14f, 0f);
            arrowRect.sizeDelta = new Vector2(36f, 36f);

            var arrowImg = arrowObj.GetComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = new Color(1f, 0.94f, 0.50f, 1f);
            arrowImg.preserveAspect = true;
            arrowImg.raycastTarget = false;
            state.arrowRect = arrowRect;
        }

        return state;
    }

    private static RectTransform CreateFrameChild(string name, Transform parent, Sprite focusSprite, Vector2 padding, float ppuMultiplier, out Image image)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = -padding;
        rect.offsetMax = padding;

        image = obj.GetComponent<Image>();
        image.sprite = focusSprite;
        if (focusSprite != null)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = ppuMultiplier;
        }
        image.raycastTarget = false;
        return rect;
    }
}
