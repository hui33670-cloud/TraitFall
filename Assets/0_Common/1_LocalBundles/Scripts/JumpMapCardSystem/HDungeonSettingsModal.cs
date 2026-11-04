using System;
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

    private GameObject _gameActionsContainer;
    private GameObject _lobbyActionsContainer;

    private Action _onResume;
    private Action _onRestart;
    private Action _onExitToTitle;
    private Action _onOpenTutorial;

    private float _lastSfxTestTime = 0f;

    // 로비는 버튼이 4개(스토리/닉네임/초기화/닫기)라 게임 중 설정 창(550)보다 조금 더 큼. 오디오 줄과 버튼 사이 여백을 쓰므로 한 줄 전체(62)만큼 키우지 않음
    private const float LobbyWindowHeight = 700f;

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
        inst.SyncValuesFromSoundManager();

        if (inst._gameActionsContainer != null)
            inst._gameActionsContainer.SetActive(isGameScene);
        if (inst._lobbyActionsContainer != null)
            inst._lobbyActionsContainer.SetActive(!isGameScene);

        if (inst._modalRoot.transform.Find("Window") is RectTransform winRect)
winRect.sizeDelta = new Vector2(640f, isGameScene ? 600f : LobbyWindowHeight);

        // 타이틀 화면 위에 설정 창이 열릴 때 뒤쪽 메뉴 버튼(게임 종료 등)이 창 하단 테두리와 겹쳐 보이지 않도록 잠시 숨김
        if (!isGameScene && HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
        {
            var menu = HDungeonStageSelectHUD.Instance.titlePanel.transform.Find("MenuContainer");
            if (menu != null) menu.gameObject.SetActive(false);
        }

        inst._modalRoot.SetActive(true);
        inst._modalRoot.transform.SetAsLastSibling();

        if (HSoundMng.I != null)
            HSoundMng.PlayEffect(SoundClipNames.Open);
    }

    /// <summary>
    /// 환경 설정 모달 닫기
    /// </summary>
    public static void Close()
    {
        if (HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
        {
            var menu = HDungeonStageSelectHUD.Instance.titlePanel.transform.Find("MenuContainer");
            if (menu != null) menu.gameObject.SetActive(true);
        }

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

        // 씬 내 잔류 모달 바인딩 및 즉시 숨김
        BindAndHideExistingModal();
    }

    private void BindAndHideExistingModal()
    {
        if (_modalRoot == null)
        {
            var existing = GameObject.Find("SettingsModalRoot");
            if (existing != null)
            {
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
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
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

        if (_modalRoot != null) return;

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

        // 1. 전체 화면 Dim 배경
        // 주의: Button 컴포넌트를 부착하지 않음으로써 배경/빈 공간 터치로 닫히는 현상을 완전히 방지합니다.
        // raycastTarget은 true로 유지하여 후방 게임/로비 클릭을 안전하게 차단합니다.
        _modalRoot = new GameObject("SettingsModalRoot", typeof(RectTransform), typeof(Image));
        _modalRoot.hideFlags = HideFlags.DontSave;
        _modalRoot.transform.SetParent(targetCanvas.transform, false);

        var mRect = _modalRoot.GetComponent<RectTransform>();
        mRect.anchorMin = Vector2.zero;
        mRect.anchorMax = Vector2.one;
        mRect.offsetMin = Vector2.zero;
        mRect.offsetMax = Vector2.zero;

        var mImg = _modalRoot.GetComponent<Image>();
        HDungeonUITheme.StyleDim(mImg);
        mImg.raycastTarget = true;

        // 카드 핸드 등 같은 Canvas의 다른 HUD보다 항상 위에 그려지도록 정렬 분리
        var modalCanvas = _modalRoot.AddComponent<Canvas>();
        modalCanvas.overrideSorting = true;
        modalCanvas.sortingOrder = 900;
        _modalRoot.AddComponent<GraphicRaycaster>();

        // 2. 중앙 윈도우 패널 (모바일 터치 최적화 600 x 550)
        GameObject winObj = new GameObject("Window", typeof(RectTransform), typeof(Image));
        winObj.transform.SetParent(_modalRoot.transform, false);

        var wRect = winObj.GetComponent<RectTransform>();
        wRect.anchorMin = new Vector2(0.5f, 0.5f);
        wRect.anchorMax = new Vector2(0.5f, 0.5f);
        wRect.pivot = new Vector2(0.5f, 0.5f);
        wRect.anchoredPosition = Vector2.zero;
        wRect.sizeDelta = new Vector2(640f, 600f);

        var wImg = winObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(wImg, 1.2f);
        wImg.raycastTarget = true;

        // 상단 청동 헤더 띠 (우측 닫기 X 버튼과 겹치지 않도록 우측 여백 분리)
        GameObject headerBand = new GameObject("HeaderBand", typeof(RectTransform), typeof(Image));
        headerBand.transform.SetParent(winObj.transform, false);
        var hbRect = headerBand.GetComponent<RectTransform>();
        hbRect.anchorMin = new Vector2(0f, 1f);
        hbRect.anchorMax = new Vector2(1f, 1f);
        hbRect.pivot = new Vector2(0.5f, 1f);
        hbRect.offsetMin = new Vector2(28f, -72f);
        hbRect.offsetMax = new Vector2(-88f, -24f);
        var hbImg = headerBand.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(hbImg);
        hbImg.raycastTarget = false;

        // 3. 타이틀 헤더 (HeaderBand 중앙 정렬)
        GameObject titleObj = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerBand.transform, false);
        var tRect = titleObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(28f, 0f);
        tRect.offsetMax = new Vector2(-28f, 0f);

        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = $"<b><color={HDungeonUITheme.GoldHex}>환경 설정</color></b>";
        tTmp.fontSize = 26f;
        tTmp.characterSpacing = 4f;
        tTmp.alignment = TextAlignmentOptions.Center;
        tTmp.raycastTarget = false;
        if (fontAsset != null) tTmp.font = fontAsset;

        // 닫기 X 버튼 (HeaderBand 우측에 독립 배치하여 테두리/장식 겹침 방지)
        GameObject closeBtnObj = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        closeBtnObj.transform.SetParent(winObj.transform, false);
        var cRect = closeBtnObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(1f, 1f);
        cRect.anchorMax = new Vector2(1f, 1f);
        cRect.pivot = new Vector2(1f, 1f);
        cRect.anchoredPosition = new Vector2(-28f, -24f);
        cRect.sizeDelta = new Vector2(54f, 54f);

        var cImg = closeBtnObj.GetComponent<Image>();
        cImg.raycastTarget = true;

        var cBtn = closeBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(cImg, HDungeonUITheme.ButtonStyle.Icon, 1.8f);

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
        xTmp.fontSize = 24f;
        xTmp.alignment = TextAlignmentOptions.Center;
        xTmp.color = HDungeonUITheme.Gold;
        xTmp.raycastTarget = false;
        if (fontAsset != null) xTmp.font = fontAsset;

        // 4. 사운드 설정 영역
        GameObject soundSection = new GameObject("SoundSection", typeof(RectTransform));
        soundSection.transform.SetParent(winObj.transform, false);
        var sRect = soundSection.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0.5f, 1f);
        sRect.anchorMax = new Vector2(0.5f, 1f);
        sRect.pivot = new Vector2(0.5f, 1f);
        sRect.anchoredPosition = new Vector2(0f, -86f);
        sRect.sizeDelta = new Vector2(560f, 240f);

        // 섹션 서브타이틀
        GameObject sTitle = new GameObject("SectionTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        sTitle.transform.SetParent(soundSection.transform, false);
        var stRect = sTitle.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(0f, 1f);
        stRect.anchorMax = new Vector2(0f, 1f);
        stRect.pivot = new Vector2(0f, 1f);
        stRect.anchoredPosition = new Vector2(10f, 0f);
        stRect.sizeDelta = new Vector2(440f, 22f);

        var stTmp = sTitle.GetComponent<TextMeshProUGUI>();
        stTmp.text = "<b><color=#FFB35C>사운드 설정 (AUDIO)</color></b>";
        stTmp.fontSize = 14f;
        stTmp.alignment = TextAlignmentOptions.Left;
        stTmp.raycastTarget = false;
        if (fontAsset != null) stTmp.font = fontAsset;

        // BGM 슬라이더 행 (-32f)
        CreateAudioRow(soundSection.transform, "BGM", "배경음악 (BGM)", -32f,
            HDungeonUITheme.EmberLight,
            out _bgmSlider, out _bgmValText, out _bgmMuteBtnText, out _bgmMuteBtnBg,
            onSliderChanged: val =>
            {
                HSoundMng.SetBgmVolume(val);
                UpdateAudioRowLabels();
            },
            onMuteToggled: () =>
            {
                bool current = HSoundMng.IsBgmMuted();
                HSoundMng.SetMute(HSoundMng.IsSfxMuted(), !current);
                UpdateAudioRowLabels();
            });

        // SFX 슬라이더 행 (-114f)
        CreateAudioRow(soundSection.transform, "SFX", "효과음 (SFX)", -114f,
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
                bool current = HSoundMng.IsSfxMuted();
                HSoundMng.SetMute(!current, HSoundMng.IsBgmMuted());
                UpdateAudioRowLabels();
            });

        // 5. 인게임 전용 액션 버튼 컨테이너 (하단)
        _gameActionsContainer = new GameObject("GameActions", typeof(RectTransform));
        _gameActionsContainer.transform.SetParent(winObj.transform, false);
        var gaRect = _gameActionsContainer.GetComponent<RectTransform>();
        gaRect.anchorMin = new Vector2(0.5f, 0f);
        gaRect.anchorMax = new Vector2(0.5f, 0f);
        gaRect.pivot = new Vector2(0.5f, 0f);
        gaRect.anchoredPosition = new Vector2(0f, 32f);
        gaRect.sizeDelta = new Vector2(560f, 190f);

        var vLayout = _gameActionsContainer.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing = 10f;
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

        CreateActionButton(_gameActionsContainer.transform, "Btn_Restart", "<b><color=#FBBF24>다시 도전</color></b>",
            HDungeonUITheme.ButtonStyle.Secondary, () =>
            {
                Close();
                _onRestart?.Invoke();
            });

        CreateActionButton(_gameActionsContainer.transform, "Btn_ToTitle", "<b><color=#E8705A>타이틀로</color></b>",
            HDungeonUITheme.ButtonStyle.Danger, () =>
            {
                Close();
                _onExitToTitle?.Invoke();
            });

        // 6. 로비/타이틀 전용 액션 버튼 컨테이너 (타이틀에 던전 탐험·조작 가이드 버튼이 있으므로 스토리/초기화/닫기 3종 구성)
        _lobbyActionsContainer = new GameObject("LobbyActions", typeof(RectTransform));
        _lobbyActionsContainer.transform.SetParent(winObj.transform, false);
        var laRect = _lobbyActionsContainer.GetComponent<RectTransform>();
        laRect.anchorMin = new Vector2(0.5f, 0f);
        laRect.anchorMax = new Vector2(0.5f, 0f);
        laRect.pivot = new Vector2(0.5f, 0f);
        laRect.anchoredPosition = new Vector2(0f, 32f);
laRect.sizeDelta = new Vector2(560f, 320f);

        var laVLayout = _lobbyActionsContainer.AddComponent<VerticalLayoutGroup>();
        laVLayout.spacing = 10f;
        laVLayout.childAlignment = TextAnchor.MiddleCenter;
        laVLayout.childControlWidth = true;
        laVLayout.childControlHeight = true;
        laVLayout.childForceExpandWidth = true;
        laVLayout.childForceExpandHeight = false;

        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyRanking", "<b><color=#FBBF24>명예의 전당 (랭킹)</color></b>",
            HDungeonUITheme.ButtonStyle.Secondary, () =>
            {
                Close();
                if (HDungeonStageSelectHUD.Instance != null)
                {
                    HDungeonStageSelectHUD.Instance.ShowRanking();
                }
            });

        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyStory", "<b><color=#FAE6B3>오프닝 스토리 다시보기</color></b>",
            HDungeonUITheme.ButtonStyle.Secondary, () =>
            {
                Close();
                HDungeonStoryIntroCutscene.ShowCutscene();
            });

        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyNickname", "<b><color=#FAE6B3>닉네임 변경</color></b>",
            HDungeonUITheme.ButtonStyle.Secondary, () =>
            {
                Close();
                HNicknameModal.Show(false);
            });
        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyReset", "<b><color=#E8705A>던전 진행도 초기화</color></b>",
            HDungeonUITheme.ButtonStyle.Danger, () =>
            {
                PlayerPrefs.SetInt("UnlockedStage", 1);
                HStageRecordStore.Reset();
                HClearRecordBoard.Reset();
                PlayerPrefs.SetInt("SelectedStage", 1);
                PlayerPrefs.SetInt("TutorialCompleted", 0);
                PlayerPrefs.SetInt("IntroStorySeen", 0);
                PlayerPrefs.Save();
                Close();
                if (HDungeonStageSelectHUD.Instance != null)
                {
                    HDungeonStageSelectHUD.Instance.RefreshStageSelectButtons();
                    HDungeonStageSelectHUD.Instance.BuildDungeonUI();
                    HDungeonStageSelectHUD.Instance.ShowTitle();
                    HDungeonStageSelectHUD.Instance.PlayIntroCutscene();
                }
                else
                {
                    HDungeonStoryIntroCutscene.ShowCutscene();
                }
            });

        CreateActionButton(_lobbyActionsContainer.transform, "Btn_LobbyClose", "<b><color=#FFF4D0>설정 닫기</color></b>",
            HDungeonUITheme.ButtonStyle.Primary, () =>
            {
                Close();
            });

        _modalRoot.SetActive(false);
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
        GameObject rowObj = new GameObject("Row_" + rowId, typeof(RectTransform));
        rowObj.transform.SetParent(parent, false);
        var rRect = rowObj.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 1f);
        rRect.anchorMax = new Vector2(0.5f, 1f);
        rRect.pivot = new Vector2(0.5f, 1f);
        rRect.anchoredPosition = new Vector2(0f, posY);
        rRect.sizeDelta = new Vector2(550f, 76f);

        // 1. 라벨 및 퍼센트 텍스트
        GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblObj.transform.SetParent(rowObj.transform, false);
        var lRect = lblObj.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 1f);
        lRect.anchorMax = new Vector2(0f, 1f);
        lRect.pivot = new Vector2(0f, 1f);
        lRect.anchoredPosition = new Vector2(4f, 0f);
        lRect.sizeDelta = new Vector2(240f, 26f);

        var lTmp = lblObj.GetComponent<TextMeshProUGUI>();
        lTmp.text = $"<b><color=#EADBC0>{rowTitle}</color></b>";
        lTmp.fontSize = 18.5f;
        lTmp.alignment = TextAlignmentOptions.Left;
        lTmp.raycastTarget = false;
        if (fontAsset != null) lTmp.font = fontAsset;

        GameObject valObj = new GameObject("ValueText", typeof(RectTransform), typeof(TextMeshProUGUI));
        valObj.transform.SetParent(rowObj.transform, false);
        var vRect = valObj.GetComponent<RectTransform>();
        vRect.anchorMin = new Vector2(1f, 1f);
        vRect.anchorMax = new Vector2(1f, 1f);
        vRect.pivot = new Vector2(1f, 1f);
        vRect.anchoredPosition = new Vector2(-102f, 0f);
        vRect.sizeDelta = new Vector2(85f, 26f);

        valText = valObj.GetComponent<TextMeshProUGUI>();
        valText.text = "100%";
        valText.fontSize = 18.5f;
        valText.alignment = TextAlignmentOptions.Right;
        valText.color = themeColor;
        valText.raycastTarget = false;
        if (fontAsset != null) valText.font = fontAsset;

        // 2. 음소거 토글 버튼 (우측 상단 88x32)
        GameObject muteBtnObj = new GameObject("Btn_Mute", typeof(RectTransform), typeof(Image), typeof(Button));
        muteBtnObj.transform.SetParent(rowObj.transform, false);
        var mbRect = muteBtnObj.GetComponent<RectTransform>();
        mbRect.anchorMin = new Vector2(1f, 1f);
        mbRect.anchorMax = new Vector2(1f, 1f);
        mbRect.pivot = new Vector2(1f, 1f);
        mbRect.anchoredPosition = new Vector2(-6f, 2f);
        mbRect.sizeDelta = new Vector2(96f, 36f);

        muteBtnBg = muteBtnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(muteBtnBg, HDungeonUITheme.ButtonStyle.Icon, 2.2f);
        muteBtnBg.raycastTarget = true;

        var mbBtn = muteBtnObj.GetComponent<Button>();
        mbBtn.onClick.AddListener(onMuteToggled);

        GameObject mbTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        mbTxtObj.transform.SetParent(muteBtnObj.transform, false);
        var mbtRect = mbTxtObj.GetComponent<RectTransform>();
        mbtRect.anchorMin = Vector2.zero;
        mbtRect.anchorMax = Vector2.one;
        mbtRect.offsetMin = Vector2.zero;
        mbtRect.offsetMax = Vector2.zero;

        muteBtnText = mbTxtObj.GetComponent<TextMeshProUGUI>();
        muteBtnText.text = "<b>ON</b>";
        muteBtnText.fontSize = 16f;
        muteBtnText.alignment = TextAlignmentOptions.Center;
        muteBtnText.color = Color.white;
        muteBtnText.raycastTarget = false;
        if (fontAsset != null) muteBtnText.font = fontAsset;

        // 3. 슬라이더 생성 (가로 510 x 높이 28)
        GameObject sliderObj = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObj.transform.SetParent(rowObj.transform, false);
        var slRect = sliderObj.GetComponent<RectTransform>();
        slRect.anchorMin = new Vector2(0.5f, 0f);
        slRect.anchorMax = new Vector2(0.5f, 0f);
        slRect.pivot = new Vector2(0.5f, 0f);
        slRect.anchoredPosition = new Vector2(0f, 4f);
        slRect.sizeDelta = new Vector2(550f, 32f);

        slider = sliderObj.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;

        // Track Background
        GameObject trackBg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        trackBg.transform.SetParent(sliderObj.transform, false);
        var tbRect = trackBg.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0f, 0.22f);
        tbRect.anchorMax = new Vector2(1f, 0.78f);
        tbRect.offsetMin = Vector2.zero;
        tbRect.offsetMax = Vector2.zero;
        var tbImg = trackBg.GetComponent<Image>();
        tbImg.color = HDungeonUITheme.Track;
        tbImg.raycastTarget = true;

        // Fill Area & Fill
        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObj.transform, false);
        var faRect = fillArea.GetComponent<RectTransform>();
        faRect.anchorMin = new Vector2(0f, 0.22f);
        faRect.anchorMax = new Vector2(1f, 0.78f);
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
        haRect.offsetMin = new Vector2(10f, 0f);
        haRect.offsetMax = new Vector2(-10f, 0f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObj.transform.SetParent(handleArea.transform, false);
        var hRect = handleObj.GetComponent<RectTransform>();
        hRect.sizeDelta = new Vector2(40f, 40f);
        var hImg = handleObj.GetComponent<Image>();
        hImg.color = Color.white;
        hImg.raycastTarget = true;

        slider.fillRect = fRect;
        slider.handleRect = hRect;
        slider.targetGraphic = hImg;
        slider.direction = Slider.Direction.LeftToRight;

        HDungeonUITheme.StyleSlider(slider);
        fImg.color = Color.Lerp(themeColor, Color.white, 0.25f);

        slider.onValueChanged.AddListener(onSliderChanged);
    }

    private void CreateActionButton(Transform parent, string name, string richText, HDungeonUITheme.ButtonStyle style, Action onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent, false);

        var le = btnObj.GetComponent<LayoutElement>();
        le.preferredHeight = 56f;
        le.flexibleWidth = 1f;

        var img = btnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(img, style, 1.3f);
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
        tmp.fontSize = 19f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        if (fontAsset != null) tmp.font = fontAsset;
    }

    private void SyncValuesFromSoundManager()
    {
        float bgm = HSoundMng.GetBgmVolume();
        float sfx = HSoundMng.GetSfxVolume();

        if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(bgm);
        if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(sfx);

        UpdateAudioRowLabels();
    }

    private void UpdateAudioRowLabels()
    {
        float bgm = HSoundMng.GetBgmVolume();
        float sfx = HSoundMng.GetSfxVolume();
        bool bgmMuted = HSoundMng.IsBgmMuted();
        bool sfxMuted = HSoundMng.IsSfxMuted();

        if (_bgmValText != null)
            _bgmValText.text = bgmMuted ? "<color=#A8977E>음소거</color>" : $"{Mathf.RoundToInt(bgm * 100f)}%";

        if (_sfxValText != null)
            _sfxValText.text = sfxMuted ? "<color=#A8977E>음소거</color>" : $"{Mathf.RoundToInt(sfx * 100f)}%";

        if (_bgmMuteBtnText != null)
            _bgmMuteBtnText.text = bgmMuted ? "<b><color=#E8705A>MUTE</color></b>" : "<b><color=#FFB35C>ON</color></b>";

        if (_bgmMuteBtnBg != null)
            _bgmMuteBtnBg.color = bgmMuted ? MutedTint : Color.white;

        if (_sfxMuteBtnText != null)
            _sfxMuteBtnText.text = sfxMuted ? "<b><color=#E8705A>MUTE</color></b>" : "<b><color=#FFB35C>ON</color></b>";

        if (_sfxMuteBtnBg != null)
            _sfxMuteBtnBg.color = sfxMuted ? MutedTint : Color.white;
    }
}
