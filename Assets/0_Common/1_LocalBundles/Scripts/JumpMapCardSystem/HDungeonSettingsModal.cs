using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 로비와 인게임 어디서나 호출 가능한 통합 환경 설정(오디오/조작) 모달입니다.
/// BGM, SFX 실시간 슬라이더, 음소거 토글, 인게임 재도전 및 타이틀 이동을 제공합니다.
/// </summary>
public class HDungeonSettingsModal : MonoBehaviour
{
    private static HDungeonSettingsModal _instance;
    public static bool IsOpen => _instance != null && _instance._modalRoot != null && _instance._modalRoot.activeSelf;

    [Header("[폰트 에셋 설정 (TMP)]")]
    public TMP_FontAsset fontAsset;

    private GameObject _modalRoot;
    private Slider _bgmSlider;
    private Slider _sfxSlider;
    private TextMeshProUGUI _bgmValText;
    private TextMeshProUGUI _sfxValText;
    private TextMeshProUGUI _bgmMuteBtnText;
    private TextMeshProUGUI _sfxMuteBtnText;
    private Image _bgmMuteBtnBg;
    private Image _sfxMuteBtnBg;
    private TextMeshProUGUI _beginnerGuideToggleBtnText;
    private Image _beginnerGuideToggleBtnBg;
    private Button _beginnerGuideToggleBtn;
    private HRenewSettingsModal.BeginnerGuideHighlightState _beginnerGuideHighlight;

    private GameObject _gameActionsContainer;
    private GameObject _lobbyActionsContainer;
    private GameObject _endingLockOverlay;
    private RectTransform _endingLockIconRect;
    private GameObject _inlineAlertRoot;
    private TextMeshProUGUI _inlineAlertText;
    private TextMeshProUGUI _endingBtnLabel;
    private Image _endingBtnBg;
    private static Sprite _chainLinkSprite;

    private Action _onResume;
    private Action _onRestart;
    private Action _onExitToTitle;
    private Action _onOpenTutorial;

    private float _lastSfxTestTime = 0f;

    // 타이틀과 인게임 설정창 크기를 더 큰 쪽(780x660)으로 통일
    private const float LobbyWindowHeight = 660f;

    private static readonly Color MutedTint = new Color(1f, 0.55f, 0.48f, 1f);

    /// <summary>
    /// 환경 설정 모달 열기
    /// </summary>
    public static void Open(
        bool isGameScene,
        Action onResume = null,
        Action onRestart = null,
        Action onExitToTitle = null,
        Action onOpenTutorial = null)
    {
        var inst = EnsureInstance();
        inst._onResume = onResume;
        inst._onRestart = onRestart;
        inst._onExitToTitle = onExitToTitle;
        inst._onOpenTutorial = onOpenTutorial;

        inst.EnsureUIBuilt();

        if (inst._gameActionsContainer != null)
            inst._gameActionsContainer.SetActive(isGameScene);
        if (inst._lobbyActionsContainer != null)
            inst._lobbyActionsContainer.SetActive(!isGameScene);
        if (!isGameScene)
            inst.RefreshEndingReplayLockState();

        // 타이틀/인게임 설정창 크기는 생성 시 지정된 780x660 그대로 유지 (런타임 리사이즈 안 함)

        // 타이틀 화면 위에 설정 창이 열릴 때 뒤쪽 메뉴 버튼(게임 종료 등)이 창 하단 테두리와 겹쳐 보이지 않도록 잠시 숨김
        if (!isGameScene && HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
        {
            var titleTransform = HDungeonStageSelectHUD.Instance.titlePanel.transform;
            var menu = titleTransform.Find("TitleMenuButtons") ?? titleTransform.Find("MenuContainer");
            if (menu != null) menu.gameObject.SetActive(false);
        }

        inst._modalRoot.SetActive(true);
        inst._modalRoot.transform.SetAsLastSibling();
        HRenewSettingsModal.StopBeginnerGuideHighlight(inst._beginnerGuideHighlight);
        inst.SyncValuesFromSoundManager();
        inst.UpdateBeginnerGuideToggleVisual();

        if (HSoundMng.I != null)
            HSoundMng.PlayEffect(SoundClipNames.Open);
    }

    /// <summary>초보자 추천 배치 토글 버튼 강조 연출을 켜거나 끕니다.</summary>
    public static void SetBeginnerGuideHighlight(bool isHighlighted)
    {
        if (_instance == null) return;
        HRenewSettingsModal.ApplyBeginnerGuideHighlight(ref _instance._beginnerGuideHighlight, _instance._beginnerGuideToggleBtn, isHighlighted);
    }

    /// <summary>
    /// 환경 설정 모달 닫기
    /// </summary>
    public static void Close()
    {
        if (HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
        {
            var titleTransform = HDungeonStageSelectHUD.Instance.titlePanel.transform;
            var menu = titleTransform.Find("TitleMenuButtons") ?? titleTransform.Find("MenuContainer");
            if (menu != null) menu.gameObject.SetActive(true);
        }

        if (_instance != null)
            HRenewSettingsModal.StopBeginnerGuideHighlight(_instance._beginnerGuideHighlight);

        if (_instance != null && _instance._inlineAlertRoot != null)
            _instance._inlineAlertRoot.SetActive(false);

        if (_instance != null && _instance._modalRoot != null)
        {
            _instance._modalRoot.SetActive(false);
            HSoundMng.PlayButtonClick();
        }
        else
        {
            var fallback = GameObject.Find("SettingsModalRoot");
            if (fallback != null)
            {
                fallback.SetActive(false);
                HSoundMng.PlayButtonClick();
            }
        }
    }

    /// <summary>
    /// 토글
    /// </summary>
    public static void Toggle(
        bool isGameScene,
        Action onResume = null,
        Action onRestart = null,
        Action onExitToTitle = null,
        Action onOpenTutorial = null)
    {
        if (IsOpen) Close();
        else Open(isGameScene, onResume, onRestart, onExitToTitle, onOpenTutorial);
    }

    private static HDungeonSettingsModal EnsureInstance()
    {
        if (_instance == null)
        {
            var existing = FindFirstObjectByType<HDungeonSettingsModal>();
            if (existing != null)
            {
                _instance = existing;
            }
            else
            {
                var go = new GameObject("[HDungeonSettingsModal]");
                go.hideFlags = HideFlags.DontSave;
                _instance = go.AddComponent<HDungeonSettingsModal>();
                if (Application.isPlaying) DontDestroyOnLoad(go);
            }
        }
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
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);

        HBeginnerGuideController.OnSettingChanged += OnBeginnerGuideSettingChanged;

        // 씬 내 잔류 모달 바인딩 및 즉시 숨김
        BindAndHideExistingModal();
    }

    private void OnDestroy()
    {
        HRenewSettingsModal.CleanupBeginnerGuideHighlight(ref _beginnerGuideHighlight);
        HBeginnerGuideController.OnSettingChanged -= OnBeginnerGuideSettingChanged;
        if (_instance == this) _instance = null;
    }

    private void OnBeginnerGuideSettingChanged(bool _)
    {
        UpdateBeginnerGuideToggleVisual();
    }

    private void BindAndHideExistingModal()
    {
        if (_modalRoot == null)
        {
            var existing = GameObject.Find("SettingsModalRoot");
            if (existing != null)
            {
                if (_bgmSlider == null || _sfxSlider == null)
                {
                    existing.name = "SettingsModalRoot_Stale";
                    existing.SetActive(false);
                    if (Application.isPlaying) Destroy(existing);
                    else DestroyImmediate(existing);
                    return;
                }
                _modalRoot = existing;
                _modalRoot.hideFlags = HideFlags.DontSave;
                var btn = _modalRoot.GetComponent<Button>();
                if (btn != null)
                {
                    if (Application.isPlaying) Destroy(btn);
                    else DestroyImmediate(btn);
                }
                _modalRoot.SetActive(false);
            }
        }
        else
        {
            _modalRoot.hideFlags = HideFlags.DontSave;
            var btn = _modalRoot.GetComponent<Button>();
            if (btn != null)
            {
                if (Application.isPlaying) Destroy(btn);
                else DestroyImmediate(btn);
            }
            _modalRoot.SetActive(false);
        }
    }

    private void Update()
    {
        if (!IsOpen) return;

        // ESC 키로 닫기
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !UIMng.IsMsgBoxOpen)
        {
            if (_inlineAlertRoot != null && _inlineAlertRoot.activeSelf)
            {
                _inlineAlertRoot.SetActive(false);
                HSoundMng.PlayButtonClick();
                return;
            }
            if (_onResume != null) _onResume.Invoke();
            Close();
        }
    }

    private void EnsureKoreanFont()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }
    }

    private void EnsureUIBuilt()
    {
        EnsureKoreanFont();

        if (_modalRoot != null)
        {
            if (_bgmSlider != null && _sfxSlider != null) return;
            _modalRoot.name = "SettingsModalRoot_Stale";
            _modalRoot.SetActive(false);
            if (Application.isPlaying) Destroy(_modalRoot);
            else DestroyImmediate(_modalRoot);
            _modalRoot = null;
        }

        // 최상위 캔버스 탐색 또는 동적 생성
        Canvas targetCanvas = null;
        var allCanvases = FindObjectsOfType<Canvas>();
        foreach (var c in allCanvases)
        {
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.enabled && c.gameObject.activeInHierarchy)
            {
                targetCanvas = c;
                break;
            }
        }

        if (targetCanvas == null)
        {
            var cObj = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cObj.transform.SetParent(transform, false);
            targetCanvas = cObj.GetComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            targetCanvas.sortingOrder = 9998;

            var scaler = cObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        // 혹시 씬에 이미 존재하는 SettingsModalRoot 확인
        var existingModal = GameObject.Find("SettingsModalRoot");
        if (existingModal != null)
        {
            if (_bgmSlider != null && _sfxSlider != null)
            {
                _modalRoot = existingModal;
                _modalRoot.hideFlags = HideFlags.DontSave;
                var oldBtn = _modalRoot.GetComponent<Button>();
                if (oldBtn != null)
                {
                    if (Application.isPlaying) Destroy(oldBtn);
                    else DestroyImmediate(oldBtn);
                }
                _modalRoot.SetActive(false);
                return;
            }

            existingModal.name = "SettingsModalRoot_Stale";
            existingModal.SetActive(false);
            if (Application.isPlaying) Destroy(existingModal);
            else DestroyImmediate(existingModal);
        }

        // 1. 전체 화면 Dim 배경
        // 주의: Button 컴포넌트를 부착하지 않음으로써 배경/빈 공간 터치로 닫히는 현상을 완전히 방지합니다.
        // raycastTarget은 true로 유지하여 후방 게임/로비 클릭을 안전하게 차단합니다.
        _modalRoot = new GameObject("SettingsModalRoot", typeof(RectTransform), typeof(Image));
        _modalRoot.hideFlags = HideFlags.DontSave;
        // 설정 창은 고정 UI(타이틀 메뉴 / 인게임 톱니바퀴)에서 여는 세부 UI → NormalField 0.
        // UIRoot가 없는 씬이면 기존처럼 최상위 캔버스에 붙이고 별도 정렬 캔버스로 HUD 위에 그립니다.
        var normalField = UIMng.GetField(E_UIField.Normal0);
        bool isInUIRoot = normalField != null && Application.isPlaying;
        _modalRoot.transform.SetParent(isInUIRoot ? normalField : targetCanvas.transform, false);

        var mRect = _modalRoot.GetComponent<RectTransform>();
        mRect.anchorMin = Vector2.zero;
        mRect.anchorMax = Vector2.one;
        mRect.offsetMin = Vector2.zero;
        mRect.offsetMax = Vector2.zero;

        var mImg = _modalRoot.GetComponent<Image>();
        HDungeonUITheme.StyleDim(mImg);
        mImg.raycastTarget = true;

        if (isInUIRoot && _modalRoot.GetComponent<HRenewFullScreenRect>() == null)
        {
            _modalRoot.AddComponent<HRenewFullScreenRect>();
        }

        // UIRoot 레이어 안이면 하이어라키 순서(Fixed < Normal0 < Normal1 < Front < MsgBox)로 그려지므로
        // 별도 정렬 캔버스를 쓰지 않습니다 (써버리면 확인용 MsgBox가 설정 창 아래에 깔림).
        if (!isInUIRoot)
        {
            var modalCanvas = _modalRoot.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingOrder = 900;
            _modalRoot.AddComponent<GraphicRaycaster>();
        }

        // 2. 중앙 윈도우 패널 (모바일 터치 최적화 600 x 550)
        GameObject winObj = new GameObject("Window", typeof(RectTransform), typeof(Image));
        winObj.transform.SetParent(_modalRoot.transform, false);

        var wRect = winObj.GetComponent<RectTransform>();
        wRect.anchorMin = new Vector2(0.5f, 0.5f);
        wRect.anchorMax = new Vector2(0.5f, 0.5f);
        wRect.pivot = new Vector2(0.5f, 0.5f);
        wRect.anchoredPosition = Vector2.zero;
        wRect.sizeDelta = new Vector2(780f, 660f);

        var wImg = winObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(wImg, 1f);
        wImg.raycastTarget = true;

        // 상단 리뉴얼 골드 리본 타이틀 (인게임 PF_R_SettingsModal과 동일 규격)
        GameObject headerBand = new GameObject("TitleRibbon", typeof(RectTransform), typeof(Image));
        headerBand.transform.SetParent(winObj.transform, false);
        var hbRect = headerBand.GetComponent<RectTransform>();
        hbRect.anchorMin = new Vector2(0.5f, 1f);
        hbRect.anchorMax = new Vector2(0.5f, 1f);
        hbRect.pivot = new Vector2(0.5f, 0.5f);
        hbRect.anchoredPosition = new Vector2(0f, -6f);
        hbRect.sizeDelta = new Vector2(320f, 56f);
        var hbImg = headerBand.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(hbImg, 1f);
        hbImg.raycastTarget = false;

        // 3. 타이틀 헤더 (TitleRibbon 중앙 정렬)
        GameObject titleObj = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerBand.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(28f, 0f);
        tRect.offsetMax = new Vector2(-28f, 0f);

        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = "<b>환경 설정</b>";
        tTmp.fontSize = 28f;
        tTmp.characterSpacing = 3f;
        tTmp.alignment = TextAlignmentOptions.Center;
        tTmp.color = new Color(1f, 0.961f, 0.839f, 1f);
        tTmp.raycastTarget = false;
        if (fontAsset != null) tTmp.font = fontAsset;

        // 닫기 X 버튼 (인게임 PF_R_SettingsModal과 동일 규격: 우측 상단 62x60)
        GameObject closeBtnObj = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        closeBtnObj.transform.SetParent(winObj.transform, false);
        var cRect = closeBtnObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(1f, 1f);
        cRect.anchorMax = new Vector2(1f, 1f);
        cRect.pivot = new Vector2(1f, 1f);
        cRect.anchoredPosition = new Vector2(-14f, -14f);
        cRect.sizeDelta = new Vector2(62f, 60f);

        var cImg = closeBtnObj.GetComponent<Image>();
        cImg.raycastTarget = true;

        var cBtn = closeBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(cImg, HDungeonUITheme.ButtonStyle.Icon, 1f);

        var dCloseBtn = closeBtnObj.GetComponent<HDungeonUIButton>();
        cBtn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dCloseBtn != null)
            {
                dCloseBtn.AnimateClick(() =>
                {
                    if (_onResume != null) _onResume.Invoke();
                    Close();
                });
            }
            else
            {
                if (_onResume != null) _onResume.Invoke();
                Close();
            }
        });

        GameObject xText = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
        xText.transform.SetParent(closeBtnObj.transform, false);
        var xRect = xText.GetComponent<RectTransform>();
        xRect.anchorMin = Vector2.zero;
        xRect.anchorMax = Vector2.one;
        xRect.offsetMin = Vector2.zero;
        xRect.offsetMax = Vector2.zero;
        var xTmp = xText.GetComponent<TextMeshProUGUI>();
        xTmp.text = "<b>X</b>";
        xTmp.fontSize = 26f;
        xTmp.alignment = TextAlignmentOptions.Center;
        xTmp.color = new Color(1f, 0.906f, 0.702f, 1f);
        xTmp.raycastTarget = false;
        if (fontAsset != null) xTmp.font = fontAsset;

        // 4. 사운드 설정 영역
        GameObject soundSection = new GameObject("SoundSection", typeof(RectTransform));
        soundSection.transform.SetParent(winObj.transform, false);
        var sRect = soundSection.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0.5f, 1f);
        sRect.anchorMax = new Vector2(0.5f, 1f);
        sRect.pivot = new Vector2(0.5f, 1f);
        sRect.anchoredPosition = new Vector2(0f, -64f);
        sRect.sizeDelta = new Vector2(692f, 290f);

        // 섹션 서브타이틀
        GameObject sTitle = new GameObject("SectionTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        sTitle.transform.SetParent(soundSection.transform, false);
        var stRect = sTitle.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0f, 1f);
        stRect.anchorMax = new Vector2(0f, 1f);
        stRect.pivot = new Vector2(0f, 1f);
        stRect.anchoredPosition = new Vector2(4f, 0f);
        stRect.sizeDelta = new Vector2(500f, 26f);

        var stTmp = sTitle.GetComponent<TextMeshProUGUI>();
        stTmp.text = "<b><color=#FDE68A>사운드 설정</color></b>";
        stTmp.fontSize = 18f;
        stTmp.alignment = TextAlignmentOptions.Left;
        stTmp.raycastTarget = false;
        if (fontAsset != null) stTmp.font = fontAsset;

        // BGM 슬라이더 행
        CreateAudioRow(soundSection.transform, "BGM", "배경음악 (BGM)", -30f,
            HDungeonUITheme.Gold,
            out _bgmSlider, out _bgmValText, out _bgmMuteBtnText, out _bgmMuteBtnBg,
            onSliderChanged: val =>
            {
                HSoundMng.SetBgmVolume(val);
                UpdateAudioRowLabels();
            },
            onMuteToggled: () =>
            {
                HSoundMng.SetBgmMute(!HSoundMng.IsBgmMuted());
                HSoundMng.PlayButtonClick();
                UpdateAudioRowLabels();
            });

        // SFX 슬라이더 행
        CreateAudioRow(soundSection.transform, "SFX", "효과음 (SFX)", -134f,
            HDungeonUITheme.Gold,
            out _sfxSlider, out _sfxValText, out _sfxMuteBtnText, out _sfxMuteBtnBg,
            onSliderChanged: val =>
            {
                HSoundMng.SetSfxVolume(val);
                UpdateAudioRowLabels();

                // 실시간 효과음 청취 피드백 (0.15초 디바운스)
                if (Time.unscaledTime - _lastSfxTestTime > 0.15f)
                {
                    _lastSfxTestTime = Time.unscaledTime;
                    HSoundMng.PlayButtonClick();
                }
            },
            onMuteToggled: () =>
            {
                HSoundMng.SetSfxMute(!HSoundMng.IsSfxMuted());
                HSoundMng.PlayButtonClick();
                UpdateAudioRowLabels();
            });

        // 4-2. 플레이 가이드 설정 영역 (초보자 전용 추천 배치 ON/OFF)
        CreateGuideSection(winObj.transform);

        // 5. 인게임 전용 액션 버튼 컨테이너 (하단)
        _gameActionsContainer = new GameObject("GameActions", typeof(RectTransform));
        _gameActionsContainer.transform.SetParent(winObj.transform, false);
        var gaRect = _gameActionsContainer.GetComponent<RectTransform>();
        gaRect.anchorMin = new Vector2(0.5f, 0f);
        gaRect.anchorMax = new Vector2(0.5f, 0f);
        gaRect.pivot = new Vector2(0.5f, 0f);
        gaRect.anchoredPosition = new Vector2(0f, 32f);
        gaRect.sizeDelta = new Vector2(700f, 150f);

        var vLayout = _gameActionsContainer.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing = 12f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = true;
        vLayout.childControlHeight = true;
        vLayout.childForceExpandWidth = true;
        vLayout.childForceExpandHeight = false;

        CreateActionButton(_gameActionsContainer.transform, "Btn_Resume", "<b><color=#FFB35C>계속하기</color></b>",
            HDungeonUITheme.ButtonStyle.Primary, () =>
            {
                Close();
                _onResume?.Invoke();
            });

        CreateActionButton(_gameActionsContainer.transform, "Btn_ToTitle", "<b><color=#E8705A>타이틀로</color></b>",
            HDungeonUITheme.ButtonStyle.Danger, () =>
            {
                // 진행 중인 기록이 사라지므로 메시지 박스로 한 번 더 확인
                System.Action exit = () =>
                {
                    Close();
                    _onExitToTitle?.Invoke();
                };
                if (!UIMng.ShowConfirm("타이틀로 나갈까요?\n\n이번 도전의 시간과 추락 기록은 저장되지 않습니다.", exit, confirmLabel: "나가기"))
                    exit();
            });

        // 6. 로비/타이틀 전용 액션 버튼 컨테이너 (스토리 다시보기 행[인트로·엔딩] / 게임 다시 시작)
        _lobbyActionsContainer = new GameObject("LobbyActions", typeof(RectTransform));
        _lobbyActionsContainer.transform.SetParent(winObj.transform, false);
        var laRect = _lobbyActionsContainer.GetComponent<RectTransform>();
        laRect.anchorMin = new Vector2(0.5f, 0f);
        laRect.anchorMax = new Vector2(0.5f, 0f);
        laRect.pivot = new Vector2(0.5f, 0f);
        laRect.anchoredPosition = new Vector2(0f, 26f);
        laRect.sizeDelta = new Vector2(700f, 150f);

        var laVLayout = _lobbyActionsContainer.AddComponent<VerticalLayoutGroup>();
        laVLayout.spacing = 11f;
        laVLayout.childAlignment = TextAnchor.MiddleCenter;
        laVLayout.childControlWidth = true;
        laVLayout.childControlHeight = true;
        laVLayout.childForceExpandWidth = true;
        laVLayout.childForceExpandHeight = false;

        // 6-1. 인트로 다시보기 + 엔딩 다시보기 (나란히 2열 배치)
        var storyRow = new GameObject("StoryReplayRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        storyRow.transform.SetParent(_lobbyActionsContainer.transform, false);
        var rowLe = storyRow.GetComponent<LayoutElement>();
        rowLe.preferredHeight = 62f;
        rowLe.flexibleWidth = 1f;
        var rowLayout = storyRow.GetComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 14f;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;

        CreateActionButton(storyRow.transform, "Btn_LobbyStory", "<b><color=#FAE6B3>인트로 다시보기</color></b>",
            HDungeonUITheme.ButtonStyle.Secondary, () =>
            {
                Close();
                HDungeonStoryIntroCutscene.ShowCutscene();
            });

        CreateEndingReplayButton(storyRow.transform);

        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyReset", "<b><color=#E8705A>게임 다시 시작 (진행도 & 이름 초기화)</color></b>",
            HDungeonUITheme.ButtonStyle.Danger, () =>
            {
                // 되돌릴 수 없는 초기화 → 메시지 박스로 확인
                if (UIMng.ShowConfirm("정말 처음부터 다시 시작할까요?\n\n진행도, 별, 클리어 기록, 닉네임이 모두 초기화되며 되돌릴 수 없습니다.",
                        ResetAllProgress, confirmLabel: "초기화"))
                    return;
                ResetAllProgress();
            });

        RefreshEndingReplayLockState();
        _modalRoot.SetActive(false);
    }

    private void CreateEndingReplayButton(Transform parent)
    {
        var btnObj = new GameObject("Btn_LobbyEnding", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(RectMask2D));
        btnObj.transform.SetParent(parent, false);

        var le = btnObj.GetComponent<LayoutElement>();
        le.preferredHeight = 62f;
        le.flexibleWidth = 1f;

        _endingBtnBg = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(_endingBtnBg, HDungeonUITheme.ButtonStyle.Primary, 1f);
        _endingBtnBg.raycastTarget = true;

        var dBtn = btnObj.AddComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        _endingBtnLabel = tObj.GetComponent<TextMeshProUGUI>();
        _endingBtnLabel.text = "<b><color=#FFF4D0>엔딩 다시보기</color></b>";
        _endingBtnLabel.fontSize = 24f;
        _endingBtnLabel.alignment = TextAlignmentOptions.Center;
        _endingBtnLabel.raycastTarget = false;
        if (fontAsset != null) _endingBtnLabel.font = fontAsset;

        BuildEndingLockOverlay(btnObj.transform);

        btn.onClick.AddListener(() =>
        {
            if (!IsEndingUnlocked())
            {
                HSoundMng.PlayEffectIfExists(SoundClipNames.CardDeny);
                if (_endingLockIconRect != null)
                {
                    _endingLockIconRect.DOKill();
                    _endingLockIconRect.localRotation = Quaternion.identity;
                    _endingLockIconRect.DOPunchRotation(new Vector3(0f, 0f, 16f), 0.35f, 14, 0.8f).SetUpdate(true);
                }
                const string lockedMsg = "아직 엔딩을 보지 못했습니다!\n\n5층(최종 스테이지)을 클리어하면\n엔딩을 다시 볼 수 있습니다.";
                ShowLockedEndingAlert(lockedMsg);
                return;
            }

            HSoundMng.PlayButtonClick();
            dBtn.AnimateClick(() =>
            {
                Close();
                HDungeonEndingCutscene.ShowEndingReplay();
            });
        });
    }

    private void ShowLockedEndingAlert(string message)
    {
        if (UIMng.CanShowMsgBox)
        {
            var req = new MsgBoxRequest { message = message };
            req.buttons.Add(new MsgBoxButtonData(MsgBoxButtonType.Ok, label: "확인"));
            UIMng.ShowMsgBox(req);
            return;
        }

        if (_modalRoot == null) return;
        if (_inlineAlertRoot == null)
        {
            _inlineAlertRoot = new GameObject("LockedEndingAlertModal", typeof(RectTransform), typeof(Image));
            _inlineAlertRoot.transform.SetParent(_modalRoot.transform, false);
            var bgRt = _inlineAlertRoot.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = _inlineAlertRoot.GetComponent<Image>();
            HDungeonUITheme.StyleDim(bgImg);
            bgImg.raycastTarget = true;

            var panel = new GameObject("AlertPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_inlineAlertRoot.transform, false);
            var pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(540f, 300f);
            HDungeonUITheme.StylePanel(panel.GetComponent<Image>(), 1f);

            var titleRibbon = new GameObject("Header", typeof(RectTransform), typeof(Image));
            titleRibbon.transform.SetParent(panel.transform, false);
            var hr = titleRibbon.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0.5f, 1f);
            hr.anchorMax = new Vector2(0.5f, 1f);
            hr.pivot = new Vector2(0.5f, 0.5f);
            hr.anchoredPosition = new Vector2(0f, -4f);
            hr.sizeDelta = new Vector2(260f, 48f);
            HDungeonUITheme.StyleHeader(titleRibbon.GetComponent<Image>(), 1f);

            var htObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            htObj.transform.SetParent(titleRibbon.transform, false);
            var htr = htObj.GetComponent<RectTransform>();
            htr.anchorMin = Vector2.zero;
            htr.anchorMax = Vector2.one;
            htr.offsetMin = Vector2.zero;
            htr.offsetMax = Vector2.zero;
            var ht = htObj.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null) ht.font = fontAsset;
            ht.text = "<b>잠김</b>";
            ht.fontSize = 23f;
            ht.alignment = TextAlignmentOptions.Center;
            ht.color = new Color(1f, 0.96f, 0.84f);

            var msgObj = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgObj.transform.SetParent(panel.transform, false);
            var mr = msgObj.GetComponent<RectTransform>();
            mr.anchorMin = new Vector2(0f, 0f);
            mr.anchorMax = new Vector2(1f, 1f);
            mr.offsetMin = new Vector2(34f, 88f);
            mr.offsetMax = new Vector2(-34f, -46f);
            _inlineAlertText = msgObj.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null) _inlineAlertText.font = fontAsset;
            _inlineAlertText.fontSize = 22f;
            _inlineAlertText.alignment = TextAlignmentOptions.Center;
            _inlineAlertText.color = HDungeonUITheme.TextBody;
            _inlineAlertText.lineSpacing = 8f;

            var okBtn = new GameObject("Btn_Ok", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
            okBtn.transform.SetParent(panel.transform, false);
            var obr = okBtn.GetComponent<RectTransform>();
            obr.anchorMin = new Vector2(0.5f, 0f);
            obr.anchorMax = new Vector2(0.5f, 0f);
            obr.pivot = new Vector2(0.5f, 0f);
            obr.anchoredPosition = new Vector2(0f, 24f);
            obr.sizeDelta = new Vector2(200f, 54f);
            HDungeonUITheme.StyleButton(okBtn.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Primary, 1f);
            var btnComp = okBtn.GetComponent<Button>();
            var uiBtn = okBtn.GetComponent<HDungeonUIButton>();
            btnComp.transition = Selectable.Transition.None;
            btnComp.onClick.AddListener(() =>
            {
                HSoundMng.PlayButtonClick();
                uiBtn.AnimateClick(() => _inlineAlertRoot.SetActive(false));
            });

            var okTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            okTxtObj.transform.SetParent(okBtn.transform, false);
            var otr = okTxtObj.GetComponent<RectTransform>();
            otr.anchorMin = Vector2.zero;
            otr.anchorMax = Vector2.one;
            otr.offsetMin = Vector2.zero;
            otr.offsetMax = Vector2.zero;
            var okTxt = okTxtObj.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null) okTxt.font = fontAsset;
            okTxt.text = "<b><color=#FFF4D0>확인</color></b>";
            okTxt.fontSize = 22f;
            okTxt.alignment = TextAlignmentOptions.Center;
            okTxt.raycastTarget = false;
        }

        if (_inlineAlertText != null)
            _inlineAlertText.text = message;
        _inlineAlertRoot.transform.SetAsLastSibling();
        _inlineAlertRoot.SetActive(true);
    }

    private void BuildEndingLockOverlay(Transform buttonRoot)
    {
        _endingLockOverlay = new GameObject("EndingLockOverlay", typeof(RectTransform), typeof(Image));
        _endingLockOverlay.transform.SetParent(buttonRoot, false);
        var ovRect = _endingLockOverlay.GetComponent<RectTransform>();
        ovRect.anchorMin = Vector2.zero;
        ovRect.anchorMax = Vector2.one;
        ovRect.offsetMin = Vector2.zero;
        ovRect.offsetMax = Vector2.zero;
        var ovImg = _endingLockOverlay.GetComponent<Image>();
        ovImg.color = new Color(0.05f, 0.04f, 0.07f, 0.66f);
        ovImg.raycastTarget = false;

        // X자로 교차하여 버튼을 묶는 쇠사슬 2줄
        Sprite chainSprite = GetOrCreateChainLinkSprite();
        CreateChainBand(_endingLockOverlay.transform, "ChainBand_A", chainSprite, 10.5f);
        CreateChainBand(_endingLockOverlay.transform, "ChainBand_B", chainSprite, -10.5f);

        // 중앙 자물쇠 배지 (어두운 원판 배경 + 메탈릭 자물쇠)
        var lockObj = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
        lockObj.transform.SetParent(_endingLockOverlay.transform, false);
        _endingLockIconRect = lockObj.GetComponent<RectTransform>();
        _endingLockIconRect.anchorMin = new Vector2(0.5f, 0.5f);
        _endingLockIconRect.anchorMax = new Vector2(0.5f, 0.5f);
        _endingLockIconRect.pivot = new Vector2(0.5f, 0.5f);
        _endingLockIconRect.sizeDelta = new Vector2(46f, 46f);
        var badgeImg = lockObj.GetComponent<Image>();
        badgeImg.color = new Color(0.10f, 0.08f, 0.14f, 0.92f);
        badgeImg.raycastTarget = false;
        var badgeOutline = lockObj.AddComponent<Outline>();
        badgeOutline.effectColor = new Color(0.65f, 0.68f, 0.76f, 0.85f);
        badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);

        var iconInner = new GameObject("PadlockSprite", typeof(RectTransform), typeof(Image));
        iconInner.transform.SetParent(lockObj.transform, false);
        var iRect = iconInner.GetComponent<RectTransform>();
        iRect.anchorMin = new Vector2(0.5f, 0.5f);
        iRect.anchorMax = new Vector2(0.5f, 0.5f);
        iRect.pivot = new Vector2(0.5f, 0.5f);
        iRect.sizeDelta = new Vector2(36f, 36f);
        var lockImg = iconInner.GetComponent<Image>();
        lockImg.raycastTarget = false;
        var lockSpr = Resources.Load<Sprite>("UI/Carousel/level_Lock");
        if (lockSpr != null)
        {
            lockImg.sprite = lockSpr;
            lockImg.preserveAspect = true;
            lockImg.color = Color.white;
        }
        else
        {
            lockImg.color = new Color(0.85f, 0.86f, 0.90f, 1f);
        }
    }

    private static void CreateChainBand(Transform parent, string name, Sprite chainSprite, float zAngle)
    {
        var chainObj = new GameObject(name, typeof(RectTransform), typeof(Image));
        chainObj.transform.SetParent(parent, false);
        var cRect = chainObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.5f, 0.5f);
        cRect.anchorMax = new Vector2(0.5f, 0.5f);
        cRect.pivot = new Vector2(0.5f, 0.5f);
        cRect.sizeDelta = new Vector2(400f, 20f);
        cRect.localRotation = Quaternion.Euler(0f, 0f, zAngle);

        var img = chainObj.GetComponent<Image>();
        img.sprite = chainSprite;
        img.type = Image.Type.Tiled;
        img.pixelsPerUnitMultiplier = 1.0f;
        img.color = Color.white;
        img.raycastTarget = false;
    }

    private static Sprite GetOrCreateChainLinkSprite()
    {
        if (_chainLinkSprite != null) return _chainLinkSprite;

        const int w = 64;
        const int h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color col = Color.clear;

                // 1) 중앙의 정면 타원 체인 고리 (안쪽이 뚫린 금속 링)
                float nx = (x - w * 0.5f) / (w * 0.34f);
                float ny = (y - h * 0.5f) / (h * 0.34f);
                float ellipseDist = Mathf.Abs(Mathf.Sqrt(nx * nx + ny * ny) - 0.78f);

                // 2) 좌우 경계(0, 64)에서 다음 고리와 직교로 맞물리는 측면 고리 바
                bool isCrossLink = (x < 14 || x >= w - 14) && Mathf.Abs(y - h * 0.5f) <= 4.2f;

                if (isCrossLink)
                {
                    float edgeShade = Mathf.Abs(y - h * 0.5f) / 4.2f;
                    float light = (y > h * 0.5f) ? Mathf.Lerp(0.92f, 0.35f, edgeShade) : Mathf.Lerp(0.75f, 0.22f, edgeShade);
                    col = new Color(light * 0.90f, light * 0.93f, light, 1f);
                }
                else if (ellipseDist < 0.25f)
                {
                    float outline = Mathf.Clamp01((0.25f - ellipseDist) / 0.08f);
                    float highlight = (y > h * 0.5f) ? 0.90f : 0.45f;
                    if (ellipseDist > 0.16f) highlight *= 0.28f; // 진한 철제 외곽선
                    col = new Color(highlight * 0.86f, highlight * 0.90f, highlight * 0.98f, outline);
                }

                pixels[y * w + x] = col;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        // 160 PPU -> 1타일이 40 x 20 px 크기로 버튼 높이 20px 체인 띠에 정확히 맞음
        _chainLinkSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 160f);
        return _chainLinkSprite;
    }

    private static bool IsEndingUnlocked()
    {
        if (PlayerPrefs.GetInt("DemonCastleEscaped", 0) == 1)
            return true;
        var rec5 = HStageRecordStore.Get(5);
        return rec5 != null && rec5.clearCount > 0;
    }

    private void RefreshEndingReplayLockState()
    {
        bool unlocked = IsEndingUnlocked();
        if (_endingLockOverlay != null)
            _endingLockOverlay.SetActive(!unlocked);

        if (_endingBtnBg != null)
        {
            Color targetColor = unlocked ? Color.white : new Color(0.55f, 0.52f, 0.58f, 1f);
            _endingBtnBg.color = targetColor;
            var uiBtn = _endingBtnBg.GetComponent<HDungeonUIButton>();
            if (uiBtn != null) uiBtn.SetNormalColor(targetColor);
        }
        if (_endingBtnLabel != null)
        {
            _endingBtnLabel.text = unlocked
                ? "<b><color=#FFF4D0>엔딩 다시보기</color></b>"
                : "<b><color=#9E9589>엔딩 다시보기</color></b>";
        }
    }

    /// <summary>던전 진행도·별·클리어 기록·튜토리얼/스토리 시청 여부를 초기화하고 처음 흐름(스토리 → 닉네임)으로 돌아갑니다.</summary>
    private void ResetAllProgress()
    {
        HChapterContext.ResetAllChapters();
        HStageRecordStore.Reset();
        HClearRecordBoard.Reset();
        PlayerPrefs.SetInt("TutorialCompleted", 0);
        PlayerPrefs.SetInt("IntroStorySeen", 0);
        PlayerPrefs.Save();
        RefreshEndingReplayLockState();
        Close();
        if (HDungeonStageSelectHUD.Instance != null)
        {
            HDungeonStageSelectHUD.Instance.RefreshStageSelectButtons();
            HDungeonStageSelectHUD.Instance.BuildDungeonUI();
            HDungeonStageSelectHUD.Instance.ShowTitle();
            HDungeonStageSelectHUD.Instance.StartNewGameIntroAndNameFlow();
        }
        else
        {
            HDungeonStoryIntroCutscene.ShowCutscene();
        }
    }

    private void CreateAudioRow(
        Transform parent,
        string rowId,
        string rowTitle,
        float posY,
        Color themeColor,
        out Slider slider,
        out TextMeshProUGUI valText,
        out TextMeshProUGUI muteBtnText,
        out Image muteBtnBg,
        UnityAction<float> onSliderChanged,
        UnityAction onMuteToggled)
    {
        GameObject rowObj = new GameObject("Row_" + rowId, typeof(RectTransform), typeof(Image));
        rowObj.transform.SetParent(parent, false);
        var rRect = rowObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 1f);
        rRect.anchorMax = new Vector2(0.5f, 1f);
        rRect.pivot = new Vector2(0.5f, 1f);
        rRect.anchoredPosition = new Vector2(0f, posY);
        rRect.sizeDelta = new Vector2(692f, 92f);

        var rowImg = rowObj.GetComponent<Image>();
        HDungeonUITheme.StyleInset(rowImg, 1f);
        rowImg.raycastTarget = false;

        // 1. 라벨 및 퍼센트 텍스트
        GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblObj.transform.SetParent(rowObj.transform, false);
        var lRect = lblObj.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 1f);
        lRect.anchorMax = new Vector2(0f, 1f);
        lRect.pivot = new Vector2(0f, 1f);
        lRect.anchoredPosition = new Vector2(18f, -10f);
        lRect.sizeDelta = new Vector2(280f, 32f);

        var lTmp = lblObj.GetComponent<TextMeshProUGUI>();
        lTmp.text = $"<b><color=#FFF5D6>{rowTitle}</color></b>";
        lTmp.fontSize = 22f;
        lTmp.alignment = TextAlignmentOptions.Left;
        lTmp.raycastTarget = false;
        if (fontAsset != null) lTmp.font = fontAsset;

        GameObject valObj = new GameObject("ValueText", typeof(RectTransform), typeof(TextMeshProUGUI));
        valObj.transform.SetParent(rowObj.transform, false);
        var vRect = valObj.GetComponent<RectTransform>();
        vRect.anchorMin = new Vector2(1f, 1f);
        vRect.anchorMax = new Vector2(1f, 1f);
        vRect.pivot = new Vector2(1f, 1f);
        vRect.anchoredPosition = new Vector2(-124f, -10f);
        vRect.sizeDelta = new Vector2(100f, 32f);

        valText = valObj.GetComponent<TextMeshProUGUI>();
        valText.text = "100%";
        valText.fontSize = 22f;
        valText.alignment = TextAlignmentOptions.Right;
        valText.color = themeColor;
        valText.raycastTarget = false;
        if (fontAsset != null) valText.font = fontAsset;

        // 2. 음소거 토글 알약 버튼 (인게임 PF_R_SettingsModal과 동일 규격 96x42)
        GameObject muteBtnObj = new GameObject("Btn_Mute", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        muteBtnObj.transform.SetParent(rowObj.transform, false);
        var mbRect = muteBtnObj.GetComponent<RectTransform>();
        mbRect.anchorMin = new Vector2(1f, 1f);
        mbRect.anchorMax = new Vector2(1f, 1f);
        mbRect.pivot = new Vector2(1f, 1f);
        mbRect.anchoredPosition = new Vector2(-14f, -6f);
        mbRect.sizeDelta = new Vector2(96f, 40f);

        muteBtnBg = muteBtnObj.GetComponent<Image>();
        var pillSprite = HDungeonUITheme.PillSprite;
        if (pillSprite != null)
        {
            muteBtnBg.sprite = pillSprite;
            muteBtnBg.type = Image.Type.Sliced;
            muteBtnBg.pixelsPerUnitMultiplier = 1f;
            muteBtnBg.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(muteBtnBg, HDungeonUITheme.ButtonStyle.Icon, 1f);
        }
        muteBtnBg.raycastTarget = true;

        var mbBtn = muteBtnObj.GetComponent<Button>();
        mbBtn.transition = Selectable.Transition.None;
        mbBtn.onClick.AddListener(onMuteToggled);

        GameObject mbTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        mbTxtObj.transform.SetParent(muteBtnObj.transform, false);
        var mbtRect = mbTxtObj.GetComponent<RectTransform>();
        mbtRect.anchorMin = Vector2.zero;
        mbtRect.anchorMax = Vector2.one;
        mbtRect.offsetMin = Vector2.zero;
        mbtRect.offsetMax = Vector2.zero;

        muteBtnText = mbTxtObj.GetComponent<TextMeshProUGUI>();
        muteBtnText.text = "<b>켜짐</b>";
        muteBtnText.fontSize = 18f;
        muteBtnText.alignment = TextAlignmentOptions.Center;
        muteBtnText.color = new Color(0.235f, 0.086f, 0.118f, 1f);
        muteBtnText.raycastTarget = false;
        if (fontAsset != null) muteBtnText.font = fontAsset;

        // 3. 슬라이더 생성
        GameObject sliderObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObj.transform.SetParent(rowObj.transform, false);
        var slRect = sliderObj.GetComponent<RectTransform>();
        slRect.anchorMin = new Vector2(0.5f, 0f);
        slRect.anchorMax = new Vector2(0.5f, 0f);
        slRect.pivot = new Vector2(0.5f, 0f);
        slRect.anchoredPosition = new Vector2(0f, 8f);
        slRect.sizeDelta = new Vector2(656f, 28f);

        slider = sliderObj.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;

        // Track Background
        GameObject trackBg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        trackBg.transform.SetParent(sliderObj.transform, false);
        var tbRect = trackBg.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0f, 0.28f);
        tbRect.anchorMax = new Vector2(1f, 0.72f);
        tbRect.offsetMin = Vector2.zero;
        tbRect.offsetMax = Vector2.zero;
        var tbImg = trackBg.GetComponent<Image>();
        tbImg.color = HDungeonUITheme.Track;
        tbImg.raycastTarget = true;

        // Fill Area & Fill
        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObj.transform, false);
        var faRect = fillArea.GetComponent<RectTransform>();
        faRect.anchorMin = new Vector2(0f, 0.28f);
        faRect.anchorMax = new Vector2(1f, 0.72f);
        faRect.offsetMin = Vector2.zero;
        faRect.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(fillArea.transform, false);
        var fRect = fillObj.GetComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;
        var fImg = fillObj.GetComponent<Image>();
        fImg.color = themeColor;
        fImg.raycastTarget = false;

        // Handle Slide Area & Handle
        GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderObj.transform, false);
        var haRect = handleArea.GetComponent<RectTransform>();
        haRect.anchorMin = Vector2.zero;
        haRect.anchorMax = Vector2.one;
        haRect.offsetMin = new Vector2(16f, 0f);
        haRect.offsetMax = new Vector2(-16f, 0f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObj.transform.SetParent(handleArea.transform, false);
        var hRect = handleObj.GetComponent<RectTransform>();
        hRect.sizeDelta = new Vector2(36f, 8f);
        var hImg = handleObj.GetComponent<Image>();
        hImg.color = Color.white;
        hImg.raycastTarget = true;

        slider.fillRect = fRect;
        slider.handleRect = hRect;
        slider.targetGraphic = hImg;
        slider.direction = Slider.Direction.LeftToRight;

        HDungeonUITheme.StyleSlider(slider);

        slider.onValueChanged.AddListener(onSliderChanged);
    }

    private void CreateActionButton(Transform parent, string name, string richText, HDungeonUITheme.ButtonStyle style, Action onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent, false);

        var le = btnObj.GetComponent<LayoutElement>();
        le.preferredHeight = 62f;
        le.flexibleWidth = 1f;

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, style, 1f);
        img.raycastTarget = true;

        var dBtn = btnObj.AddComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            dBtn.AnimateClick(() => onClick?.Invoke());
        });

        GameObject tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        var tmp = tObj.GetComponent<TextMeshProUGUI>();
        tmp.text = richText;
        tmp.fontSize = 24f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (fontAsset != null) tmp.font = fontAsset;
    }

    private void SyncValuesFromSoundManager()
    {
        UpdateAudioRowLabels();
    }

    private void UpdateAudioRowLabels()
    {
        float bgm = HSoundMng.GetBgmVolume();
        float sfx = HSoundMng.GetSfxVolume();
        bool bgmMuted = HSoundMng.IsBgmMuted();
        bool sfxMuted = HSoundMng.IsSfxMuted();

        if (_bgmSlider != null)
            _bgmSlider.SetValueWithoutNotify(bgmMuted ? 0f : bgm);

        if (_sfxSlider != null)
            _sfxSlider.SetValueWithoutNotify(sfxMuted ? 0f : sfx);

        if (_bgmValText != null)
            _bgmValText.text = bgmMuted ? "<color=#A8977E>음소거</color>" : $"{Mathf.RoundToInt(bgm * 100f)}%";

        if (_sfxValText != null)
            _sfxValText.text = sfxMuted ? "<color=#A8977E>음소거</color>" : $"{Mathf.RoundToInt(sfx * 100f)}%";

        ApplyPillToggleVisual(_bgmMuteBtnText, _bgmMuteBtnBg, bgmMuted, "음소거", "켜짐");
        ApplyPillToggleVisual(_sfxMuteBtnText, _sfxMuteBtnBg, sfxMuted, "음소거", "켜짐");
    }

    private void CreateGuideSection(Transform winTransform)
    {
        GameObject guideSection = new GameObject("GuideSection", typeof(RectTransform));
        guideSection.transform.SetParent(winTransform, false);
        var gRect = guideSection.GetComponent<RectTransform>();
        gRect.anchorMin = new Vector2(0.5f, 1f);
        gRect.anchorMax = new Vector2(0.5f, 1f);
        gRect.pivot = new Vector2(0.5f, 1f);
        gRect.anchoredPosition = new Vector2(0f, -308f);
        gRect.sizeDelta = new Vector2(692f, 114f);

        GameObject gTitle = new GameObject("SectionTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        gTitle.transform.SetParent(guideSection.transform, false);
        var gtRect = gTitle.GetComponent<RectTransform>();
        gtRect.anchorMin = new Vector2(0f, 1f);
        gtRect.anchorMax = new Vector2(0f, 1f);
        gtRect.pivot = new Vector2(0f, 1f);
        gtRect.anchoredPosition = new Vector2(4f, 0f);
        gtRect.sizeDelta = new Vector2(500f, 26f);

        var gtTmp = gTitle.GetComponent<TextMeshProUGUI>();
        gtTmp.text = "<b><color=#FDE68A>플레이 가이드</color></b>";
        gtTmp.fontSize = 18f;
        gtTmp.alignment = TextAlignmentOptions.Left;
        gtTmp.raycastTarget = false;
        if (fontAsset != null) gtTmp.font = fontAsset;

        GameObject rowObj = new GameObject("Row_BeginnerGuide", typeof(RectTransform), typeof(Image));
        rowObj.transform.SetParent(guideSection.transform, false);
        var rRect = rowObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 1f);
        rRect.anchorMax = new Vector2(0.5f, 1f);
        rRect.pivot = new Vector2(0.5f, 1f);
        rRect.anchoredPosition = new Vector2(0f, -30f);
        rRect.sizeDelta = new Vector2(692f, 76f);

        var rowImg = rowObj.GetComponent<Image>();
        HDungeonUITheme.StyleInset(rowImg, 1f);
        rowImg.raycastTarget = false;

        GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblObj.transform.SetParent(rowObj.transform, false);
        var lRect = lblObj.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 1f);
        lRect.anchorMax = new Vector2(0f, 1f);
        lRect.pivot = new Vector2(0f, 1f);
        lRect.anchoredPosition = new Vector2(18f, -11f);
        lRect.sizeDelta = new Vector2(360f, 30f);
        var lTmp = lblObj.GetComponent<TextMeshProUGUI>();
        lTmp.text = "<b><color=#FFF5D6>초보자 추천 배치</color></b>";
        lTmp.fontSize = 22f;
        lTmp.alignment = TextAlignmentOptions.Left;
        lTmp.raycastTarget = false;
        if (fontAsset != null) lTmp.font = fontAsset;

        GameObject descObj = new GameObject("Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
        descObj.transform.SetParent(rowObj.transform, false);
        var dRect = descObj.GetComponent<RectTransform>();
        dRect.anchorMin = new Vector2(0f, 1f);
        dRect.anchorMax = new Vector2(0f, 1f);
        dRect.pivot = new Vector2(0f, 1f);
        dRect.anchoredPosition = new Vector2(18f, -43f);
        dRect.sizeDelta = new Vector2(400f, 24f);
        var dTmp = descObj.GetComponent<TextMeshProUGUI>();
        dTmp.text = "발판 위에 추천 카드 위치 표시";
        dTmp.fontSize = 15f;
        dTmp.alignment = TextAlignmentOptions.Left;
        dTmp.color = new Color(0.81f, 0.76f, 0.65f, 1f);
        dTmp.raycastTarget = false;
        if (fontAsset != null) dTmp.font = fontAsset;

        GameObject toggleBtnObj = new GameObject("Btn_Toggle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        toggleBtnObj.transform.SetParent(rowObj.transform, false);
        var tbRect = toggleBtnObj.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(1f, 0.5f);
        tbRect.anchorMax = new Vector2(1f, 0.5f);
        tbRect.pivot = new Vector2(1f, 0.5f);
        tbRect.anchoredPosition = new Vector2(-14f, 0f);
        tbRect.sizeDelta = new Vector2(96f, 40f);

        _beginnerGuideToggleBtnBg = toggleBtnObj.GetComponent<Image>();
        var pillSprite = HDungeonUITheme.PillSprite;
        if (pillSprite != null)
        {
            _beginnerGuideToggleBtnBg.sprite = pillSprite;
            _beginnerGuideToggleBtnBg.type = Image.Type.Sliced;
            _beginnerGuideToggleBtnBg.pixelsPerUnitMultiplier = 1f;
            _beginnerGuideToggleBtnBg.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(_beginnerGuideToggleBtnBg, HDungeonUITheme.ButtonStyle.Icon, 1f);
        }
        _beginnerGuideToggleBtnBg.raycastTarget = true;

        var toggleBtn = toggleBtnObj.GetComponent<Button>();
        _beginnerGuideToggleBtn = toggleBtn;
        toggleBtn.transition = Selectable.Transition.None;
        toggleBtn.onClick.AddListener(() =>
        {
            bool nextEnabled = !HBeginnerGuideController.IsBeginnerGuideEnabled;
            HBeginnerGuideController.SetBeginnerGuideEnabled(nextEnabled);
            HSoundMng.PlayButtonClick();
            UpdateBeginnerGuideToggleVisual();
        });

        GameObject tbTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tbTxtObj.transform.SetParent(toggleBtnObj.transform, false);
        var tbtRect = tbTxtObj.GetComponent<RectTransform>();
        tbtRect.anchorMin = Vector2.zero;
        tbtRect.anchorMax = Vector2.one;
        tbtRect.offsetMin = Vector2.zero;
        tbtRect.offsetMax = Vector2.zero;
        _beginnerGuideToggleBtnText = tbTxtObj.GetComponent<TextMeshProUGUI>();
        _beginnerGuideToggleBtnText.fontSize = 18f;
        _beginnerGuideToggleBtnText.alignment = TextAlignmentOptions.Center;
        _beginnerGuideToggleBtnText.raycastTarget = false;
        if (fontAsset != null) _beginnerGuideToggleBtnText.font = fontAsset;

        UpdateBeginnerGuideToggleVisual();
    }

    private void UpdateBeginnerGuideToggleVisual()
    {
        bool isEnabled = HBeginnerGuideController.IsBeginnerGuideEnabled;
        ApplyPillToggleVisual(_beginnerGuideToggleBtnText, _beginnerGuideToggleBtnBg, !isEnabled, "꺼짐", "켜짐");
    }

    private void ApplyPillToggleVisual(TextMeshProUGUI btnText, Image btnBg, bool isInactive, string inactiveLabel, string activeLabel)
    {
        if (btnText != null)
        {
            btnText.text = isInactive ? $"<b>{inactiveLabel}</b>" : $"<b>{activeLabel}</b>";
            btnText.color = isInactive ? new Color(0.353f, 0.078f, 0.078f, 1f) : new Color(0.235f, 0.086f, 0.118f, 1f);
        }

        if (btnBg != null)
        {
            Color targetColor = isInactive ? MutedTint : Color.white;
            btnBg.color = targetColor;
            var uiBtn = btnBg.GetComponent<HDungeonUIButton>();
            if (uiBtn != null) uiBtn.SetNormalColor(targetColor);
        }
    }
}
