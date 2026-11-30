using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 전체 씬과 모든 UI(타이틀, 챕터 선택, 인게임, 설정, 컷신 등)에서 동작하는 전역 무응답 감지기입니다.
/// 60초(1분) 동안 사용자 입력이 없으면 경고 UI와 토마스 음성 안내를 띄우고 10초 카운트다운 후 입력이 없을 시 타이틀로 복귀합니다.
/// </summary>
public class HInactivityReturnMonitor : MonoBehaviour
{
    private const float IdleTimeoutSeconds = 60.0f;
    private const float CountdownSeconds = 10.0f;
    private const float WarningDismissGraceSeconds = 0.25f;
    private const string TimeoutVoiceCue = "Vo_Idle_TimeoutWarning";
    private const string LobbySceneName = "3_LobbyScene";

    private static HInactivityReturnMonitor _instance;
    public static HInactivityReturnMonitor Instance => _instance;
    public static bool IsWarningOpen => _instance != null && _instance._isWarningOpen;

    private float _idleElapsed = 0f;
    private float _warningElapsed = 0f;
    private float _countdownRemaining = CountdownSeconds;
    private int _lastDisplayedSecond = -1;
    private bool _isWarningOpen = false;
    private bool _isReturningToTitle = false;

    private TMP_FontAsset _koreanFont;
    private TMP_FontAsset _headerFont;

    private Canvas _canvas;
    private CanvasGroup _canvasGroup;
    private GameObject _modalRoot;
    private RectTransform _windowRect;
    private TextMeshProUGUI _messageText;
    private TextMeshProUGUI _countdownNumberText;
    private RectTransform _countdownBadgeRect;
    private Image _progressFillImage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeOnLoad()
    {
        EnsureInstance();
    }

    public static HInactivityReturnMonitor EnsureInstance()
    {
        if (_instance != null) return _instance;

        var existing = FindFirstObjectByType<HInactivityReturnMonitor>(FindObjectsInactive.Include);
        if (existing != null)
        {
            _instance = existing;
            DontDestroyOnLoad(_instance.gameObject);
            return _instance;
        }

        var go = new GameObject("[HInactivityReturnMonitor]");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<HInactivityReturnMonitor>();
        return _instance;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _idleElapsed = 0f;
        _isReturningToTitle = false;
        if (_isWarningOpen)
            HideWarningImmediate();
    }

    private void Update()
    {
        if (_isReturningToTitle) return;

        if (HSceneLoadingOverlay.Instance != null && HSceneLoadingOverlay.Instance.IsLoading)
        {
            _idleElapsed = 0f;
            return;
        }

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f || dt > 0.1f) dt = 0.016f;

        if (_isWarningOpen)
        {
            _warningElapsed += dt;
            if (_warningElapsed >= WarningDismissGraceSeconds && HasFreshDismissInput())
            {
                CancelWarningAndResume();
                return;
            }

            _countdownRemaining -= dt;
            UpdateCountdownVisual();

            if (_countdownRemaining <= 0f)
                ExecuteReturnToTitle();
            return;
        }

        if (HDungeonStageSelectHUD.IsCurrentlyOnTitleScreenOnly())
        {
            _idleElapsed = 0f;
            return;
        }

        if (HasAnyUserActivity())
            _idleElapsed = 0f;
        else
        {
            _idleElapsed += dt;
            if (_idleElapsed >= IdleTimeoutSeconds)
                OpenWarning();
        }
    }

    private static bool HasAnyUserActivity()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.anyKey.wasPressedThisFrame || kb.anyKey.isPressed))
            return true;

        var mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame || mouse.leftButton.isPressed ||
                mouse.rightButton.wasPressedThisFrame || mouse.rightButton.isPressed ||
                mouse.middleButton.wasPressedThisFrame || mouse.middleButton.isPressed ||
                mouse.scroll.ReadValue().sqrMagnitude > 0.01f ||
                mouse.delta.ReadValue().sqrMagnitude > 6.25f)
            {
                return true;
            }
        }

        var touch = Touchscreen.current;
        if (touch != null)
        {
            var touches = touch.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var p = touches[i].press;
                if (p.wasPressedThisFrame || p.isPressed)
                    return true;
            }
        }

        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                pad.leftStick.ReadValue().sqrMagnitude > 0.16f ||
                pad.rightStick.ReadValue().sqrMagnitude > 0.16f)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasFreshDismissInput()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame)
            return true;

        var mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
            return true;

        var touch = Touchscreen.current;
        if (touch != null)
        {
            var touches = touch.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.wasPressedThisFrame)
                    return true;
            }
        }

        var pad = Gamepad.current;
        if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
            return true;

        return false;
    }

    private void OpenWarning()
    {
        EnsureWarningUI();

        _isWarningOpen = true;
        _warningElapsed = 0f;
        _countdownRemaining = CountdownSeconds;
        _lastDisplayedSecond = -1;

        if (_canvas != null) _canvas.enabled = true;
        if (_modalRoot != null) _modalRoot.SetActive(true);
        transform.SetAsLastSibling();

        UpdateCountdownVisual(playTickSfx: false);

        if (_canvasGroup != null)
        {
            _canvasGroup.DOKill();
            _canvasGroup.alpha = 0f;
            _canvasGroup.DOFade(1f, 0.24f).SetEase(Ease.OutQuad).SetUpdate(true);
        }
        if (_windowRect != null)
        {
            _windowRect.DOKill();
            _windowRect.localScale = Vector3.one * 0.88f;
            _windowRect.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        HSoundMng.PlayEffectIfExists(SoundClipNames.Open, 0.8f);
        HSoundMng.PlayVoice(TimeoutVoiceCue);
    }

    private void UpdateCountdownVisual(bool playTickSfx = true)
    {
        float clamped = Mathf.Max(0f, _countdownRemaining);
        int ceilSec = Mathf.Clamp(Mathf.CeilToInt(clamped), 0, 10);

        if (_progressFillImage != null)
        {
            float ratio = Mathf.Clamp01(clamped / CountdownSeconds);
            _progressFillImage.rectTransform.localScale = new Vector3(ratio, 1f, 1f);
            _progressFillImage.color = ceilSec <= 3
                ? new Color(0.95f, 0.36f, 0.30f, 1f)
                : new Color(0.96f, 0.74f, 0.22f, 1f);
        }

        if (ceilSec == _lastDisplayedSecond) return;
        _lastDisplayedSecond = ceilSec;

        if (_countdownNumberText != null)
        {
            _countdownNumberText.text = ceilSec.ToString();
            _countdownNumberText.color = ceilSec <= 3
                ? new Color(1.0f, 0.45f, 0.38f, 1f)
                : new Color(0.99f, 0.88f, 0.35f, 1f);
        }

        if (_messageText != null)
        {
            string secColor = ceilSec <= 3 ? "#FF7B6B" : "#FBBF24";
            _messageText.text =
                $"<color=#FFF4D0><b>일정 시간 조작이 감지되지 않았습니다.</b></color>\n" +
                $"<color=#E5D4B8>화면을 클릭하지 않으면 <b><color={secColor}>{ceilSec}초</color></b> 후 타이틀로 돌아갑니다.</color>";
        }

        if (_countdownBadgeRect != null)
        {
            _countdownBadgeRect.DOKill();
            _countdownBadgeRect.localScale = Vector3.one;
            _countdownBadgeRect.DOPunchScale(Vector3.one * 0.14f, 0.25f, 6, 0.5f).SetUpdate(true);
        }

        if (playTickSfx && ceilSec > 0 && ceilSec <= 3)
            HSoundMng.PlayEffectIfExists(SoundClipNames.ButtonClick, 0.45f);
    }

    private void CancelWarningAndResume()
    {
        if (!_isWarningOpen) return;
        _idleElapsed = 0f;
        HSoundMng.StopVoice();
        HSoundMng.PlayButtonClick();
        HideWarningImmediate();
    }

    private void HideWarningImmediate()
    {
        _isWarningOpen = false;
        if (_canvasGroup != null) _canvasGroup.DOKill();
        if (_windowRect != null) _windowRect.DOKill();
        if (_countdownBadgeRect != null) _countdownBadgeRect.DOKill();
        if (_modalRoot != null) _modalRoot.SetActive(false);
        if (_canvas != null) _canvas.enabled = false;
    }

    private void ExecuteReturnToTitle()
    {
        if (_isReturningToTitle) return;
        _isReturningToTitle = true;

        HideWarningImmediate();
        HSoundMng.StopVoice();
        _idleElapsed = 0f;

        // 열려 있던 모든 컷신·모달·팝업 정리
        HDungeonEndingCutscene.ForceAbortIfPlaying();
        HDungeonStoryIntroCutscene.ForceAbortIfPlaying();
        HDungeonSettingsModal.Close();
        HRenewSettingsModal.Close();
        HRenewTutorialGuide.ForceCloseIfOpen();
        HStage1InteractiveTutorial.ForceCleanupIfActive();
        HNicknameModal.ForceClose();
        UIMng.CloseActiveMsgBox();
        UIMng.CloseActivePopup();

        var resetConfirmModal = GameObject.Find("Modal_NickNameResetConfirm");
        if (resetConfirmModal != null)
            resetConfirmModal.SetActive(false);

        Time.timeScale = 1f;
        if (HGameInstance.I != null)
            HGameInstance.I.isPaused = false;

        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene != LobbySceneName && Application.CanStreamedLevelBeLoaded(LobbySceneName))
        {
            HSceneLoadingOverlay.LoadScene(LobbySceneName);
            StartCoroutine(ReleaseReturningFlagAfterFrame());
            return;
        }

        if (HDungeonStageSelectHUD.Instance != null)
            HDungeonStageSelectHUD.Instance.ShowTitle();

        _isReturningToTitle = false;
    }

    private IEnumerator ReleaseReturningFlagAfterFrame()
    {
        yield return null;
        _isReturningToTitle = false;
    }

    private void EnsureAssets()
    {
        if (_koreanFont == null || _koreanFont.name.Contains("Maplestory"))
            _koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
        if (_koreanFont == null)
            _koreanFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        if (_headerFont == null)
            _headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
    }

    private void EnsureWarningUI()
    {
        if (_modalRoot != null && _canvas != null) return;

        EnsureAssets();

        var canvasObj = new GameObject("InactivityWarning_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(transform, false);
        _canvas = canvasObj.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 10050;

        var scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _modalRoot = new GameObject("WarningModalRoot", typeof(RectTransform), typeof(CanvasGroup));
        _modalRoot.transform.SetParent(canvasObj.transform, false);
        var mr = _modalRoot.GetComponent<RectTransform>();
        mr.anchorMin = Vector2.zero;
        mr.anchorMax = Vector2.one;
        mr.offsetMin = Vector2.zero;
        mr.offsetMax = Vector2.zero;
        _canvasGroup = _modalRoot.GetComponent<CanvasGroup>();

        // 1. 노치 바깥까지 덮는 전체화면 Dim 배경 (어느 곳이나 클릭 시 계속하기)
        var dimObj = new GameObject("DimOverlay", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HRenewFullScreenRect));
        dimObj.transform.SetParent(_modalRoot.transform, false);
        var dr = dimObj.GetComponent<RectTransform>();
        dr.anchorMin = Vector2.zero;
        dr.anchorMax = Vector2.one;
        dr.offsetMin = Vector2.zero;
        dr.offsetMax = Vector2.zero;
        var dimImg = dimObj.GetComponent<Image>();
        HDungeonUITheme.StyleDim(dimImg);
        dimImg.color = new Color(dimImg.color.r, dimImg.color.g, dimImg.color.b, 0.80f);
        dimImg.raycastTarget = true;
        var dimBtn = dimObj.GetComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(CancelWarningAndResume);

        // 2. 중앙 5_Renew 경고 창
        var winObj = new GameObject("WarningWindow", typeof(RectTransform), typeof(Image));
        winObj.transform.SetParent(_modalRoot.transform, false);
        _windowRect = winObj.GetComponent<RectTransform>();
        _windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        _windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        _windowRect.pivot = new Vector2(0.5f, 0.5f);
        _windowRect.sizeDelta = new Vector2(720f, 440f);
        HDungeonUITheme.StylePanel(winObj.GetComponent<Image>(), 1.0f);

        // 상단 골드 리본 헤더
        var headerObj = new GameObject("HeaderRibbon", typeof(RectTransform), typeof(Image));
        headerObj.transform.SetParent(winObj.transform, false);
        var hr = headerObj.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0.5f, 1f);
        hr.anchorMax = new Vector2(0.5f, 1f);
        hr.pivot = new Vector2(0.5f, 0.5f);
        hr.anchoredPosition = new Vector2(0f, -4f);
        hr.sizeDelta = new Vector2(360f, 56f);
        HDungeonUITheme.StyleHeader(headerObj.GetComponent<Image>(), 1.05f);

        var htObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        htObj.transform.SetParent(headerObj.transform, false);
        var htr = htObj.GetComponent<RectTransform>();
        htr.anchorMin = Vector2.zero;
        htr.anchorMax = Vector2.one;
        htr.offsetMin = Vector2.zero;
        htr.offsetMax = Vector2.zero;
        var ht = htObj.GetComponent<TextMeshProUGUI>();
        if (_koreanFont != null) ht.font = _koreanFont;
        ht.text = "<b>대기 상태 알림</b>";
        ht.fontSize = 26f;
        ht.alignment = TextAlignmentOptions.Center;
        ht.color = new Color(1f, 0.96f, 0.84f);
        ht.raycastTarget = false;

        // 안내 문구
        var msgObj = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(winObj.transform, false);
        var msgRect = msgObj.GetComponent<RectTransform>();
        msgRect.anchorMin = new Vector2(0.5f, 0.72f);
        msgRect.anchorMax = new Vector2(0.5f, 0.72f);
        msgRect.pivot = new Vector2(0.5f, 0.5f);
        msgRect.sizeDelta = new Vector2(640f, 84f);
        _messageText = msgObj.GetComponent<TextMeshProUGUI>();
        if (_koreanFont != null) _messageText.font = _koreanFont;
        _messageText.fontSize = 24f;
        _messageText.alignment = TextAlignmentOptions.Center;
        _messageText.raycastTarget = false;

        // 10초 카운트다운 인셋 박스 + 숫자 + 진행 바
        var badgeObj = new GameObject("CountdownBox", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(winObj.transform, false);
        _countdownBadgeRect = badgeObj.GetComponent<RectTransform>();
        _countdownBadgeRect.anchorMin = new Vector2(0.5f, 0.45f);
        _countdownBadgeRect.anchorMax = new Vector2(0.5f, 0.45f);
        _countdownBadgeRect.pivot = new Vector2(0.5f, 0.5f);
        _countdownBadgeRect.sizeDelta = new Vector2(360f, 114f);
        HDungeonUITheme.StyleInset(badgeObj.GetComponent<Image>(), 1.0f);

        var numObj = new GameObject("CountNumber", typeof(RectTransform), typeof(TextMeshProUGUI));
        numObj.transform.SetParent(badgeObj.transform, false);
        var nr = numObj.GetComponent<RectTransform>();
        nr.anchorMin = Vector2.zero;
        nr.anchorMax = Vector2.one;
        nr.offsetMin = new Vector2(0f, 14f);
        nr.offsetMax = Vector2.zero;
        _countdownNumberText = numObj.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset numFont = _headerFont != null ? _headerFont : _koreanFont;
        if (numFont != null) _countdownNumberText.font = numFont;
        _countdownNumberText.text = "10";
        _countdownNumberText.fontSize = 68f;
        _countdownNumberText.fontStyle = FontStyles.Bold;
        _countdownNumberText.alignment = TextAlignmentOptions.Center;
        _countdownNumberText.raycastTarget = false;

        // 하단 진행 바 트랙 & 필
        var barBg = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(badgeObj.transform, false);
        var btr = barBg.GetComponent<RectTransform>();
        btr.anchorMin = new Vector2(0.5f, 0f);
        btr.anchorMax = new Vector2(0.5f, 0f);
        btr.pivot = new Vector2(0.5f, 0f);
        btr.anchoredPosition = new Vector2(0f, 10f);
        btr.sizeDelta = new Vector2(300f, 8f);
        barBg.GetComponent<Image>().color = new Color(0.12f, 0.09f, 0.16f, 0.9f);
        barBg.GetComponent<Image>().raycastTarget = false;

        var barFill = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        barFill.transform.SetParent(barBg.transform, false);
        var bfr = barFill.GetComponent<RectTransform>();
        bfr.anchorMin = new Vector2(0f, 0f);
        bfr.anchorMax = new Vector2(1f, 1f);
        bfr.pivot = new Vector2(0f, 0.5f);
        bfr.offsetMin = Vector2.zero;
        bfr.offsetMax = Vector2.zero;
        _progressFillImage = barFill.GetComponent<Image>();
        _progressFillImage.color = new Color(0.96f, 0.74f, 0.22f, 1f);
        _progressFillImage.raycastTarget = false;

        // 계속하기 버튼
        var btnObj = new GameObject("Btn_Continue", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(winObj.transform, false);
        var br = btnObj.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0.185f);
        br.anchorMax = new Vector2(0.5f, 0.185f);
        br.pivot = new Vector2(0.5f, 0.5f);
        br.sizeDelta = new Vector2(340f, 64f);
        var btnImg = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(btnImg, HDungeonUITheme.ButtonStyle.Primary, 1.0f);
        btnImg.raycastTarget = true;

        var dBtn = btnObj.AddComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            dBtn.AnimateClick(CancelWarningAndResume);
        });

        var btObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        btObj.transform.SetParent(btnObj.transform, false);
        var btr2 = btObj.GetComponent<RectTransform>();
        btr2.anchorMin = Vector2.zero;
        btr2.anchorMax = Vector2.one;
        btr2.offsetMin = Vector2.zero;
        btr2.offsetMax = Vector2.zero;
        var bt = btObj.GetComponent<TextMeshProUGUI>();
        if (_koreanFont != null) bt.font = _koreanFont;
        bt.text = "<b><color=#FFF4D0>계속하기</color></b>";
        bt.fontSize = 24f;
        bt.alignment = TextAlignmentOptions.Center;
        bt.raycastTarget = false;

        // 하단 보조 힌트
        var subObj = new GameObject("SubHint", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(winObj.transform, false);
        var sr = subObj.GetComponent<RectTransform>();
        sr.anchorMin = new Vector2(0.5f, 0.06f);
        sr.anchorMax = new Vector2(0.5f, 0.06f);
        sr.pivot = new Vector2(0.5f, 0.5f);
        sr.sizeDelta = new Vector2(640f, 28f);
        var st = subObj.GetComponent<TextMeshProUGUI>();
        if (_koreanFont != null) st.font = _koreanFont;
        st.text = "<color=#9E8B70>화면 아무 곳이나 클릭해도 계속할 수 있습니다</color>";
        st.fontSize = 18f;
        st.alignment = TextAlignmentOptions.Center;
        st.raycastTarget = false;

        _modalRoot.SetActive(false);
        _canvas.enabled = false;
    }
}
