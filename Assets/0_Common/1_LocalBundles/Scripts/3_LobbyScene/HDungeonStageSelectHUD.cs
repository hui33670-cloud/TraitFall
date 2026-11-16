using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 메인 타이틀 및 3D 맵 구조 캐러셀(Carousel) 스테이지 선택 UI 관리자.
/// - 높은 가시성과 명쾌한 정보 위계를 위해 다크 옵시디언 고대비 패널 + 골드 프레임 + 큼직한 타이포그래피 적용
/// - 중앙 3D 부유 섬 디오라마를 가리지 않도록 상단/좌우/하단 레이아웃 여백 완벽 분리
/// - 폰트 미지원 특수문자(이모지 등) 사용을 원천 배제하여 □ 깨짐 경고 완벽 제거
/// </summary>
public class HDungeonStageSelectHUD : MonoBehaviour
{
    private static HDungeonStageSelectHUD _instance;
    public static HDungeonStageSelectHUD Instance
    {
        get
        {
            if (_instance == null) _instance = FindFirstObjectByType<HDungeonStageSelectHUD>();
            return _instance;
        }
        private set { _instance = value; }
    }

    [Header("[폰트 에셋]")]
    public TMP_FontAsset koreanFont;
    public TMP_FontAsset headerFont;

    [Header("[던전 UI 스프라이트]")]
    public Sprite bgTitleSprite;
    public Sprite bgStagesSprite;
    public Sprite bannerHeaderSprite;
    public Sprite btnMenuSprite;
    public Sprite btnBackSprite;
    public Sprite btnClearedSprite;
    public Sprite btnActiveSprite;
    public Sprite btnLockedSprite;
    public Sprite panelStoneSprite;
    public Sprite sliderTrackSprite;
    public Sprite sliderFillSprite;
    public Sprite avatarGuideSprite;
    public Sprite cardFrameSprite;

    [Header("[UI 패널 프리팹 / 씬 오브젝트 (SafeAreaPanel 관리)]")]
    [Tooltip("SafeAreaPanel 아래에 프리팹으로 배치된 오브젝트가 있으면 자동으로 우선 연결하여 사용합니다.")]
    public GameObject titlePanel;
    public GameObject stageSelectPanel;
    public GameObject subStageSelectPanel;
    public GameObject rankingPanel;
    private HDungeonRankingPanel _rankingPanelView;

    [Header("[상태]")]
    public int totalStages = 5;

    private Transform _safeAreaContentTransform;
    private Transform _fullscreenBgTransform;
    private Image _fullscreenBgImage;
    private HDungeonAtmosphereVFX _atmosphereVFX;

    // 캐러셀 UI 컴포넌트
    private RawImage _dioramaRawImage;

    // 좌측 하단 원정 별 진행도
    private TextMeshProUGUI _starRewardsText;
    private RectTransform _starGaugeFillRect;
    private Image _starRewardsFill;
    private TextMeshProUGUI _starGaugeNumberText;

    // 상단 층별 스텝 내비게이션 노드 (1~5)
    private readonly Image[] _stepNodeBgs = new Image[5];
    private readonly Outline[] _stepNodeOutlines = new Outline[5];
    private readonly TextMeshProUGUI[] _stepNodeLabels = new TextMeshProUGUI[5];
    private readonly TextMeshProUGUI[] _stepNodeSubLabels = new TextMeshProUGUI[5];

    // 좌우 화살표
    private Button _btnPrevStage;
    private Button _btnNextStage;
    private CanvasGroup _arrowLeftCg;
    private CanvasGroup _arrowRightCg;

    // 하단 중앙 스테이지 브리핑 카드 컴포넌트
    private Image _statusBadgeBg;
    private TextMeshProUGUI _stageStatusText;
    private TextMeshProUGUI _stageTitleText;
    private TextMeshProUGUI _stageCrestStarsText;
    private TextMeshProUGUI _stageDescText;
    private TextMeshProUGUI _stageRecordText;
    private TextMeshProUGUI _stageCardsInfoText;

    // 우측 하단 입장 액션 버튼
    private Button _btnPlay;
    private Image _btnPlayImg;
    private TextMeshProUGUI _btnPlayText;
    private TextMeshProUGUI _btnPlaySubText;

    private GameObject _toastRoot;
    private TextMeshProUGUI _toastText;
    private CanvasGroup _toastCg;

    private JumpMapStageDatabase _stageDb;

    private void Awake()
    {
        Instance = this;
        totalStages = 5;

        int unlocked = PlayerPrefs.GetInt("UnlockedStage", 1);
        if (unlocked > totalStages)
        {
            PlayerPrefs.SetInt("UnlockedStage", totalStages);
            PlayerPrefs.Save();
        }

        EnsureAssets();
        FindOrCreateCanvas();
    }

    private void Start()
    {
        totalStages = 5;
        BuildDungeonUI();

        if (PlayerPrefs.GetInt("OpenRankingOnLobby", 0) == 1)
        {
            PlayerPrefs.DeleteKey("OpenRankingOnLobby");
            PlayerPrefs.Save();
            ShowRanking();
        }
        else
        {
            ShowTitle();
        }

        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 1.0f);
        PlayIntroCutsceneIfFirstTime();
    }

    private void Update()
    {
        CheckCheatKeys();
    }

    private float _lastCheatTime = -1f;

    private void CheckCheatKeys()
    {
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame)
        {
            TriggerClearRankingCheat();
        }
    }

    public void TriggerClearRankingCheat()
    {
        if (Time.unscaledTime - _lastCheatTime < 0.3f) return;
        _lastCheatTime = Time.unscaledTime;

        HClearRecordBoard.ClearAllRankings();
        if (_rankingPanelView != null && rankingPanel != null && rankingPanel.activeSelf)
        {
            _rankingPanelView.Refresh();
        }
        ShowToast("<b><color=#FDE047>[치트]</color></b> 현재 랭킹 데이터가 모두 삭제되었습니다! (F1)");
        HSoundMng.PlayButtonClick();
        Debug.Log("[Cheat] F1 pressed: All rankings cleared.");
    }

    private void PlayIntroCutsceneIfFirstTime()
    {
        if (PlayerPrefs.GetInt("IntroStorySeen", 0) == 0 || !HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
    }

    public void OnGameStartButtonClicked()
    {
        HSoundMng.PlayEffect(SoundClipNames.StartButton);
        if (!HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
        else
        {
            ShowStageSelect();
        }
    }

    public void StartNewGameIntroAndNameFlow()
    {
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        HDungeonStoryIntroCutscene.ShowCutscene(onComplete: () =>
        {
            HNicknameModal.Show(
                isRequired: true,
                onDone: () =>
                {
                    PlayerPrefs.SetInt("IntroStorySeen", 1);
                    PlayerPrefs.Save();

                    if (titlePanel != null)
                    {
                        var cg = titlePanel.GetComponent<CanvasGroup>();
                        if (cg != null)
                        {
                            cg.alpha = 1f;
                            cg.interactable = true;
                            cg.blocksRaycasts = true;
                        }
                    }

                    ShowStageSelect();
                }
            );
        });
    }

    private void EnsureAssets()
    {
        totalStages = 5;

        if (koreanFont == null)
        {
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (koreanFont == null) koreanFont = Resources.Load<TMP_FontAsset>("Fonts/NotoSansKR-Regular SDF");
            if (koreanFont == null) koreanFont = TMP_Settings.defaultFontAsset;
        }
        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald-Bold SDF");
            if (headerFont == null) headerFont = koreanFont;
        }

        if (bgTitleSprite == null) bgTitleSprite = Resources.Load<Sprite>("UI/bg_dungeon_title");
        if (bgStagesSprite == null) bgStagesSprite = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (bannerHeaderSprite == null) bannerHeaderSprite = HDungeonUITheme.HeaderSprite;
        if (btnMenuSprite == null) btnMenuSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.ButtonSprite(HDungeonUITheme.ButtonStyle.Primary);
        if (btnBackSprite == null) btnBackSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.RowBarSprite;
        if (btnClearedSprite == null) btnClearedSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.RowBarSprite;
        if (btnActiveSprite == null) btnActiveSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.HeaderSprite;
        if (btnLockedSprite == null) btnLockedSprite = HDungeonUITheme.RoundBtnSprite ?? HDungeonUITheme.PanelSprite;
        if (panelStoneSprite == null) panelStoneSprite = HDungeonUITheme.PanelSprite;
        if (sliderTrackSprite == null) sliderTrackSprite = HDungeonUITheme.TrackSprite;
        if (sliderFillSprite == null) sliderFillSprite = HDungeonUITheme.FillSprite;
        if (avatarGuideSprite == null) avatarGuideSprite = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (cardFrameSprite == null) cardFrameSprite = HDungeonUITheme.PanelSprite;

        if (_stageDb == null) _stageDb = JumpMapStageDatabase.LoadOrCreateDatabase();
    }

    private void FindOrCreateCanvas()
    {
        var canvas = FindAnyObjectByType<Canvas>();
        Transform rootParent = null;

        var uiRoot = GameObject.Find("UIRoot");
        if (uiRoot != null)
        {
            rootParent = uiRoot.transform;
        }
        else if (canvas != null)
        {
            rootParent = canvas.transform;
        }
        else
        {
            var canvasObj = new GameObject("Dungeon_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = canvasObj.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            rootParent = canvasObj.transform;
        }

        var existingBgLayer = rootParent.Find("FullScreen_Background_Layer");
        if (existingBgLayer != null)
        {
            _fullscreenBgTransform = existingBgLayer;
        }
        else
        {
            var bgRootObj = new GameObject("FullScreen_Background_Layer", typeof(RectTransform));
            bgRootObj.transform.SetParent(rootParent, false);
            bgRootObj.transform.SetAsFirstSibling();

            var bgRect = bgRootObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            _fullscreenBgTransform = bgRootObj.transform;
        }

        var safeAreaObj = GameObject.Find("SafeAreaPanel");
        if (safeAreaObj != null)
        {
            var saComp = safeAreaObj.GetComponent<Crystal.SafeArea>();
            if (saComp == null) saComp = safeAreaObj.AddComponent<Crystal.SafeArea>();
            saComp.enabled = true;
        }

        var frontField = GameObject.Find("FrontField");
        if (frontField != null)
        {
            _safeAreaContentTransform = frontField.transform;
        }
        else if (safeAreaObj != null)
        {
            _safeAreaContentTransform = safeAreaObj.transform;
        }
        else
        {
            var saGo = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
            saGo.transform.SetParent(rootParent, false);
            var saRect = saGo.GetComponent<RectTransform>();
            saRect.anchorMin = Vector2.zero;
            saRect.anchorMax = Vector2.one;
            saRect.offsetMin = Vector2.zero;
            saRect.offsetMax = Vector2.zero;
            _safeAreaContentTransform = saGo.transform;
        }
    }

    private void EnsureFullscreenBackground()
    {
        if (_fullscreenBgTransform == null) return;

        for (int i = _fullscreenBgTransform.childCount - 1; i >= 0; i--)
        {
            var child = _fullscreenBgTransform.GetChild(i);
            if (child.name == "DungeonFullscreenBG")
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        var img = _fullscreenBgTransform.GetComponent<Image>();
        if (img == null) img = _fullscreenBgTransform.gameObject.AddComponent<Image>();
        _fullscreenBgImage = img;
        _fullscreenBgImage.color = Color.white;
        _fullscreenBgImage.preserveAspect = false;
        _fullscreenBgImage.raycastTarget = false;

        if (_fullscreenBgTransform.GetComponent<HDungeonAtmosphereVFX>() == null)
        {
            _atmosphereVFX = _fullscreenBgTransform.gameObject.AddComponent<HDungeonAtmosphereVFX>();
        }

        HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform);
    }

    public void BuildDungeonUI()
    {
        totalStages = 5;
        EnsureAssets();
        FindOrCreateCanvas();
        EnsureFullscreenBackground();

        // UIRoot 레이어별 프리팹 패널 바인딩
        //  - FixedField     : Panel_DungeonTitle (항상 떠 있는 타이틀 메뉴)
        //  - NormalField 0  : Panel_StageSelect / Panel_Ranking (타이틀 메뉴에서 여는 세부 UI)
        //  - NormalField 1  : Panel_SubStageSelect (스테이지 선택에서 여는 팝업 UI)
        // 구버전 씬 호환을 위해 지정 필드에 없으면 FrontField에서도 찾아 지정 필드로 옮깁니다.
        if (titlePanel == null) titlePanel = FindPanelInField("Panel_DungeonTitle", E_UIField.Fixed);
        if (stageSelectPanel == null) stageSelectPanel = FindPanelInField("Panel_StageSelect", E_UIField.Normal0);
        if (rankingPanel == null)
        {
            rankingPanel = FindPanelInField("Panel_Ranking", E_UIField.Normal0);
        }
        if (rankingPanel != null && _rankingPanelView == null)
        {
            _rankingPanelView = rankingPanel.GetComponent<HDungeonRankingPanel>();
        }
        if (subStageSelectPanel == null) subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);

        var oldStartBtn = GameObject.Find("GotoGameSceneBtn");
        if (oldStartBtn != null) oldStartBtn.SetActive(false);
        var oldExitBtn = GameObject.Find("ExitBtn");
        if (oldExitBtn != null) oldExitBtn.SetActive(false);

        // 1. 타이틀 화면 (기존 프리팹 패널이 없을 때만 생성)
        if (titlePanel == null)
            CreateTitlePanel();

        // 2. 3D 부유 섬 미니어처 캐러셀 스테이지 선택 화면 (기존 프리팹 패널이 없을 때만 생성)
        if (stageSelectPanel == null)
            CreateStageCarouselPanel();

        // 3. 랭킹 화면 (기존 프리팹 패널이 없을 때만 생성, 있으면 바인딩)
        if (rankingPanel == null || _rankingPanelView == null)
        {
            _rankingPanelView = HDungeonRankingPanel.Create(GetFieldOrContent(E_UIField.Normal0), koreanFont, headerFont, btnBackSprite, totalStages, ShowTitle);
            rankingPanel = _rankingPanelView.gameObject;
        }
        else
        {
            _rankingPanelView.InitializeFromPrefab(koreanFont, headerFont, totalStages, ShowTitle);
        }

        // 프리팹 패널들에 이벤트 바인딩 연결
        WirePrefabPanelEvents();
    }

    /// <summary>UIRoot 레이어 트랜스폼. 레이어가 없는 구버전 씬이면 기존 콘텐츠 부모(FrontField/SafeAreaPanel)를 반환합니다.</summary>
    private Transform GetFieldOrContent(E_UIField field)
    {
        var tr = UIMng.GetField(field);
        return tr != null ? tr : _safeAreaContentTransform;
    }

    /// <summary>
    /// 지정 레이어에서 패널(프리팹 인스턴스)을 찾고, 없으면 FrontField(구버전 배치 위치)에서 찾아 지정 레이어로 옮깁니다.
    /// </summary>
    private GameObject FindPanelInField(string panelName, E_UIField field)
    {
        var target = GetFieldOrContent(field);
        Transform found = null;
        if (target != null) found = target.Find(panelName);
        if (found == null)
        {
            var front = UIMng.GetField(E_UIField.Front);
            if (front != null) found = front.Find(panelName);
        }
        if (found == null && _safeAreaContentTransform != null) found = _safeAreaContentTransform.Find(panelName);

        if (found != null && target != null && found.parent != target)
            found.SetParent(target, false);
        return found != null ? found.gameObject : null;
    }

    /// <summary>
    /// SafeAreaPanel 하위에 프리팹으로 배치된 각 UI 패널들의 버튼 이벤트와 상태를 코드로 안전하게 연결합니다.
    /// </summary>
    private void WirePrefabPanelEvents()
    {
        // 1. 타이틀 패널 버튼 바인딩
        if (titlePanel != null)
        {
            var btnStart = titlePanel.transform.Find("TitleMenuButtons/Btn_던전 탐사 시작")?.GetComponent<Button>();
            if (btnStart != null)
            {
                btnStart.onClick.RemoveAllListeners();
                btnStart.onClick.AddListener(() => OnGameStartButtonClicked());
            }

            var btnSettings = titlePanel.transform.Find("TitleMenuButtons/Btn_설정")?.GetComponent<Button>();
            if (btnSettings != null)
            {
                btnSettings.onClick.RemoveAllListeners();
                btnSettings.onClick.AddListener(() => HDungeonSettingsModal.Open(isGameScene: false));
            }

            var btnQuit = titlePanel.transform.Find("TitleMenuButtons/Btn_게임 종료")?.GetComponent<Button>();
            if (btnQuit != null)
            {
                btnQuit.onClick.RemoveAllListeners();
                btnQuit.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    Application.Quit();
                });
            }

            var titleProfile = titlePanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (titleProfile != null)
            {
                titleProfile.onClick.RemoveAllListeners();
                titleProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }

            var topSettings = titlePanel.transform.Find("Btn_TopSettings")?.GetComponent<Button>();
            if (topSettings != null)
            {
                topSettings.onClick.RemoveAllListeners();
                topSettings.onClick.AddListener(() => HDungeonSettingsModal.Open(isGameScene: false));
            }

            var topRanking = titlePanel.transform.Find("Btn_TopRanking")?.GetComponent<Button>();
            if (topRanking != null)
            {
                topRanking.onClick.RemoveAllListeners();
                topRanking.onClick.AddListener(() => ShowRanking());
            }
        }

        // 2. 스테이지 캐러셀 선택 패널 전체 필드 & 이벤트 바인딩
        if (stageSelectPanel != null)
        {
            EnsureStageSelectBackdropDim(stageSelectPanel.transform);
            var carousel = HDungeonStagePreviewCarousel.CreateOrGet();

            // A. DioramaRawImage & 스와이프 핸들러
            var rawObj = stageSelectPanel.transform.Find("DioramaRawImage");
            if (rawObj != null)
            {
                _dioramaRawImage = rawObj.GetComponent<RawImage>();
                if (_dioramaRawImage != null && carousel != null)
                {
                    _dioramaRawImage.texture = carousel.GetRenderTexture();
                    _dioramaRawImage.color = Color.white;
                    _dioramaRawImage.raycastTarget = true;
                }

                var swipe = rawObj.GetComponent<HCarouselSwipeHandler>();
                if (swipe == null) swipe = rawObj.gameObject.AddComponent<HCarouselSwipeHandler>();
                if (carousel != null)
                {
                    swipe.Init(
                        onSwipeLeft: () => carousel.NextStage(),
                        onSwipeRight: () => carousel.PrevStage()
                    );
                }
            }

            // B. 상단 네비게이션: 뒤로가기 & 프로필 뱃지
            var btnBack = stageSelectPanel.transform.Find("Btn_BackToTitle")?.GetComponent<Button>();
            if (btnBack != null)
            {
                btnBack.onClick.RemoveAllListeners();
                btnBack.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowTitle();
                });
            }

            var stageProfile = stageSelectPanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (stageProfile != null)
            {
                stageProfile.onClick.RemoveAllListeners();
                stageProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }

            // C. 상단 3대 테마(월드) 네비게이션 바 (WorldStep_1, WorldStep_2, WorldStep_3)
            for (int i = 0; i < 3; i++)
            {
                int slotIndex = i + 1;
                var nodeTr = stageSelectPanel.transform.Find($"WorldStepNavigationBar/WorldStep_{slotIndex}");
                if (nodeTr != null)
                {
                    _stepNodeBgs[i] = nodeTr.GetComponent<Image>();
                    _stepNodeOutlines[i] = nodeTr.GetComponent<Outline>();
                    _stepNodeLabels[i] = nodeTr.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    _stepNodeSubLabels[i] = nodeTr.Find("SubStatus")?.GetComponent<TextMeshProUGUI>();

                    var nodeBtn = nodeTr.GetComponent<Button>();
                    if (nodeBtn != null)
                    {
                        nodeBtn.onClick.RemoveAllListeners();
                        nodeBtn.onClick.AddListener(() =>
                        {
                            if (carousel != null) carousel.SetIndex(slotIndex);
                        });
                    }
                }
            }

            // D. 좌/우 캐러셀 이동 화살표
            var prevTr = stageSelectPanel.transform.Find("Btn_PrevStage");
            if (prevTr != null)
            {
                _btnPrevStage = prevTr.GetComponent<Button>();
                _arrowLeftCg = prevTr.GetComponent<CanvasGroup>();
                if (_btnPrevStage != null)
                {
                    _btnPrevStage.onClick.RemoveAllListeners();
                    _btnPrevStage.onClick.AddListener(() =>
                    {
                        if (carousel != null) carousel.PrevStage();
                    });
                }
            }

            var nextTr = stageSelectPanel.transform.Find("Btn_NextStage");
            if (nextTr != null)
            {
                _btnNextStage = nextTr.GetComponent<Button>();
                _arrowRightCg = nextTr.GetComponent<CanvasGroup>();
                if (_btnNextStage != null)
                {
                    _btnNextStage.onClick.RemoveAllListeners();
                    _btnNextStage.onClick.AddListener(() =>
                    {
                        if (carousel != null) carousel.NextStage();
                    });
                }
            }

            // E. 상단 맵 이름 헤더 통합 & 중복 탭/하단 카드 비활성 정리
            ConfigureStageSelectCleanLayout(stageSelectPanel.transform);

            // F. 하단 좌측 별 수집 정보 및 게이지 바
            var starPanel = stageSelectPanel.transform.Find("BottomLeftStarAndGuidePanel");
            if (starPanel != null)
            {
                _starRewardsText = starPanel.Find("TotalStarText")?.GetComponent<TextMeshProUGUI>();
                _starGaugeFillRect = starPanel.Find("StarGaugeTrack/StarGaugeFill")?.GetComponent<RectTransform>();
                _starGaugeNumberText = starPanel.Find("StarGaugeTrack/GaugeNumberText")?.GetComponent<TextMeshProUGUI>();
            }

            // G. 던전 입장 (PLAY) 버튼
            var playTr = stageSelectPanel.transform.Find("Btn_PLAY");
            if (playTr != null)
            {
                _btnPlay = playTr.GetComponent<Button>();
                _btnPlayImg = playTr.GetComponent<Image>();
                _btnPlayText = playTr.Find("Text_Main")?.GetComponent<TextMeshProUGUI>();
                _btnPlaySubText = playTr.Find("Text_Sub")?.GetComponent<TextMeshProUGUI>();

                var playDbtn = playTr.GetComponent<HDungeonUIButton>();
                if (_btnPlay != null)
                {
                    _btnPlay.onClick.RemoveAllListeners();
                    _btnPlay.onClick.AddListener(() =>
                    {
                        PlayButtonClickSound();
                        int currentIdx = carousel != null ? carousel.CurrentIndex : 1;
                        if (playDbtn != null) playDbtn.AnimateClick(() => OnPlayButtonClicked(currentIdx));
                        else OnPlayButtonClicked(currentIdx);
                    });
                }
            }

            // H. 토스트 컨테이너
            var toastTr = stageSelectPanel.transform.Find("ToastContainer");
            if (toastTr != null)
            {
                _toastRoot = toastTr.gameObject;
                _toastText = toastTr.Find("ToastText")?.GetComponent<TextMeshProUGUI>();
                _toastCg = toastTr.GetComponent<CanvasGroup>();
            }

            // I. 캐러셀 이벤트 등록 및 즉시 갱신
            if (carousel != null)
            {
                carousel.OnStageChanged -= OnCarouselStageChanged;
                carousel.OnStageChanged += OnCarouselStageChanged;
                RefreshCarouselUI(carousel.CurrentIndex);
            }
        }

        // 3. 서브 스테이지 패널 버튼 바인딩
        if (subStageSelectPanel != null)
        {
            var btnBackWorld = subStageSelectPanel.transform.Find("Btn_BackToWorldSelect")?.GetComponent<Button>();
            if (btnBackWorld != null)
            {
                btnBackWorld.onClick.RemoveAllListeners();
                btnBackWorld.onClick.AddListener(() => ShowStageSelect());
            }

            var subProfile = subStageSelectPanel.transform.Find("UserProfileBadge")?.GetComponent<Button>();
            if (subProfile != null)
            {
                subProfile.onClick.RemoveAllListeners();
                subProfile.onClick.AddListener(() =>
                {
                    PlayButtonClickSound();
                    ShowNickNameResetConfirmPopup();
                });
            }
        }
    }

    // =========================================================================
    // 1. 타이틀 화면 (Title Panel)
    // =========================================================================
    private void CreateTitlePanel()
    {
        titlePanel = new GameObject("Panel_DungeonTitle", typeof(RectTransform));
        titlePanel.transform.SetParent(GetFieldOrContent(E_UIField.Fixed), false);

        var rect = titlePanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var headerObj = new GameObject("TitleHeaderSection", typeof(RectTransform));
        headerObj.transform.SetParent(titlePanel.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.70f);
        hRect.anchorMax = new Vector2(0.5f, 0.70f);
        hRect.pivot = new Vector2(0.5f, 0.5f);
        hRect.sizeDelta = new Vector2(1400f, 260f);

        var titleTextObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleTextObj.transform.SetParent(headerObj.transform, false);
        var tTextRect = titleTextObj.GetComponent<RectTransform>();
        tTextRect.anchorMin = new Vector2(0.5f, 0.5f);
        tTextRect.anchorMax = new Vector2(0.5f, 0.5f);
        tTextRect.pivot = new Vector2(0.5f, 0.5f);
        tTextRect.anchoredPosition = new Vector2(0f, 52f);
        tTextRect.sizeDelta = new Vector2(1400f, 150f);
        var tText = titleTextObj.GetComponent<TextMeshProUGUI>();
        tText.text = "TRAIT FALL";
        tText.fontSize = 135f;
        tText.fontStyle = FontStyles.Bold;
        tText.characterSpacing = 16f;
        tText.alignment = TextAlignmentOptions.Center;
        tText.color = new Color(0.98f, 0.90f, 0.70f, 1f);
        if (headerFont != null) tText.font = headerFont;

        titleTextObj.transform.DOScale(1.025f, 2.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        tText.DOColor(new Color(1.0f, 0.95f, 0.80f, 1f), 2.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        if (bannerHeaderSprite != null)
        {
            var divObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(headerObj.transform, false);
            var dRect = divObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0.5f);
            dRect.anchorMax = new Vector2(0.5f, 0.5f);
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.anchoredPosition = new Vector2(0f, -64f);
            dRect.sizeDelta = new Vector2(480f, 54f);
            var dImg = divObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.type = Image.Type.Sliced;
            dImg.pixelsPerUnitMultiplier = 1f;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
        }

        var subTextObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(headerObj.transform, false);
        var subRect = subTextObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -62f);
        subRect.sizeDelta = new Vector2(460f, 44f);
        var subText = subTextObj.GetComponent<TextMeshProUGUI>();
        subText.raycastTarget = false;
        subText.text = "고대 룬의 심연 던전";
        subText.fontSize = 24f;
        subText.characterSpacing = 8f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(1.0f, 0.96f, 0.84f, 1f);
        if (koreanFont != null) subText.font = koreanFont;

        var menuObj = new GameObject("TitleMenuButtons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        menuObj.transform.SetParent(titlePanel.transform, false);
        var mRect = menuObj.GetComponent<RectTransform>();
        mRect.anchorMin = new Vector2(0.5f, 0.28f);
        mRect.anchorMax = new Vector2(0.5f, 0.28f);
        mRect.pivot = new Vector2(0.5f, 0.5f);
        mRect.sizeDelta = new Vector2(680f, 316f);

        var vLayout = menuObj.GetComponent<VerticalLayoutGroup>();
        vLayout.spacing = 20f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = false;
        vLayout.childControlHeight = false;

        // 타이틀 메뉴 버튼 3종 크기/폰트 통일 (680 x 92, 폰트 36)
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFF4D0>던전 탐사 시작</color></size></b>", () => OnGameStartButtonClicked(), Color.white, 680f, 92f, 36f);
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFF4D0>설정</color></size></b>", () => HDungeonSettingsModal.Open(isGameScene: false), Color.white, 680f, 92f, 36f);
        CreateCleanMenuButton(menuObj.transform, "<b><size=36><color=#FFE4E4>게임 종료</color></size></b>", () => Application.Quit(), new Color(1.0f, 0.86f, 0.86f, 1f), 680f, 92f, 36f);

        CreateTitleProfileBadge(titlePanel.transform);
        CreateTitleTopButtons(titlePanel.transform);
        // CreateTitleProgressPanel removed from Title Screen per user feedback (progress only shown in Stage Select)
    }

    private void CreateTitleProfileBadge(Transform parent)
    {
        string currentNick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";

        // 모바일/안드로이드 터치에 최적화되도록 큼직하게 확대 (380 x 98)
        var badgeObj = new GameObject("UserProfileBadge", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        badgeObj.transform.SetParent(parent, false);
        var bRect = badgeObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0f, 1f);
        bRect.anchorMax = new Vector2(0f, 1f);
        bRect.pivot = new Vector2(0f, 1f);
        bRect.anchoredPosition = new Vector2(36f, -28f);
        bRect.sizeDelta = new Vector2(420f, 108f);

        var bImg = badgeObj.GetComponent<Image>();
        StyleHighContrastCard(badgeObj, bImg, new Color(0.08f, 0.06f, 0.05f, 0.95f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var bBtn = badgeObj.GetComponent<Button>();
        bBtn.transition = Selectable.Transition.None;
        var bNav = bBtn.navigation;
        bNav.mode = Navigation.Mode.None;
        bBtn.navigation = bNav;

        var bdBtn = badgeObj.GetComponent<HDungeonUIButton>();
        if (bdBtn != null) bdBtn.SetNormalColor(bImg.color);
        bBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            bdBtn.AnimateClick(() => ShowNickNameResetConfirmPopup());
        });

        var pObj = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        pObj.transform.SetParent(badgeObj.transform, false);
        var pRect = pObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0f, 0.5f);
        pRect.anchorMax = new Vector2(0f, 0.5f);
        pRect.pivot = new Vector2(0f, 0.5f);
        pRect.anchoredPosition = new Vector2(16f, 0f);
        pRect.sizeDelta = new Vector2(86f, 86f);
        var pImg = pObj.GetComponent<Image>();
        if (avatarGuideSprite != null) pImg.sprite = avatarGuideSprite;
        pImg.preserveAspect = true;
        pImg.raycastTarget = false;

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(badgeObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.offsetMin = new Vector2(116f, 8f);
        tRect.offsetMax = new Vector2(-16f, -8f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.text = BuildProfileBadgeText(currentNick);
        tm.lineSpacing = 4f;
        tm.alignment = TextAlignmentOptions.MidlineLeft;
        tm.raycastTarget = false;
        if (koreanFont != null) tm.font = koreanFont;
    }

    /// <summary>
    /// 플레이어 이름 클릭 시 "재설정 할까요?" 확인 팝업창을 띄우는 모달 UI.
    /// 확인 시 타이틀의 초기 닉네임 입력 화면으로 이동하며, 중복 체크 및 랭킹 자동 연동이 적용됩니다.
    /// </summary>
    private void ShowNickNameResetConfirmPopup()
    {
        // MsgBoxField의 메시지 박스로 확인 (UIRoot에 MsgBox 프리팹이 없는 구버전 씬이면 아래 자체 모달로 대체)
        bool shown = UIMng.ShowConfirm(
            "지휘관 닉네임을 재설정 할까요?\n\n기존 클리어 기록과 랭킹은 새 이름으로 자동 이관됩니다.",
            () =>
            {
                if (titlePanel != null) titlePanel.SetActive(false);
                if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
                if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
                if (rankingPanel != null) rankingPanel.SetActive(false);
                HNicknameModal.Show(isRequired: false, onDone: () => ShowTitle());
            },
            confirmLabel: "재설정");
        if (shown) return;

        var existing = GameObject.Find("Modal_NickNameResetConfirm");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing);
            else DestroyImmediate(existing);
        }

        var canvasParent = _safeAreaContentTransform != null ? _safeAreaContentTransform : transform;
        var modalObj = new GameObject("Modal_NickNameResetConfirm", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        modalObj.transform.SetParent(canvasParent, false);
        var c = modalObj.GetComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 9995;

        var mRect = modalObj.GetComponent<RectTransform>();
        mRect.anchorMin = Vector2.zero;
        mRect.anchorMax = Vector2.one;
        mRect.offsetMin = Vector2.zero;
        mRect.offsetMax = Vector2.zero;

        var dimObj = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(modalObj.transform, false);
        var dimRect = dimObj.GetComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        var dimImg = dimObj.GetComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.78f);

        var winObj = new GameObject("Window", typeof(RectTransform), typeof(Image), typeof(Outline));
        winObj.transform.SetParent(modalObj.transform, false);
        var wRect = winObj.GetComponent<RectTransform>();
        wRect.anchorMin = new Vector2(0.5f, 0.5f);
        wRect.anchorMax = new Vector2(0.5f, 0.5f);
        wRect.pivot = new Vector2(0.5f, 0.5f);
        wRect.sizeDelta = new Vector2(620f, 360f);
        var wImg = winObj.GetComponent<Image>();
        wImg.color = new Color(0.10f, 0.08f, 0.07f, 0.98f);
        var wOut = winObj.GetComponent<Outline>();
        wOut.effectColor = new Color(0.95f, 0.74f, 0.28f, 1f);
        wOut.effectDistance = new Vector2(2f, -2f);

        var tObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(winObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 1f);
        tRect.anchorMax = new Vector2(1f, 1f);
        tRect.pivot = new Vector2(0.5f, 1f);
        tRect.anchoredPosition = new Vector2(0f, -24f);
        tRect.sizeDelta = new Vector2(560f, 44f);
        var tTmp = tObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = "<b><color=#FDE68A>지휘관 닉네임 설정</color></b>";
        tTmp.fontSize = 28f;
        tTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) tTmp.font = koreanFont;

        var msgObj = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(winObj.transform, false);
        var msgRect = msgObj.GetComponent<RectTransform>();
        msgRect.anchorMin = new Vector2(0.5f, 0.5f);
        msgRect.anchorMax = new Vector2(0.5f, 0.5f);
        msgRect.pivot = new Vector2(0.5f, 0.5f);
        msgRect.anchoredPosition = new Vector2(0f, 16f);
        msgRect.sizeDelta = new Vector2(540f, 120f);
        var msgTmp = msgObj.GetComponent<TextMeshProUGUI>();
        msgTmp.text = "<b><size=28><color=#FFF4D0>재설정 할까요?</color></size></b>\n\n<size=18><color=#D1C7B7>기존 클리어 타이머 및 랭킹 데이터는\n새로 변경하는 이름으로 즉시 자동 동기화됩니다.</color></size>";
        msgTmp.fontSize = 22f;
        msgTmp.lineSpacing = 6f;
        msgTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) msgTmp.font = koreanFont;

        // 취소 버튼
        var cancelBtnObj = new GameObject("Btn_Cancel", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        cancelBtnObj.transform.SetParent(winObj.transform, false);
        var cbRect = cancelBtnObj.GetComponent<RectTransform>();
        cbRect.anchorMin = new Vector2(0.5f, 0f);
        cbRect.anchorMax = new Vector2(0.5f, 0f);
        cbRect.pivot = new Vector2(1f, 0f);
        cbRect.anchoredPosition = new Vector2(-16f, 26f);
        cbRect.sizeDelta = new Vector2(210f, 64f);
        var cbImg = cancelBtnObj.GetComponent<Image>();
        cbImg.color = new Color(0.20f, 0.16f, 0.13f, 0.98f);
        var cbOut = cancelBtnObj.AddComponent<Outline>();
        cbOut.effectColor = new Color(0.60f, 0.48f, 0.32f, 0.9f);
        var cbBtn = cancelBtnObj.GetComponent<Button>();
        cbBtn.transition = Selectable.Transition.None;
        var cbNav = cbBtn.navigation;
        cbNav.mode = Navigation.Mode.None;
        cbBtn.navigation = cbNav;
        var cbdBtn = cancelBtnObj.GetComponent<HDungeonUIButton>();
        cbdBtn.SetNormalColor(cbImg.color);
        cbBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            cbdBtn.AnimateClick(() => Destroy(modalObj));
        });
        var cbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        cbtObj.transform.SetParent(cancelBtnObj.transform, false);
        var cbtRect = cbtObj.GetComponent<RectTransform>();
        cbtRect.anchorMin = Vector2.zero;
        cbtRect.anchorMax = Vector2.one;
        cbtRect.offsetMin = Vector2.zero;
        cbtRect.offsetMax = Vector2.zero;
        var cbtTmp = cbtObj.GetComponent<TextMeshProUGUI>();
        cbtTmp.text = "<b><color=#E0D6C8>취소</color></b>";
        cbtTmp.fontSize = 24f;
        cbtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) cbtTmp.font = koreanFont;

        // 재설정(확인) 버튼
        var okBtnObj = new GameObject("Btn_Confirm", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        okBtnObj.transform.SetParent(winObj.transform, false);
        var obRect = okBtnObj.GetComponent<RectTransform>();
        obRect.anchorMin = new Vector2(0.5f, 0f);
        obRect.anchorMax = new Vector2(0.5f, 0f);
        obRect.pivot = new Vector2(0f, 0f);
        obRect.anchoredPosition = new Vector2(16f, 26f);
        obRect.sizeDelta = new Vector2(240f, 64f);
        var obImg = okBtnObj.GetComponent<Image>();
        obImg.color = new Color(0.58f, 0.38f, 0.10f, 1f);
        var obOut = okBtnObj.AddComponent<Outline>();
        obOut.effectColor = new Color(1.0f, 0.85f, 0.32f, 1f);
        var obBtn = okBtnObj.GetComponent<Button>();
        obBtn.transition = Selectable.Transition.None;
        var obNav = obBtn.navigation;
        obNav.mode = Navigation.Mode.None;
        obBtn.navigation = obNav;
        var obdBtn = okBtnObj.GetComponent<HDungeonUIButton>();
        obdBtn.SetNormalColor(obImg.color);
        obBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            obdBtn.AnimateClick(() =>
            {
                if (modalObj != null)
                {
                    if (Application.isPlaying) Destroy(modalObj);
                    else DestroyImmediate(modalObj);
                }
                // 화면 겹침 방지: 기존 타이틀/스테이지 창을 완전히 비활성화한 뒤 단독 이름 입력 화면으로 전환
                if (titlePanel != null) titlePanel.SetActive(false);
                if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
                if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
                if (rankingPanel != null) rankingPanel.SetActive(false);

                HNicknameModal.Show(isRequired: false, onDone: () =>
                {
                    ShowTitle();
                });
            });
        });
        var obtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        obtObj.transform.SetParent(okBtnObj.transform, false);
        var obtRect = obtObj.GetComponent<RectTransform>();
        obtRect.anchorMin = Vector2.zero;
        obtRect.anchorMax = Vector2.one;
        obtRect.offsetMin = Vector2.zero;
        obtRect.offsetMax = Vector2.zero;
        var obtTmp = obtObj.GetComponent<TextMeshProUGUI>();
        obtTmp.text = "<b><color=#FFF4D0>재설정(확인)</color></b>";
        obtTmp.fontSize = 24f;
        obtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) obtTmp.font = koreanFont;
    }

    private void CreateTitleTopButtons(Transform parent)
    {
        // 모바일/안드로이드 가시성을 위해 버튼 크기 및 폰트 확대 (190 x 82, 폰트 28)
        var stObj = new GameObject("Btn_TopSettings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        stObj.transform.SetParent(parent, false);
        var stRect = stObj.GetComponent<RectTransform>();
        stRect.anchorMin = new Vector2(1f, 1f);
        stRect.anchorMax = new Vector2(1f, 1f);
        stRect.pivot = new Vector2(1f, 1f);
        stRect.anchoredPosition = new Vector2(-36f, -32f);
        stRect.sizeDelta = new Vector2(210f, 88f);

        var stImg = stObj.GetComponent<Image>();
        StyleHighContrastButton(stObj, stImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var stdBtn = stObj.GetComponent<HDungeonUIButton>();
        var stBtn = stObj.GetComponent<Button>();
        stBtn.transition = Selectable.Transition.None;
        var stNav = stBtn.navigation;
        stNav.mode = Navigation.Mode.None;
        stBtn.navigation = stNav;
        if (stdBtn != null) stdBtn.SetNormalColor(stImg.color);
        stBtn.onClick.AddListener(() =>
        {
            stdBtn.AnimateClick(() => HDungeonSettingsModal.Open(isGameScene: false));
        });

        var stTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        stTextObj.transform.SetParent(stObj.transform, false);
        var sttRect = stTextObj.GetComponent<RectTransform>();
        sttRect.anchorMin = Vector2.zero;
        sttRect.anchorMax = Vector2.one;
        sttRect.offsetMin = Vector2.zero;
        sttRect.offsetMax = Vector2.zero;
        var stTmp = stTextObj.GetComponent<TextMeshProUGUI>();
        stTmp.text = "<b><color=#FFF4D0>설정</color></b>";
        stTmp.fontSize = 32f;
        stTmp.alignment = TextAlignmentOptions.Center;
        stTmp.raycastTarget = false;
        if (koreanFont != null) stTmp.font = koreanFont;

        var rkObj = new GameObject("Btn_TopRanking", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        rkObj.transform.SetParent(parent, false);
        var rkRect = rkObj.GetComponent<RectTransform>();
        rkRect.anchorMin = new Vector2(1f, 1f);
        rkRect.anchorMax = new Vector2(1f, 1f);
        rkRect.pivot = new Vector2(1f, 1f);
        rkRect.anchoredPosition = new Vector2(-266f, -32f);
        rkRect.sizeDelta = new Vector2(210f, 88f);

        var rkImg = rkObj.GetComponent<Image>();
        StyleHighContrastButton(rkObj, rkImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var rkdBtn = rkObj.GetComponent<HDungeonUIButton>();
        var rkBtn = rkObj.GetComponent<Button>();
        rkBtn.transition = Selectable.Transition.None;
        var rkNav = rkBtn.navigation;
        rkNav.mode = Navigation.Mode.None;
        rkBtn.navigation = rkNav;
        if (rkdBtn != null) rkdBtn.SetNormalColor(rkImg.color);
        rkBtn.onClick.AddListener(() =>
        {
            rkdBtn.AnimateClick(() => ShowRanking());
        });

        var rkTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        rkTextObj.transform.SetParent(rkObj.transform, false);
        var rktRect = rkTextObj.GetComponent<RectTransform>();
        rktRect.anchorMin = Vector2.zero;
        rktRect.anchorMax = Vector2.one;
        rktRect.offsetMin = Vector2.zero;
        rktRect.offsetMax = Vector2.zero;
        var rkTmp = rkTextObj.GetComponent<TextMeshProUGUI>();
        rkTmp.text = "<b><color=#FDE68A>랭킹</color></b>";
        rkTmp.fontSize = 28f;
        rkTmp.alignment = TextAlignmentOptions.Center;
        rkTmp.raycastTarget = false;
        if (koreanFont != null) rkTmp.font = koreanFont;
    }

    /// <summary>
    /// 요구사항 2: 타이틀 화면에 1~5층 개별 진행도를 독립적으로 분리하여 표시하는 패널
    /// </summary>
    private void CreateTitleProgressPanel(Transform parent)
    {
        var panelObj = new GameObject("TitleProgressSection", typeof(RectTransform), typeof(Image), typeof(Outline));
        panelObj.transform.SetParent(parent, false);
        var pRect = panelObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 0.08f);
        pRect.anchorMax = new Vector2(0.5f, 0.08f);
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.sizeDelta = new Vector2(1320f, 108f);

        var pImg = panelObj.GetComponent<Image>();
        pImg.color = new Color(0.08f, 0.06f, 0.05f, 0.96f);
        var pOut = panelObj.GetComponent<Outline>();
        pOut.effectColor = new Color(0.85f, 0.65f, 0.30f, 0.95f);
        pOut.effectDistance = new Vector2(2f, -2f);

        var hObj = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI));
        hObj.transform.SetParent(panelObj.transform, false);
        var hRect = hObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.anchoredPosition = new Vector2(0f, -8f);
        hRect.sizeDelta = new Vector2(1280f, 26f);
        var hTmp = hObj.GetComponent<TextMeshProUGUI>();
        hTmp.text = "<b><color=#FDE68A>던전 원정 층별 진행도</color></b> <size=16><color=#C8B89E>(각 스테이지별 독립 클리어 현황 & 타이머 기록)</color></size>";
        hTmp.fontSize = 18f;
        hTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) hTmp.font = koreanFont;

        int unlockedStage = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, 5);
        float chipWidth = 244f;
        float chipSpacing = 16f;
        float startX = -((chipWidth * 5f + chipSpacing * 4f) * 0.5f) + chipWidth * 0.5f;

        for (int i = 1; i <= 5; i++)
        {
            var chipObj = new GameObject($"StageChip_{i}", typeof(RectTransform), typeof(Image), typeof(Outline));
            chipObj.transform.SetParent(panelObj.transform, false);
            var cRect = chipObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0f);
            cRect.anchorMax = new Vector2(0.5f, 0f);
            cRect.pivot = new Vector2(0.5f, 0f);
            cRect.anchoredPosition = new Vector2(startX + (i - 1) * (chipWidth + chipSpacing), 12f);
            cRect.sizeDelta = new Vector2(chipWidth, 58f);

            var cImg = chipObj.GetComponent<Image>();
            var cOut = chipObj.GetComponent<Outline>();

            var rec = HStageRecordStore.Get(i);
            bool isCleared = i < unlockedStage || (rec != null && rec.bestTime > 0f);
            bool isUnlocked = i <= unlockedStage;

            if (isCleared)
            {
                cImg.color = new Color(0.12f, 0.28f, 0.16f, 0.98f);
                cOut.effectColor = new Color(0.35f, 0.85f, 0.45f, 0.95f);
            }
            else if (isUnlocked)
            {
                cImg.color = new Color(0.36f, 0.24f, 0.08f, 0.98f);
                cOut.effectColor = new Color(1.0f, 0.80f, 0.30f, 0.95f);
            }
            else
            {
                cImg.color = new Color(0.12f, 0.10f, 0.09f, 0.95f);
                cOut.effectColor = new Color(0.35f, 0.30f, 0.25f, 0.8f);
            }
            cOut.effectDistance = new Vector2(1.5f, -1.5f);

            var tObj2 = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tObj2.transform.SetParent(chipObj.transform, false);
            var tRect2 = tObj2.GetComponent<RectTransform>();
            tRect2.anchorMin = Vector2.zero;
            tRect2.anchorMax = Vector2.one;
            tRect2.offsetMin = new Vector2(6f, 2f);
            tRect2.offsetMax = new Vector2(-6f, -2f);
            var tTmp2 = tObj2.GetComponent<TextMeshProUGUI>();

            if (isCleared)
            {
                string timeStr = FormatTime(rec != null ? rec.bestTime : 0f);
                string stars = HStageRecordStore.ToRichText(rec != null ? rec.starMask : 7);
                tTmp2.text = $"<b><color=#86EFAC>{i}층 클리어</color> <size=13>{stars}</size></b>\n<b><size=17><color=#FDE68A>{timeStr}</color></size></b>";
            }
            else if (isUnlocked)
            {
                tTmp2.text = $"<b><color=#FDE047>{i}층 도전 가능</color></b>\n<size=14><color=#D1C7B7>미클리어 (--:--)</color></size>";
            }
            else
            {
                tTmp2.text = $"<b><color=#888078>{i}층 잠김</color></b>\n<size=13><color=#666058>{i - 1}층 클리어 필요</color></size>";
            }

            tTmp2.fontSize = 15f;
            tTmp2.alignment = TextAlignmentOptions.Center;
            tTmp2.lineSpacing = 2f;
            if (koreanFont != null) tTmp2.font = koreanFont;
        }
    }

    private GameObject CreateCleanMenuButton(Transform parent, string richText, Action onClick, Color textColor, float width = 720f, float height = 82f, float fontSize = 26f)
    {
        string cleanName = System.Text.RegularExpressions.Regex.Replace(richText, "<.*?>", "").Trim();
        var btnObj = new GameObject("Btn_" + cleanName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);

        var img = btnObj.GetComponent<Image>();
        if (btnMenuSprite != null)
        {
            img.sprite = btnMenuSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Primary);
        }

        var dungeonBtn = btnObj.GetComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            if (!cleanName.Contains("던전 탐사 시작") && cleanName != "설정")
                PlayButtonClickSound();
            dungeonBtn.AnimateClick(() => onClick?.Invoke());
        });

        var tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = new Vector2(30f, 0f);
        tRect.offsetMax = new Vector2(-30f, 0f);
        var tm = tObj.GetComponent<TextMeshProUGUI>();
        tm.raycastTarget = false;
        tm.text = richText;
        tm.fontSize = fontSize;
        tm.fontStyle = FontStyles.Bold;
        tm.characterSpacing = 1f;
        tm.alignment = TextAlignmentOptions.Center;
        tm.color = textColor;
        if (koreanFont != null) tm.font = koreanFont;

        return btnObj;
    }

    // =========================================================================
    // 2. 스테이지 선택 패널 (고대비·고가시성 다크 판타지 레이아웃)
    // =========================================================================
    private void CreateStageCarouselPanel()
    {
        stageSelectPanel = new GameObject("Panel_StageSelect", typeof(RectTransform));
        stageSelectPanel.transform.SetParent(GetFieldOrContent(E_UIField.Normal0), false);

        var rect = stageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 1) 3D 부유 섬 디오라마 캐러셀 생성
        var carousel = HDungeonStagePreviewCarousel.CreateOrGet();
        if (carousel != null) carousel.OnStageChanged = null;

        // 2) 3D 프리뷰 렌더 텍스처 RawImage
        var rawObj = new GameObject("DioramaRawImage", typeof(RectTransform), typeof(RawImage), typeof(HCarouselSwipeHandler));
        rawObj.transform.SetParent(stageSelectPanel.transform, false);
        var rawRect = rawObj.GetComponent<RectTransform>();
        rawRect.anchorMin = Vector2.zero;
        rawRect.anchorMax = Vector2.one;
        rawRect.offsetMin = Vector2.zero;
        rawRect.offsetMax = Vector2.zero;

        _dioramaRawImage = rawObj.GetComponent<RawImage>();
        _dioramaRawImage.texture = carousel.GetRenderTexture();
        _dioramaRawImage.color = Color.white;
        _dioramaRawImage.raycastTarget = true;

        var swipe = rawObj.GetComponent<HCarouselSwipeHandler>();
        swipe.Init(
            onSwipeLeft: () => carousel.NextStage(),
            onSwipeRight: () => carousel.PrevStage()
        );

        // 3) 상단 네비게이션 바 (좌: 프로필 카드 / 중: STAGE SELECT & 층별 탭 바 / 우: 랭킹·설정·타이틀)
        CreateTopNavigation(stageSelectPanel.transform, carousel);

        // 4) 좌/우 대형 고가시성 캐러셀 이동 버튼 (3D 섬 외곽 여백 X = ±675에 배치하여 겹침 완벽 방지)
        CreateCarouselArrows(stageSelectPanel.transform, carousel);

        // 5) 하단 3분할 고가시성 스테이지 브리핑 & 액션 바 (좌: 별 수집 & 가이드 / 중: 스테이지 브리핑 카드 / 우: 던전 입장)
        CreateBottomStageCommandBar(stageSelectPanel.transform, carousel);

        // 6) 토스트 메시지 컨테이너
        CreateToastContainer(stageSelectPanel.transform);

        // 6-2) 3D 던전 배경 위 미니어처 시인성을 높이는 다크 던전 비네트
        EnsureStageSelectBackdropDim(stageSelectPanel.transform);

        // 6-3) 상단 맵 이름 헤더 통합 & 중복 탭/하단 카드 비활성 정리
        ConfigureStageSelectCleanLayout(stageSelectPanel.transform);

        // 7) 캐러셀 이벤트 바인딩 및 즉시 갱신
        carousel.OnStageChanged += OnCarouselStageChanged;
        RefreshCarouselUI(carousel.CurrentIndex);
    }

    private void StyleHighContrastCard(GameObject obj, Image img, Color bgColor, Color borderColor)
    {
        if (panelStoneSprite != null)
        {
            img.sprite = panelStoneSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            img.color = bgColor;
            var outline = obj.GetComponent<Outline>();
            if (outline == null) outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        var shadow = obj.GetComponent<Shadow>();
        if (shadow == null) shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(0f, -4f);
    }

    private void StyleHighContrastButton(GameObject obj, Image img, Color bgColor, Color borderColor)
    {
        if (btnBackSprite != null)
        {
            img.sprite = btnBackSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
        else
        {
            img.color = bgColor;
            var outline = obj.GetComponent<Outline>();
            if (outline == null) outline = obj.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }
    }

    private void CreateTopNavigation(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // A. 좌측 상단: 지휘관 프로필 카드 (터치 시 재설정 확인 팝업 호출)
        CreateTitleProfileBadge(parent);

        // B. 중앙 상단: 테마(월드) 선택 타이틀
        var centerHeaderObj = new GameObject("TopCenterHeader", typeof(RectTransform));
        centerHeaderObj.transform.SetParent(parent, false);
        var chRect = centerHeaderObj.GetComponent<RectTransform>();
        chRect.anchorMin = new Vector2(0.5f, 1f);
        chRect.anchorMax = new Vector2(0.5f, 1f);
        chRect.pivot = new Vector2(0.5f, 1f);
        chRect.anchoredPosition = new Vector2(0f, -14f);
        chRect.sizeDelta = new Vector2(760f, 76f);

        var stTitleObj = new GameObject("StageSelectTitle", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
        stTitleObj.transform.SetParent(centerHeaderObj.transform, false);
        var sttRect = stTitleObj.GetComponent<RectTransform>();
        sttRect.anchorMin = new Vector2(0f, 0f);
        sttRect.anchorMax = new Vector2(1f, 1f);
        sttRect.offsetMin = Vector2.zero;
        sttRect.offsetMax = Vector2.zero;
        var stTitle = stTitleObj.GetComponent<TextMeshProUGUI>();
        stTitle.text = "테마(월드) 선택";
        stTitle.fontSize = 46f;
        stTitle.fontStyle = FontStyles.Bold;
        stTitle.characterSpacing = 8f;
        stTitle.alignment = TextAlignmentOptions.Center;
        stTitle.color = new Color(1.0f, 0.95f, 0.78f);
        stTitle.raycastTarget = false;
        if (koreanFont != null) stTitle.font = koreanFont;

        var stShadow = stTitleObj.GetComponent<Shadow>();
        stShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        stShadow.effectDistance = new Vector2(0f, -3f);

        // C. 상단 3대 테마(월드) 내비게이션 탭 바 (1: 던전, 2: 자연, 3: 바다)
        var stepBarObj = new GameObject("WorldStepNavigationBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        stepBarObj.transform.SetParent(parent, false);
        var sbRect = stepBarObj.GetComponent<RectTransform>();
        sbRect.anchorMin = new Vector2(0.5f, 1f);
        sbRect.anchorMax = new Vector2(0.5f, 1f);
        sbRect.pivot = new Vector2(0.5f, 1f);
        sbRect.anchoredPosition = new Vector2(0f, -92f);
        sbRect.sizeDelta = new Vector2(1060f, 76f);

        var sbBg = stepBarObj.GetComponent<Image>();
        sbBg.color = new Color(0.06f, 0.05f, 0.04f, 0.94f);
        sbBg.raycastTarget = false;

        var sbOut = stepBarObj.GetComponent<Outline>();
        sbOut.effectColor = new Color(0.65f, 0.48f, 0.22f, 0.85f);
        sbOut.effectDistance = new Vector2(1.5f, -1.5f);

        string[] worldNames = { "1. 던전 : 마왕의 성탑", "2. 자연 : 신비의 고대숲", "3. 바다 : 심연의 침묵해" };
        float nodeWidth = 328f;
        float nodeSpacing = 18f;
        float totalW = 3 * nodeWidth + 2 * nodeSpacing;
        float startX = -totalW * 0.5f + nodeWidth * 0.5f;

        for (int i = 0; i < 3; i++)
        {
            int slotIndex = i + 1;
            var nodeObj = new GameObject($"WorldStep_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(HDungeonUIButton));
            nodeObj.transform.SetParent(stepBarObj.transform, false);
            var nRect = nodeObj.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0.5f, 0.5f);
            nRect.anchorMax = new Vector2(0.5f, 0.5f);
            nRect.pivot = new Vector2(0.5f, 0.5f);
            nRect.anchoredPosition = new Vector2(startX + i * (nodeWidth + nodeSpacing), 0f);
            nRect.sizeDelta = new Vector2(nodeWidth, 64f);

            var nBg = nodeObj.GetComponent<Image>();
            nBg.color = new Color(0.14f, 0.11f, 0.09f, 0.98f);
            _stepNodeBgs[i] = nBg;

            var nOutline = nodeObj.GetComponent<Outline>();
            nOutline.effectColor = new Color(0.55f, 0.42f, 0.24f, 0.9f);
            nOutline.effectDistance = new Vector2(1.8f, -1.8f);
            _stepNodeOutlines[i] = nOutline;

            var nBtn = nodeObj.GetComponent<Button>();
            if (nBtn != null)
            {
                nBtn.transition = Selectable.Transition.None;
                var nav = nBtn.navigation;
                nav.mode = Navigation.Mode.None;
                nBtn.navigation = nav;
            }
            var ndBtn = nodeObj.GetComponent<HDungeonUIButton>();
            if (ndBtn != null) ndBtn.SetNormalColor(nBg.color);
            nBtn.onClick.AddListener(() =>
            {
                ndBtn.AnimateClick(() => carousel.SetIndex(slotIndex));
            });

            var lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(nodeObj.transform, false);
            var lRect = lblObj.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0.44f);
            lRect.anchorMax = new Vector2(1f, 0.98f);
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;
            var lTmp = lblObj.GetComponent<TextMeshProUGUI>();
            lTmp.text = $"<b>{worldNames[i]}</b>";
            lTmp.fontSize = 22f;
            lTmp.alignment = TextAlignmentOptions.Center;
            lTmp.raycastTarget = false;
            if (koreanFont != null) lTmp.font = koreanFont;
            _stepNodeLabels[i] = lTmp;

            var subObj = new GameObject("SubStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(nodeObj.transform, false);
            var sRect = subObj.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0.06f);
            sRect.anchorMax = new Vector2(1f, 0.42f);
            sRect.offsetMin = Vector2.zero;
            sRect.offsetMax = Vector2.zero;
            var sTmp = subObj.GetComponent<TextMeshProUGUI>();
            sTmp.fontSize = 17f;
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.raycastTarget = false;
            if (koreanFont != null) sTmp.font = koreanFont;
            _stepNodeSubLabels[i] = sTmp;
        }

        // D. 우측 상단 타이틀 복귀 버튼
        var backTitleObj = new GameObject("Btn_BackToTitle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        backTitleObj.transform.SetParent(parent, false);
        var btRect = backTitleObj.GetComponent<RectTransform>();
        btRect.anchorMin = new Vector2(1f, 1f);
        btRect.anchorMax = new Vector2(1f, 1f);
        btRect.pivot = new Vector2(1f, 1f);
        btRect.anchoredPosition = new Vector2(-36f, -32f);
        btRect.sizeDelta = new Vector2(220f, 88f);

        var btImg = backTitleObj.GetComponent<Image>();
        StyleHighContrastButton(backTitleObj, btImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));

        var btdBtn = backTitleObj.GetComponent<HDungeonUIButton>();
        var btBtn = backTitleObj.GetComponent<Button>();
        btBtn.transition = Selectable.Transition.None;
        var btNav = btBtn.navigation;
        btNav.mode = Navigation.Mode.None;
        btBtn.navigation = btNav;
        if (btdBtn != null) btdBtn.SetNormalColor(btImg.color);
        btBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            btdBtn.AnimateClick(() => ShowTitle());
        });

        var btTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        btTextObj.transform.SetParent(backTitleObj.transform, false);
        var bttRect = btTextObj.GetComponent<RectTransform>();
        bttRect.anchorMin = Vector2.zero;
        bttRect.anchorMax = Vector2.one;
        bttRect.offsetMin = Vector2.zero;
        bttRect.offsetMax = Vector2.zero;
        var bttTmp = btTextObj.GetComponent<TextMeshProUGUI>();
        bttTmp.text = "<b><color=#FFF4D0>메인 화면</color></b>";
        bttTmp.fontSize = 30f;
        bttTmp.alignment = TextAlignmentOptions.Center;
        bttTmp.raycastTarget = false;
        if (koreanFont != null) bttTmp.font = koreanFont;
    }

    private void CreateCarouselArrows(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // 3D 부유 섬과 절대 겹치지 않도록 좌/우 외곽 여백(X = ±680)에 큼직하고 선명하게 배치
        _btnPrevStage = CreateSingleArrowButton(parent, "Btn_PrevStage", new Vector2(-680f, 18f), "◀", "이전 층", () => carousel.PrevStage(), out _arrowLeftCg);
        _btnNextStage = CreateSingleArrowButton(parent, "Btn_NextStage", new Vector2(680f, 18f), "▶", "다음 층", () => carousel.NextStage(), out _arrowRightCg);
    }

    private Button CreateSingleArrowButton(Transform parent, string name, Vector2 pos, string symbol, string subLabel, Action onClick, out CanvasGroup cg)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton), typeof(CanvasGroup));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(130f, 150f);

        cg = obj.GetComponent<CanvasGroup>();

        var img = obj.GetComponent<Image>();
        StyleHighContrastCard(obj, img, new Color(0.10f, 0.08f, 0.06f, 0.96f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        var btn = obj.GetComponent<Button>();
        if (btn != null)
        {
            btn.transition = Selectable.Transition.None;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
        }
        var dBtn = obj.GetComponent<HDungeonUIButton>();
        btn.onClick.AddListener(() =>
        {
            dBtn.AnimateClick(() => onClick?.Invoke());
        });

        var txtObj = new GameObject("ArrowSymbol", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(obj.transform, false);
        var tRect = txtObj.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0f, 0.34f);
        tRect.anchorMax = new Vector2(1f, 0.96f);
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;
        var tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = $"<b>{symbol}</b>";
        tmp.fontSize = 58f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1.0f, 0.95f, 0.76f);
        tmp.raycastTarget = false;
        if (koreanFont != null) tmp.font = koreanFont;

        var subObj = new GameObject("SubLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(obj.transform, false);
        var sRect = subObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 0.06f);
        sRect.anchorMax = new Vector2(1f, 0.36f);
        sRect.offsetMin = Vector2.zero;
        sRect.offsetMax = Vector2.zero;
        var sTmp = subObj.GetComponent<TextMeshProUGUI>();
        sTmp.text = $"<b>{subLabel}</b>";
        sTmp.fontSize = 21f;
        sTmp.alignment = TextAlignmentOptions.Center;
        sTmp.color = new Color(0.96f, 0.84f, 0.56f);
        sTmp.raycastTarget = false;
        if (koreanFont != null) sTmp.font = koreanFont;

        return btn;
    }

    // =========================================================================
    // 하단 3분할 깔끔한 고가시성 스테이지 브리핑 & 액션 바
    // - 좌측 하단: 원정 달성도 (0 / 15)
    // - 중앙 하단: 단순화된 브리핑 카드 (상태 배지 + 큼직한 층 제목 + 1줄 안내 + 내 최고 기록)
    // - 우측 하단: 대형 던전 입장 버튼 (완전 한글화)
    // =========================================================================
    private void CreateBottomStageCommandBar(Transform parent, HDungeonStagePreviewCarousel carousel)
    {
        // ─────────────────────────────────────────────────────────────────────
        // 1. 좌측 하단: 원정 달성도 카드 (남은 별 개수 + 게이지 바만 표시)
        // ─────────────────────────────────────────────────────────────────────
        var leftCardObj = new GameObject("BottomLeftStarAndGuidePanel", typeof(RectTransform), typeof(Image));
        leftCardObj.transform.SetParent(parent, false);
        var lcRect = leftCardObj.GetComponent<RectTransform>();
        lcRect.anchorMin = new Vector2(0f, 0f);
        lcRect.anchorMax = new Vector2(0f, 0f);
        lcRect.pivot = new Vector2(0f, 0f);
        lcRect.anchoredPosition = new Vector2(36f, 24f);
        lcRect.sizeDelta = new Vector2(420f, 172f);

        var lcImg = leftCardObj.GetComponent<Image>();
        var panelStoneSprite = HDungeonUITheme.PanelSprite;
        if (panelStoneSprite != null)
        {
            lcImg.sprite = panelStoneSprite;
            lcImg.type = Image.Type.Sliced;
            lcImg.pixelsPerUnitMultiplier = 1.1f;
            lcImg.color = Color.white;
        }
        else
        {
            StyleHighContrastCard(leftCardObj, lcImg, new Color(0.08f, 0.06f, 0.05f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));
        }

        // 헤더 텍스트: "원정 달성도"
        var starHeaderObj = new GameObject("StarHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
        starHeaderObj.transform.SetParent(leftCardObj.transform, false);
        var shRect = starHeaderObj.GetComponent<RectTransform>();
        shRect.anchorMin = new Vector2(0f, 1f);
        shRect.anchorMax = new Vector2(1f, 1f);
        shRect.pivot = new Vector2(0.5f, 1f);
        shRect.anchoredPosition = new Vector2(0f, -14f);
        shRect.sizeDelta = new Vector2(-36f, 28f);
        var shTmp = starHeaderObj.GetComponent<TextMeshProUGUI>();
        shTmp.text = "<b><size=26><color=#FDE68A>던전 원정 달성도</color></size></b>";
        shTmp.alignment = TextAlignmentOptions.MidlineLeft;
        shTmp.raycastTarget = false;
        if (koreanFont != null) shTmp.font = koreanFont;

        int totalStars = HStageRecordStore.GetTotalStars();
        int maxStars = 15;
        int remainingStars = Mathf.Max(0, maxStars - totalStars);

        // 남은 별 표시 텍스트: "남은 별 : X개 (수집 Y / 15)"
        var totalStarObj = new GameObject("TotalStarText", typeof(RectTransform), typeof(TextMeshProUGUI));
        totalStarObj.transform.SetParent(leftCardObj.transform, false);
        var tsRect = totalStarObj.GetComponent<RectTransform>();
        tsRect.anchorMin = new Vector2(0f, 1f);
        tsRect.anchorMax = new Vector2(1f, 1f);
        tsRect.pivot = new Vector2(0.5f, 1f);
        tsRect.anchoredPosition = new Vector2(0f, -48f);
        tsRect.sizeDelta = new Vector2(-36f, 28f);
        _starRewardsText = totalStarObj.GetComponent<TextMeshProUGUI>();
        _starRewardsText.text = $"<b><size=24><color=#FFF4D0>남은 별 : <color=#FFB35C>{remainingStars}개</color></size></b>";
        _starRewardsText.alignment = TextAlignmentOptions.MidlineLeft;
        if (koreanFont != null) _starRewardsText.font = koreanFont;

        // 게이지 바 트랙 (Figma slider_dungeon_track 배경)
        var trackObj = new GameObject("StarGaugeTrack", typeof(RectTransform), typeof(Image));
        trackObj.transform.SetParent(leftCardObj.transform, false);
        var trRect = trackObj.GetComponent<RectTransform>();
        trRect.anchorMin = new Vector2(0.5f, 0f);
        trRect.anchorMax = new Vector2(0.5f, 0f);
        trRect.pivot = new Vector2(0.5f, 0f);
        trRect.anchoredPosition = new Vector2(0f, 22f);
        trRect.sizeDelta = new Vector2(360f, 28f);
        var trImg = trackObj.GetComponent<Image>();
        var trackSprite = HDungeonUITheme.TrackSprite;
        if (trackSprite != null)
        {
            trImg.sprite = trackSprite;
            trImg.type = Image.Type.Sliced;
            trImg.color = Color.white;
        }
        else
        {
            trImg.color = new Color(0.12f, 0.09f, 0.07f, 1f);
        }

        // 게이지 바 채움 (Figma slider_dungeon_fill)
        var fillObj = new GameObject("StarGaugeFill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(trackObj.transform, false);
        _starGaugeFillRect = fillObj.GetComponent<RectTransform>();
        _starGaugeFillRect.anchorMin = new Vector2(0f, 0f);
        _starGaugeFillRect.anchorMax = new Vector2(0f, 1f);
        _starGaugeFillRect.pivot = new Vector2(0f, 0.5f);
        _starGaugeFillRect.offsetMin = new Vector2(3f, 3f);
        _starGaugeFillRect.offsetMax = new Vector2(3f, -3f);
        float fillRatio = Mathf.Clamp01((float)totalStars / maxStars);
        _starGaugeFillRect.sizeDelta = new Vector2((360f - 6f) * fillRatio, 0f);
        var fillImg = fillObj.GetComponent<Image>();
        var fillSprite = HDungeonUITheme.FillSprite;
        if (fillSprite != null)
        {
            fillImg.sprite = fillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = Color.white;
        }
        else
        {
            fillImg.color = new Color(0.95f, 0.65f, 0.20f, 1f);
        }

        // 게이지 바 중앙에 1/2 형식의 숫자만 표시
        var gaugeNumObj = new GameObject("GaugeNumberText", typeof(RectTransform), typeof(TextMeshProUGUI));
        gaugeNumObj.transform.SetParent(trackObj.transform, false);
        var gnRect = gaugeNumObj.GetComponent<RectTransform>();
        gnRect.anchorMin = Vector2.zero;
        gnRect.anchorMax = Vector2.one;
        gnRect.offsetMin = Vector2.zero;
        gnRect.offsetMax = Vector2.zero;
        _starGaugeNumberText = gaugeNumObj.GetComponent<TextMeshProUGUI>();
        _starGaugeNumberText.text = $"<b>{totalStars} / {maxStars}</b>";
        _starGaugeNumberText.fontSize = 20f;
        _starGaugeNumberText.alignment = TextAlignmentOptions.Center;
        _starGaugeNumberText.color = new Color(1.0f, 0.98f, 0.92f, 1f);
        _starGaugeNumberText.raycastTarget = false;
        if (koreanFont != null) _starGaugeNumberText.font = koreanFont;
        var numOutline = gaugeNumObj.AddComponent<Outline>();
        numOutline.effectColor = new Color(0.04f, 0.03f, 0.02f, 0.90f);
        numOutline.effectDistance = new Vector2(1.2f, -1.2f);

        // ─────────────────────────────────────────────────────────────────────
        // 2. 중앙 하단: 단순화된 고대비 스테이지 브리핑 카드 (820 x 160)
        // ─────────────────────────────────────────────────────────────────────
        var centerCardObj = new GameObject("CenterStageInfoCard", typeof(RectTransform), typeof(Image));
        centerCardObj.transform.SetParent(parent, false);
        var ccRect = centerCardObj.GetComponent<RectTransform>();
        ccRect.anchorMin = new Vector2(0.5f, 0f);
        ccRect.anchorMax = new Vector2(0.5f, 0f);
        ccRect.pivot = new Vector2(0.5f, 0f);
        ccRect.anchoredPosition = new Vector2(0f, 24f);
        ccRect.sizeDelta = new Vector2(880f, 172f);

        var ccImg = centerCardObj.GetComponent<Image>();
        StyleHighContrastCard(centerCardObj, ccImg, new Color(0.07f, 0.06f, 0.05f, 0.97f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        // [상단 행] 상태 배지 필 (중앙 상단)
        var statusPillObj = new GameObject("StatusBadgePill", typeof(RectTransform), typeof(Image), typeof(Outline));
        statusPillObj.transform.SetParent(centerCardObj.transform, false);
        var spRect = statusPillObj.GetComponent<RectTransform>();
        spRect.anchorMin = new Vector2(0.5f, 1f);
        spRect.anchorMax = new Vector2(0.5f, 1f);
        spRect.pivot = new Vector2(0.5f, 1f);
        spRect.anchoredPosition = new Vector2(0f, -18f);
        spRect.sizeDelta = new Vector2(140f, 38f);
        _statusBadgeBg = statusPillObj.GetComponent<Image>();
        _statusBadgeBg.color = new Color(0.55f, 0.34f, 0.08f, 1f);
        _statusBadgeBg.raycastTarget = false;
        var spOut = statusPillObj.GetComponent<Outline>();
        spOut.effectColor = new Color(1.0f, 0.82f, 0.32f, 0.95f);
        spOut.effectDistance = new Vector2(1.5f, -1.5f);

        var statusTxtObj = new GameObject("Text_Status", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusTxtObj.transform.SetParent(statusPillObj.transform, false);
        var stRect = statusTxtObj.GetComponent<RectTransform>();
        stRect.anchorMin = Vector2.zero;
        stRect.anchorMax = Vector2.one;
        stRect.offsetMin = Vector2.zero;
        stRect.offsetMax = Vector2.zero;
        _stageStatusText = statusTxtObj.GetComponent<TextMeshProUGUI>();
        _stageStatusText.text = "<b>도전 가능</b>";
        _stageStatusText.fontSize = 19.5f;
        _stageStatusText.alignment = TextAlignmentOptions.Center;
        _stageStatusText.color = new Color(1.0f, 0.96f, 0.82f);
        _stageStatusText.raycastTarget = false;
        if (koreanFont != null) _stageStatusText.font = koreanFont;

        // 중앙 맵 이름만 크게 단독 표시 (하단 맵 설명 및 자잘한 글 완전 배제)
        var titleObj = new GameObject("Text_StageTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(centerCardObj.transform, false);
        var ttRect = titleObj.GetComponent<RectTransform>();
        ttRect.anchorMin = new Vector2(0f, 0f);
        ttRect.anchorMax = new Vector2(1f, 1f);
        ttRect.pivot = new Vector2(0.5f, 0.5f);
        ttRect.offsetMin = new Vector2(24f, 14f);
        ttRect.offsetMax = new Vector2(-24f, -54f);
        _stageTitleText = titleObj.GetComponent<TextMeshProUGUI>();
        _stageTitleText.text = "<b><size=52><color=#FFF4D0>마왕의 성탑</color></size></b>";
        _stageTitleText.fontSize = 52f;
        _stageTitleText.alignment = TextAlignmentOptions.Center;
        _stageTitleText.color = new Color(1.0f, 0.96f, 0.82f);
        _stageTitleText.fontStyle = FontStyles.Bold;
        _stageTitleText.enableWordWrapping = false;
        _stageTitleText.raycastTarget = false;
        if (koreanFont != null) _stageTitleText.font = koreanFont;

        _stageDescText = null;
        _stageRecordText = null;

        // ─────────────────────────────────────────────────────────────────────
        // 3. 우측 하단: 대형 고딕 던전 입장 버튼 (330 x 160)
        // ─────────────────────────────────────────────────────────────────────
        var playBtnObj = new GameObject("Btn_PLAY", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(parent, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(1f, 0f);
        pbRect.anchorMax = new Vector2(1f, 0f);
        pbRect.pivot = new Vector2(1f, 0f);
        pbRect.anchoredPosition = new Vector2(-36f, 24f);
        pbRect.sizeDelta = new Vector2(360f, 172f);

        _btnPlayImg = playBtnObj.GetComponent<Image>();
        if (btnMenuSprite != null)
        {
            _btnPlayImg.sprite = btnMenuSprite;
            _btnPlayImg.type = Image.Type.Sliced;
            _btnPlayImg.color = Color.white;
        }
        else
        {
            StyleHighContrastCard(playBtnObj, _btnPlayImg, new Color(0.24f, 0.16f, 0.08f, 0.98f), new Color(1.0f, 0.80f, 0.30f, 1f));
        }

        var playOutline = playBtnObj.GetComponent<Outline>() ?? playBtnObj.AddComponent<Outline>();
        playOutline.effectColor = new Color(1.0f, 0.82f, 0.32f, 0.95f);
        playOutline.effectDistance = new Vector2(2f, -2f);

        _btnPlay = playBtnObj.GetComponent<Button>();
        if (_btnPlay != null)
        {
            _btnPlay.transition = Selectable.Transition.None;
            var nav = _btnPlay.navigation;
            nav.mode = Navigation.Mode.None;
            _btnPlay.navigation = nav;
        }
        var pbDbtn = playBtnObj.GetComponent<HDungeonUIButton>();

        var pbtObj = new GameObject("Text_Main", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbtObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = new Vector2(0f, 0.36f);
        pbtRect.anchorMax = new Vector2(1f, 0.90f);
        pbtRect.offsetMin = Vector2.zero;
        pbtRect.offsetMax = Vector2.zero;
        _btnPlayText = pbtObj.GetComponent<TextMeshProUGUI>();
        _btnPlayText.text = "<b><color=#FFF6D6>던전 입장</color></b>";
        _btnPlayText.fontSize = 48f;
        _btnPlayText.alignment = TextAlignmentOptions.Center;
        _btnPlayText.raycastTarget = false;
        if (koreanFont != null) _btnPlayText.font = koreanFont;

        var pbsObj = new GameObject("Text_Sub", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbsObj.transform.SetParent(playBtnObj.transform, false);
        var pbsRect = pbsObj.GetComponent<RectTransform>();
        pbsRect.anchorMin = new Vector2(0f, 0.12f);
        pbsRect.anchorMax = new Vector2(1f, 0.40f);
        pbsRect.offsetMin = Vector2.zero;
        pbsRect.offsetMax = Vector2.zero;
        _btnPlaySubText = pbsObj.GetComponent<TextMeshProUGUI>();
        _btnPlaySubText.text = "<b><color=#FDE047>1층 입장</color></b>";
        _btnPlaySubText.fontSize = 22f;
        _btnPlaySubText.alignment = TextAlignmentOptions.Center;
        _btnPlaySubText.raycastTarget = false;
        if (koreanFont != null) _btnPlaySubText.font = koreanFont;

        _btnPlay.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            pbDbtn.AnimateClick(() => OnPlayButtonClicked(carousel.CurrentIndex));
        });
    }

    private void CreateToastContainer(Transform parent)
    {
        _toastRoot = new GameObject("ToastContainer", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        _toastRoot.transform.SetParent(parent, false);
        var tRect = _toastRoot.GetComponent<RectTransform>();
        tRect.anchorMin = new Vector2(0.5f, 0.52f);
        tRect.anchorMax = new Vector2(0.5f, 0.52f);
        tRect.pivot = new Vector2(0.5f, 0.5f);
        tRect.sizeDelta = new Vector2(760f, 84f);

        var tImg = _toastRoot.GetComponent<Image>();
        StyleHighContrastCard(_toastRoot, tImg, new Color(0.08f, 0.06f, 0.05f, 0.96f), new Color(0.95f, 0.74f, 0.28f, 0.98f));

        _toastCg = _toastRoot.GetComponent<CanvasGroup>();
        _toastCg.alpha = 0f;
        _toastCg.blocksRaycasts = false;

        var ttObj = new GameObject("ToastText", typeof(RectTransform), typeof(TextMeshProUGUI));
        ttObj.transform.SetParent(_toastRoot.transform, false);
        var ttRect = ttObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = new Vector2(25f, 0f);
        ttRect.offsetMax = new Vector2(-25f, 0f);
        _toastText = ttObj.GetComponent<TextMeshProUGUI>();
        _toastText.fontSize = 23f;
        _toastText.alignment = TextAlignmentOptions.Center;
        _toastText.color = new Color(1.0f, 0.95f, 0.82f);
        _toastText.raycastTarget = false;
        if (koreanFont != null) _toastText.font = koreanFont;
    }

    public void ShowToast(string message)
    {
        if (_toastRoot == null || _toastCg == null || _toastText == null) return;

        // 토스트는 단순 팝업 → FrontField (세부/팝업 UI 위에 보이도록)
        var front = UIMng.GetField(E_UIField.Front);
        if (front != null && _toastRoot.transform.parent != front)
            _toastRoot.transform.SetParent(front, false);
        _toastRoot.transform.SetAsLastSibling();
        _toastText.text = message;

        _toastRoot.transform.DOKill();
        _toastCg.DOKill();

        _toastRoot.transform.localScale = Vector3.one * 0.88f;
        _toastCg.alpha = 0f;

        _toastRoot.transform.DOScale(1.0f, 0.25f).SetEase(Ease.OutBack);
        _toastCg.DOFade(1.0f, 0.25f).OnComplete(() =>
        {
            _toastCg.DOFade(0f, 0.45f).SetDelay(2.2f);
        });
    }

    private void OnPlayButtonClicked(int currentIndex)
    {
        if (currentIndex == 1)
        {
            ShowSubStageSelect();
        }
        else
        {
            ShowToast("해당 테마는 현재 개발 중입니다! 다음 업데이트를 기대해 주세요.");
        }
    }

    private void OnCarouselStageChanged(int currentIndex)
    {
        RefreshCarouselUI(currentIndex);
    }

    private void RefreshCarouselUI(int currentIndex)
    {
        totalStages = 5;

        // 1. 좌/우 화살표 활성/불투명도 갱신 (1: 던전, 2: 자연, 3: 바다)
        if (_arrowLeftCg != null)
        {
            _arrowLeftCg.alpha = (currentIndex <= 1) ? 0.28f : 1.0f;
            _arrowLeftCg.interactable = (currentIndex > 1);
        }
        if (_arrowRightCg != null)
        {
            _arrowRightCg.alpha = (currentIndex >= 3) ? 0.28f : 1.0f;
            _arrowRightCg.interactable = (currentIndex < 3);
        }

        // 2. 상단 3개 테마(월드) 내비게이션 바 갱신
        var stepSprite = HDungeonUITheme.RoundBtnSprite;
        for (int i = 0; i < 3; i++)
        {
            int slotNum = i + 1;
            bool isSelected = (slotNum == currentIndex);
            bool isPlayable = (slotNum == 1);

            if (_stepNodeBgs[i] != null)
            {
                if (stepSprite != null)
                {
                    _stepNodeBgs[i].sprite = stepSprite;
                    _stepNodeBgs[i].type = Image.Type.Sliced;
                    _stepNodeBgs[i].pixelsPerUnitMultiplier = 1f;
                }
                Color targetNodeColor = stepSprite != null
                    ? (isSelected ? Color.white : (isPlayable ? new Color(0.82f, 0.78f, 0.86f, 0.92f) : new Color(0.58f, 0.55f, 0.62f, 0.85f)))
                    : (isSelected ? new Color(0.44f, 0.28f, 0.10f, 1f) : new Color(0.12f, 0.10f, 0.08f, 0.96f));
                _stepNodeBgs[i].color = targetNodeColor;
                var dBtn = _stepNodeBgs[i].GetComponent<HDungeonUIButton>();
                if (dBtn != null) dBtn.SetNormalColor(targetNodeColor);
            }

            if (_stepNodeOutlines[i] != null)
            {
                if (stepSprite != null)
                {
                    _stepNodeOutlines[i].enabled = false;
                }
                else
                {
                    _stepNodeOutlines[i].effectColor = isSelected
                        ? new Color(1.0f, 0.85f, 0.32f, 1f)
                        : (isPlayable ? new Color(0.70f, 0.55f, 0.25f, 0.85f) : new Color(0.40f, 0.35f, 0.28f, 0.70f));
                }
            }

            if (_stepNodeLabels[i] != null)
            {
                _stepNodeLabels[i].color = isSelected ? new Color(1f, 0.98f, 0.88f) : (isPlayable ? new Color(0.95f, 0.85f, 0.65f) : new Color(0.75f, 0.70f, 0.65f));
            }

            if (_stepNodeSubLabels[i] != null)
            {
                if (slotNum == 1)
                {
                    _stepNodeSubLabels[i].text = "<b><color=#86EFAC>[입장 가능]</color></b>";
                }
                else
                {
                    _stepNodeSubLabels[i].text = "<b><color=#FDBA74>[개발중...]</color></b>";
                }
            }
        }

        // 3. 상단 맵 이름 헤더 갱신 (1: 마왕의 성탑, 2: 신비의 고대숲 [잠김], 3: 심연의 침묵해 [잠김])
        if (_stageTitleText != null)
        {
            switch (currentIndex)
            {
                case 1: _stageTitleText.text = "<b><size=46><color=#FFF4D0>마왕의 성탑</color></size></b>"; break;
                case 2: _stageTitleText.text = "<b><size=44><color=#B8BCC8>신비의 고대숲</color></size></b>  <size=24><color=#9498A6>[잠김]</color></size>"; break;
                case 3: _stageTitleText.text = "<b><size=44><color=#B8BCC8>심연의 침묵해</color></size></b>  <size=24><color=#9498A6>[잠김]</color></size>"; break;
            }
        }

        // 4. 상태 배지 필 갱신 (5_Renew Card_UsesPill 통일)
        if (_stageStatusText != null && _statusBadgeBg != null)
        {
            var pill = HDungeonUITheme.PillSprite;
            if (pill != null)
            {
                _statusBadgeBg.sprite = pill;
                _statusBadgeBg.type = Image.Type.Sliced;
                _statusBadgeBg.pixelsPerUnitMultiplier = 1f;
                var pillOutline = _statusBadgeBg.GetComponent<Outline>();
                if (pillOutline != null) pillOutline.enabled = false;
            }

            if (currentIndex == 1)
            {
                _statusBadgeBg.color = pill != null ? Color.white : new Color(0.08f, 0.42f, 0.26f, 1f);
                _stageStatusText.text = "<b>탐험 가능</b>";
                _stageStatusText.color = pill != null ? new Color(0.235f, 0.086f, 0.118f, 1f) : new Color(0.75f, 1.0f, 0.86f);
            }
            else
            {
                _statusBadgeBg.color = pill != null ? new Color(0.68f, 0.62f, 0.66f, 0.90f) : new Color(0.55f, 0.32f, 0.10f, 1f);
                _stageStatusText.text = "<b>개발중...</b>";
                _stageStatusText.color = pill != null ? new Color(0.235f, 0.086f, 0.118f, 1f) : new Color(1.0f, 0.90f, 0.75f);
            }
        }

        // 6. 우측 입장 버튼 상태 갱신
        if (_btnPlayText != null)
        {
            if (currentIndex == 1)
            {
                _btnPlayText.text = "<b><size=40><color=#FFF6D6>던전 입장</color></size></b>";
                if (_btnPlaySubText != null) _btnPlaySubText.text = "<b><color=#FDE047>세부 층 선택</color></b>";
                if (_btnPlayImg != null) _btnPlayImg.color = Color.white;
            }
            else
            {
                _btnPlayText.text = "<b><size=34><color=#D6C7B2>개발중...</color></size></b>";
                if (_btnPlaySubText != null) _btnPlaySubText.text = "<b><color=#FCA5A5>입장 불가</color></b>";
                if (_btnPlayImg != null) _btnPlayImg.color = new Color(0.50f, 0.48f, 0.46f, 1f);
            }
        }
    }


    // =========================================================================
    // [2단계] 세부 스테이지 선택 화면 (1~5 스테이지 가로 배치 + 각 스테이지 클리어 타이머 표시)
    // =========================================================================
    private void CreateSubStageSelectPanel()
    {
        subStageSelectPanel = new GameObject("Panel_SubStageSelect", typeof(RectTransform));
        subStageSelectPanel.transform.SetParent(GetFieldOrContent(E_UIField.Normal1), false);
        var rect = subStageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 반투명 고딕 흑석 배경
        var bgObj = new GameObject("BgOverlay", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(subStageSelectPanel.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);

        // 상단 우측: [< 테마 선택] 복귀 버튼 (Figma btn_back 9-슬라이스 적용)
        var backBtnObj = new GameObject("Btn_BackToWorldSelect", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        backBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var bbRect = backBtnObj.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(1f, 1f);
        bbRect.anchorMax = new Vector2(1f, 1f);
        bbRect.pivot = new Vector2(1f, 1f);
        bbRect.anchoredPosition = new Vector2(-36f, -28f);
        bbRect.sizeDelta = new Vector2(260f, 88f);

        var bbImg = backBtnObj.GetComponent<Image>();
        var figmaBackSprite = HDungeonUITheme.RowBarSprite;
        if (figmaBackSprite != null)
        {
            bbImg.sprite = figmaBackSprite;
            bbImg.type = Image.Type.Sliced;
            bbImg.pixelsPerUnitMultiplier = 1.0f;
            bbImg.color = Color.white;
        }
        else
        {
            StyleHighContrastButton(backBtnObj, bbImg, new Color(0.14f, 0.11f, 0.08f, 0.96f), new Color(0.85f, 0.65f, 0.30f, 0.95f));
        }

        var bbdBtn = backBtnObj.GetComponent<HDungeonUIButton>();
        var bbBtn = backBtnObj.GetComponent<Button>();
        bbBtn.transition = Selectable.Transition.None;
        var bbNav = bbBtn.navigation;
        bbNav.mode = Navigation.Mode.None;
        bbBtn.navigation = bbNav;
        if (bbdBtn != null) bbdBtn.SetNormalColor(bbImg.color);
        bbBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            bbdBtn.AnimateClick(() => CloseSubStageSelect());
        });

        var bbtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        bbtObj.transform.SetParent(backBtnObj.transform, false);
        var bbtr = bbtObj.GetComponent<RectTransform>();
        bbtr.anchorMin = Vector2.zero;
        bbtr.anchorMax = Vector2.one;
        bbtr.offsetMin = Vector2.zero;
        bbtr.offsetMax = Vector2.zero;
        var bbtTmp = bbtObj.GetComponent<TextMeshProUGUI>();
        bbtTmp.text = "<b><color=#FFF4D0>< 테마 선택</color></b>";
        bbtTmp.fontSize = 28f;
        bbtTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) bbtTmp.font = koreanFont;

        // 상단 중앙: Figma 고딕 헤더 플레이트 (panel_dungeon_header 9-슬라이스)
        var headerPlateObj = new GameObject("HeaderPlate", typeof(RectTransform), typeof(Image));
        headerPlateObj.transform.SetParent(subStageSelectPanel.transform, false);
        var hpr = headerPlateObj.GetComponent<RectTransform>();
        hpr.anchorMin = new Vector2(0.5f, 1f);
        hpr.anchorMax = new Vector2(0.5f, 1f);
        hpr.pivot = new Vector2(0.5f, 1f);
        hpr.anchoredPosition = new Vector2(0f, -22f);
        hpr.sizeDelta = new Vector2(820f, 100f);
        var hpImg = headerPlateObj.GetComponent<Image>();
        var headerPlateSprite = HDungeonUITheme.HeaderSprite;
        if (headerPlateSprite != null)
        {
            hpImg.sprite = headerPlateSprite;
            hpImg.type = Image.Type.Sliced;
            hpImg.pixelsPerUnitMultiplier = 1.0f;
            hpImg.color = Color.white;
        }

        var titleObj = new GameObject("HeaderTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerPlateObj.transform, false);
        var tr = titleObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;
        var tTmp = titleObj.GetComponent<TextMeshProUGUI>();
        tTmp.text = "<b><size=38><color=#FFF4D0>던전 : 마왕의 성탑</color></size></b>\n<size=21><color=#D1C7B7>도전할 세부 층을 선택하세요</color></size>";
        tTmp.fontSize = 28f;
        tTmp.lineSpacing = 3f;
        tTmp.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) tTmp.font = koreanFont;

        // 상단 좌측: 지휘관 프로필 배지
        CreateTitleProfileBadge(subStageSelectPanel.transform);

        // 중앙: 대형 와이드 5개 세부 스테이지 카드 가로 스크롤 뷰 (ScrollRect)
        var scrollObj = new GameObject("SubStageCardsScrollView", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(subStageSelectPanel.transform, false);
        var srRect = scrollObj.GetComponent<RectTransform>();
        srRect.anchorMin = new Vector2(0f, 0.46f);
        srRect.anchorMax = new Vector2(1f, 0.46f);
        srRect.pivot = new Vector2(0.5f, 0.5f);
        srRect.anchoredPosition = new Vector2(0f, -10f);
        srRect.sizeDelta = new Vector2(0f, 740f);

        var scroll = scrollObj.GetComponent<ScrollRect>();
        scroll.horizontal = true;
        scroll.vertical = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.elasticity = 0.1f;
        scroll.scrollSensitivity = 45f;

        var viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewportObj.transform.SetParent(scrollObj.transform, false);
        var vpRect = viewportObj.GetComponent<RectTransform>();
        vpRect.anchorMin = Vector2.zero;
        vpRect.anchorMax = Vector2.one;
        vpRect.offsetMin = new Vector2(30f, 0f);
        vpRect.offsetMax = new Vector2(-30f, 0f);
        var vpImg = viewportObj.GetComponent<Image>();
        vpImg.color = Color.clear;
        scroll.viewport = vpRect;

        var cardsContainer = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        cardsContainer.transform.SetParent(viewportObj.transform, false);
        var ccRect = cardsContainer.GetComponent<RectTransform>();
        ccRect.anchorMin = new Vector2(0f, 0f);
        ccRect.anchorMax = new Vector2(0f, 1f);
        ccRect.pivot = new Vector2(0f, 0.5f);
        ccRect.offsetMin = Vector2.zero;
        ccRect.offsetMax = Vector2.zero;
        scroll.content = ccRect;

        var hlg = cardsContainer.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 36f;
        hlg.padding = new RectOffset(40, 40, 10, 10);
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        var csf = cardsContainer.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        // 가로 스크롤 좌우 이동 편의 버튼 (◀ / ▶)
        var prevBtnObj = new GameObject("Btn_ScrollLeft", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        prevBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var pbr = prevBtnObj.GetComponent<RectTransform>();
        pbr.anchorMin = new Vector2(0f, 0.46f);
        pbr.anchorMax = new Vector2(0f, 0.46f);
        pbr.pivot = new Vector2(0f, 0.5f);
        pbr.anchoredPosition = new Vector2(16f, -10f);
        pbr.sizeDelta = new Vector2(64f, 120f);
        var pbImgSc = prevBtnObj.GetComponent<Image>();
        StyleHighContrastButton(prevBtnObj, pbImgSc, new Color(0.12f, 0.09f, 0.07f, 0.92f), new Color(0.95f, 0.74f, 0.28f, 0.95f));
        var pbBtnSc = prevBtnObj.GetComponent<Button>();
        pbBtnSc.transition = Selectable.Transition.None;
        var pbdBtnSc = prevBtnObj.GetComponent<HDungeonUIButton>();
        var pbtScObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbtScObj.transform.SetParent(prevBtnObj.transform, false);
        var pbtrSc = pbtScObj.GetComponent<RectTransform>();
        pbtrSc.anchorMin = Vector2.zero;
        pbtrSc.anchorMax = Vector2.one;
        pbtrSc.offsetMin = pbtrSc.offsetMax = Vector2.zero;
        var pbtTmpSc = pbtScObj.GetComponent<TextMeshProUGUI>();
        pbtTmpSc.text = "<b><size=36><color=#FDE047>◀</color></size></b>";
        pbtTmpSc.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) pbtTmpSc.font = koreanFont;
        pbBtnSc.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            pbdBtnSc.AnimateClick(() =>
            {
                float targetPos = Mathf.Clamp01(scroll.horizontalNormalizedPosition - 0.25f);
                DOTween.To(() => scroll.horizontalNormalizedPosition, x => scroll.horizontalNormalizedPosition = x, targetPos, 0.25f).SetEase(Ease.OutCubic);
            });
        });

        var nextBtnObj = new GameObject("Btn_ScrollRight", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        nextBtnObj.transform.SetParent(subStageSelectPanel.transform, false);
        var nbr = nextBtnObj.GetComponent<RectTransform>();
        nbr.anchorMin = new Vector2(1f, 0.46f);
        nbr.anchorMax = new Vector2(1f, 0.46f);
        nbr.pivot = new Vector2(1f, 0.5f);
        nbr.anchoredPosition = new Vector2(-16f, -10f);
        nbr.sizeDelta = new Vector2(64f, 120f);
        var nbImgSc = nextBtnObj.GetComponent<Image>();
        StyleHighContrastButton(nextBtnObj, nbImgSc, new Color(0.12f, 0.09f, 0.07f, 0.92f), new Color(0.95f, 0.74f, 0.28f, 0.95f));
        var nbBtnSc = nextBtnObj.GetComponent<Button>();
        nbBtnSc.transition = Selectable.Transition.None;
        var nbdBtnSc = nextBtnObj.GetComponent<HDungeonUIButton>();
        var nbtScObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        nbtScObj.transform.SetParent(nextBtnObj.transform, false);
        var nbtrSc = nbtScObj.GetComponent<RectTransform>();
        nbtrSc.anchorMin = Vector2.zero;
        nbtrSc.anchorMax = Vector2.one;
        nbtrSc.offsetMin = nbtrSc.offsetMax = Vector2.zero;
        var nbtTmpSc = nbtScObj.GetComponent<TextMeshProUGUI>();
        nbtTmpSc.text = "<b><size=36><color=#FDE047>▶</color></size></b>";
        nbtTmpSc.alignment = TextAlignmentOptions.Center;
        if (koreanFont != null) nbtTmpSc.font = koreanFont;
        nbBtnSc.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            nbdBtnSc.AnimateClick(() =>
            {
                float targetPos = Mathf.Clamp01(scroll.horizontalNormalizedPosition + 0.25f);
                DOTween.To(() => scroll.horizontalNormalizedPosition, x => scroll.horizontalNormalizedPosition = x, targetPos, 0.25f).SetEase(Ease.OutCubic);
            });
        });

        // 버튼 이벤트(뒤로가기/좌우 스크롤)와 카드 목록은 프리팹 셸에서도 동일하게 쓰도록 분리
        WireSubStagePanelButtons();
        BuildSubStageCards(cardsContainer.transform);
        subStageSelectPanel.SetActive(false);
    }

    /// <summary>
    /// 세부 스테이지 카드 5장을 현재 해금/기록 상태로 갱신합니다. (Panel_SubStageSelect 프리팹 셸의 Content 아래)
    /// 이미 구워진 카드가 있으면 파괴·재생성하지 않고 제자리에서 상태만 갱신합니다.
    /// </summary>
    private void BuildSubStageCards(Transform cardsContainer, bool forceRebuild = false)
    {
        if (cardsContainer == null) return;

        bool canReuse = !forceRebuild && CanReuseSubStageCards(cardsContainer);
        if (!canReuse)
        {
            for (int c = cardsContainer.childCount - 1; c >= 0; c--)
            {
                var old = cardsContainer.GetChild(c).gameObject;
                if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
            }
            for (int i = 1; i <= 5; i++)
            {
                CreateSubStageCardStructure(cardsContainer, i);
            }
        }

        int unlockedStage = Mathf.Clamp(PlayerPrefs.GetInt("UnlockedStage", 1), 1, 5);
        for (int i = 1; i <= 5; i++)
        {
            var cardTr = cardsContainer.Find($"SubStageCard_{i}");
            if (cardTr != null) ApplySubStageCardState(cardTr, i, unlockedStage);
        }
    }

    private static bool CanReuseSubStageCards(Transform cardsContainer)
    {
        for (int i = 1; i <= 5; i++)
        {
            var c = cardsContainer.Find($"SubStageCard_{i}");
            if (c == null ||
                c.Find("TopBadge/Text") == null ||
                c.Find("ArtFrame/Desc") == null ||
                c.Find("ArtFrame/R_FloorMedallion/FloorLabel") == null ||
                c.Find("Stars") == null ||
                c.Find("TimerBox/TimerText") == null ||
                c.Find("Btn_EnterStage/Text") == null)
            {
                return false;
            }
        }
        return true;
    }

    private void CreateSubStageCardStructure(Transform cardsContainer, int stageNum)
    {
        var cardObj = new GameObject($"SubStageCard_{stageNum}", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(cardsContainer, false);
        cardObj.GetComponent<RectTransform>().sizeDelta = new Vector2(580f, 710f);

        // [상단] Figma 고딕 헤더 바
        var topObj = new GameObject("TopBadge", typeof(RectTransform), typeof(Image));
        topObj.transform.SetParent(cardObj.transform, false);
        var topRect = topObj.GetComponent<RectTransform>();
        topRect.anchorMin = new Vector2(0.5f, 1f);
        topRect.anchorMax = new Vector2(0.5f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.anchoredPosition = new Vector2(0f, -16f);
        topRect.sizeDelta = new Vector2(520f, 84f);

        var topTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        topTextObj.transform.SetParent(topObj.transform, false);
        var ttRect = topTextObj.GetComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = Vector2.zero;
        ttRect.offsetMax = Vector2.zero;

        // [중앙 기믹 설명 액자]
        var artFrameObj = new GameObject("ArtFrame", typeof(RectTransform), typeof(Image));
        artFrameObj.transform.SetParent(cardObj.transform, false);
        var afRect = artFrameObj.GetComponent<RectTransform>();
        afRect.anchorMin = new Vector2(0.5f, 1f);
        afRect.anchorMax = new Vector2(0.5f, 1f);
        afRect.pivot = new Vector2(0.5f, 1f);
        afRect.anchoredPosition = new Vector2(0f, -112f);
        afRect.sizeDelta = new Vector2(520f, 185f);

        // [5_Renew 층수 메달리온 엠블럼]
        if (HDungeonUITheme.MedallionSprite != null)
        {
            var medObj = new GameObject("R_FloorMedallion", typeof(RectTransform), typeof(Image));
            medObj.transform.SetParent(artFrameObj.transform, false);
            var medRect = medObj.GetComponent<RectTransform>();
            medRect.anchorMin = new Vector2(0.5f, 1f);
            medRect.anchorMax = new Vector2(0.5f, 1f);
            medRect.pivot = new Vector2(0.5f, 1f);
            medRect.anchoredPosition = new Vector2(0f, -8f);
            medRect.sizeDelta = new Vector2(54f, 54f);
            var medImg = medObj.GetComponent<Image>();
            medImg.sprite = HDungeonUITheme.MedallionSprite;
            medImg.preserveAspect = true;
            medImg.raycastTarget = false;

            var floorTxtObj = new GameObject("FloorLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            floorTxtObj.transform.SetParent(medObj.transform, false);
            var flRect = floorTxtObj.GetComponent<RectTransform>();
            flRect.anchorMin = Vector2.zero;
            flRect.anchorMax = Vector2.one;
            flRect.offsetMin = Vector2.zero;
            flRect.offsetMax = Vector2.zero;
        }

        var artDescObj = new GameObject("Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
        artDescObj.transform.SetParent(artFrameObj.transform, false);
        var adRect = artDescObj.GetComponent<RectTransform>();
        adRect.anchorMin = Vector2.zero;
        adRect.anchorMax = Vector2.one;
        adRect.offsetMin = new Vector2(20f, 8f);
        adRect.offsetMax = new Vector2(-20f, HDungeonUITheme.MedallionSprite != null ? -64f : -12f);

        // [별 3개 표시]
        var starObj = new GameObject("Stars", typeof(RectTransform), typeof(TextMeshProUGUI));
        starObj.transform.SetParent(cardObj.transform, false);
        var sr = starObj.GetComponent<RectTransform>();
        sr.anchorMin = new Vector2(0.5f, 1f);
        sr.anchorMax = new Vector2(0.5f, 1f);
        sr.pivot = new Vector2(0.5f, 1f);
        sr.anchoredPosition = new Vector2(0f, -316f);
        sr.sizeDelta = new Vector2(520f, 50f);

        // [클리어 타이머 표시 박스]
        var timerBoxObj = new GameObject("TimerBox", typeof(RectTransform), typeof(Image));
        timerBoxObj.transform.SetParent(cardObj.transform, false);
        var tbRect = timerBoxObj.GetComponent<RectTransform>();
        tbRect.anchorMin = new Vector2(0.5f, 1f);
        tbRect.anchorMax = new Vector2(0.5f, 1f);
        tbRect.pivot = new Vector2(0.5f, 1f);
        tbRect.anchoredPosition = new Vector2(0f, -380f);
        tbRect.sizeDelta = new Vector2(520f, 120f);

        var timerTextObj = new GameObject("TimerText", typeof(RectTransform), typeof(TextMeshProUGUI));
        timerTextObj.transform.SetParent(timerBoxObj.transform, false);
        var ttRect2 = timerTextObj.GetComponent<RectTransform>();
        ttRect2.anchorMin = Vector2.zero;
        ttRect2.anchorMax = Vector2.one;
        ttRect2.offsetMin = new Vector2(16f, 8f);
        ttRect2.offsetMax = new Vector2(-16f, -8f);

        // [Figma 버튼]
        var playBtnObj = new GameObject("Btn_EnterStage", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        playBtnObj.transform.SetParent(cardObj.transform, false);
        var pbRect = playBtnObj.GetComponent<RectTransform>();
        pbRect.anchorMin = new Vector2(0.5f, 0f);
        pbRect.anchorMax = new Vector2(0.5f, 0f);
        pbRect.pivot = new Vector2(0.5f, 0f);
        pbRect.anchoredPosition = new Vector2(0f, 28f);
        pbRect.sizeDelta = new Vector2(520f, 100f);

        var pbTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        pbTextObj.transform.SetParent(playBtnObj.transform, false);
        var pbtRect = pbTextObj.GetComponent<RectTransform>();
        pbtRect.anchorMin = Vector2.zero;
        pbtRect.anchorMax = Vector2.one;
        pbtRect.offsetMin = Vector2.zero;
        pbtRect.offsetMax = Vector2.zero;
    }

    private void ApplySubStageCardState(Transform cardTr, int stageNum, int unlockedStage)
    {
        var headerPlateSprite = HDungeonUITheme.HeaderSprite;
        var figmaBackSprite = HDungeonUITheme.RoundBtnSprite;
        var figmaStoneSprite = HDungeonUITheme.PanelSprite;
        var figmaPrimaryBtnSprite = HDungeonUITheme.ButtonSprite(HDungeonUITheme.ButtonStyle.Primary);

        string[] stageNames = { "1층: 잊혀진 회랑", "2층: 룬의 디딤돌", "3층: 중력의 균열", "4층: 마왕의 결투장", "5층: 마왕의 옥좌" };
        string[] stageTags = { "입문", "초급", "중급", "상급", "최종장" };
        Color[] tagColors = {
            new Color(0.45f, 0.90f, 0.55f),
            new Color(0.98f, 0.85f, 0.35f),
            new Color(0.98f, 0.65f, 0.35f),
            new Color(0.98f, 0.50f, 0.50f),
            new Color(0.98f, 0.35f, 0.35f)
        };
        string[] stageGimmickTitles = { "슬라임 도약 & 고블린 돌진", "대지 가교 & 거대화", "공중 부유 & 대지 가교", "공간 도약 & 투석기", "돌개바람 기류 & 공중 부유" };
        string[] stageDescs = {
            "단차 극복 & 슬라임 점프\n고대 유적의 기본 코스 돌파",
            "불길 · 회전 톱날 · 가시 다리\n용암 협곡의 시련 극복",
            "빙판 궤도 · 석탑 사다리 · 톱날\n중력의 균열 돌파",
            "정예 수호자 결투장 & 회전 톱날\n마왕 성채 장애물 제패",
            "최상층 톱날 다리 & 최종 탈출\n마왕의 옥좌 대탈출!"
        };

        var rec = HStageRecordStore.Get(stageNum);
        bool isCleared = stageNum < unlockedStage || (rec != null && rec.bestTime > 0f);
        bool isUnlocked = stageNum <= unlockedStage;

        var cImg = cardTr.GetComponent<Image>();
        if (cImg != null)
        {
            if (figmaStoneSprite != null)
            {
                cImg.sprite = figmaStoneSprite;
                cImg.type = Image.Type.Sliced;
                cImg.pixelsPerUnitMultiplier = 1.0f;
                cImg.color = isUnlocked ? Color.white : new Color(0.60f, 0.56f, 0.62f, 0.90f);
            }
            else
            {
                cImg.color = isUnlocked ? new Color(0.10f, 0.08f, 0.07f, 0.98f) : new Color(0.08f, 0.07f, 0.07f, 0.92f);
            }
        }

        var topTr = cardTr.Find("TopBadge");
        var topImg = topTr != null ? topTr.GetComponent<Image>() : null;
        if (topImg != null && headerPlateSprite != null)
        {
            topImg.sprite = headerPlateSprite;
            topImg.type = Image.Type.Sliced;
            topImg.pixelsPerUnitMultiplier = 1.0f;
            topImg.color = isUnlocked ? Color.white : new Color(0.55f, 0.52f, 0.58f, 0.90f);
        }

        string tagHex = ColorUtility.ToHtmlStringRGB(tagColors[stageNum - 1]);
        var topTmp = cardTr.Find("TopBadge/Text")?.GetComponent<TextMeshProUGUI>();
        if (topTmp != null)
        {
            topTmp.text = $"<b><size=30><color=#FFF4D0>{stageNames[stageNum - 1]}</color></size></b>  <size=22><color=#{tagHex}>[{stageTags[stageNum - 1]}]</color></size>";
            topTmp.fontSize = 28f;
            topTmp.alignment = TextAlignmentOptions.Center;
            if (koreanFont != null) topTmp.font = koreanFont;
        }

        var afTr = cardTr.Find("ArtFrame");
        var afImg = afTr != null ? afTr.GetComponent<Image>() : null;
        if (afImg != null)
        {
            HDungeonUITheme.StyleInset(afImg, 1f);
            if (!isUnlocked && HDungeonUITheme.RowBarSprite != null)
                afImg.color = new Color(0.65f, 0.60f, 0.68f, 0.78f);
        }

        var medTr = cardTr.Find("ArtFrame/R_FloorMedallion");
        if (medTr != null)
        {
            var medImg = medTr.GetComponent<Image>();
            if (medImg != null)
            {
                if (HDungeonUITheme.MedallionSprite != null) medImg.sprite = HDungeonUITheme.MedallionSprite;
                medImg.color = isUnlocked ? Color.white : new Color(0.60f, 0.56f, 0.62f, 0.85f);
            }
            var flTmp = medTr.Find("FloorLabel")?.GetComponent<TextMeshProUGUI>();
            if (flTmp != null)
            {
                flTmp.text = $"<b>{stageNum}F</b>";
                flTmp.fontSize = 18f;
                flTmp.alignment = TextAlignmentOptions.Center;
                flTmp.color = isUnlocked ? new Color(1.0f, 0.94f, 0.72f) : new Color(0.65f, 0.62f, 0.68f);
                flTmp.raycastTarget = false;
                if (koreanFont != null) flTmp.font = koreanFont;
            }
        }

        var adTmp = cardTr.Find("ArtFrame/Desc")?.GetComponent<TextMeshProUGUI>();
        if (adTmp != null)
        {
            adTmp.text = isUnlocked
                ? $"<b><size=26><color=#{tagHex}>{stageGimmickTitles[stageNum - 1]}</color></size></b>\n<size=20><color=#FFF4D0>{stageDescs[stageNum - 1]}</color></size>"
                : "<b><size=26><color=#D1D5DB>봉인된 구역</color></size></b>\n<size=19><color=#9CA3AF>이전 층을 클리어하여\n해금할 수 있습니다.</color></size>";
            adTmp.fontSize = 22f;
            adTmp.lineSpacing = 4f;
            adTmp.alignment = TextAlignmentOptions.Center;
            if (koreanFont != null) adTmp.font = koreanFont;
        }

        var sTmp = cardTr.Find("Stars")?.GetComponent<TextMeshProUGUI>();
        if (sTmp != null)
        {
            int mask = rec != null ? rec.starMask : (stageNum < unlockedStage ? 7 : 0);
            sTmp.text = $"<size=44>{HStageRecordStore.ToRichText(mask)}</size>";
            sTmp.alignment = TextAlignmentOptions.Center;
            if (koreanFont != null) sTmp.font = koreanFont;
        }

        var tbImg = cardTr.Find("TimerBox")?.GetComponent<Image>();
        if (tbImg != null) HDungeonUITheme.StyleInset(tbImg, 1f);

        var ttTmp = cardTr.Find("TimerBox/TimerText")?.GetComponent<TextMeshProUGUI>();
        if (ttTmp != null)
        {
            float bestTime = rec != null ? rec.bestTime : 0f;
            string formattedTimer = (bestTime > 0.01f) ? FormatTime(bestTime) : "--:--";
            ttTmp.text = bestTime > 0.01f
                ? "<b><size=22><color=#FDE68A>클리어 타이머</color></size></b>\n<b><size=36><color=#FFF6D6>" + formattedTimer + "</color></size></b>"
                : "<b><size=22><color=#A89F91>클리어 타이머</color></size></b>\n<b><size=32><color=#777068>--:--</color></size></b>";
            ttTmp.lineSpacing = 4f;
            ttTmp.alignment = TextAlignmentOptions.Center;
            if (koreanFont != null) ttTmp.font = koreanFont;
        }

        var playBtnTr = cardTr.Find("Btn_EnterStage");
        if (playBtnTr != null)
        {
            var pbImg = playBtnTr.GetComponent<Image>();
            var pBtn = playBtnTr.GetComponent<Button>();
            var pbdBtn = playBtnTr.GetComponent<HDungeonUIButton>();

            if (pBtn != null)
            {
                pBtn.transition = Selectable.Transition.None;
                var pbNav = pBtn.navigation;
                pbNav.mode = Navigation.Mode.None;
                pBtn.navigation = pbNav;
                pBtn.onClick.RemoveAllListeners();
            }

            if (isUnlocked)
            {
                if (pbImg != null)
                {
                    if (figmaPrimaryBtnSprite != null)
                    {
                        pbImg.sprite = figmaPrimaryBtnSprite;
                        pbImg.type = Image.Type.Sliced;
                        pbImg.pixelsPerUnitMultiplier = 1.0f;
                        pbImg.color = Color.white;
                    }
                    else
                    {
                        pbImg.color = isCleared ? new Color(0.20f, 0.45f, 0.22f, 1f) : new Color(0.58f, 0.38f, 0.10f, 1f);
                    }
                }
                if (pbdBtn != null && pbImg != null) pbdBtn.SetNormalColor(pbImg.color);
                if (pBtn != null)
                {
                    int targetStage = stageNum;
                    pBtn.onClick.AddListener(() =>
                    {
                        if (pbdBtn != null) pbdBtn.AnimateClick(() => StartStage(targetStage));
                        else StartStage(targetStage);
                    });
                }
            }
            else
            {
                if (pbImg != null)
                {
                    if (figmaBackSprite != null)
                    {
                        pbImg.sprite = figmaBackSprite;
                        pbImg.type = Image.Type.Sliced;
                        pbImg.pixelsPerUnitMultiplier = 1.0f;
                        pbImg.color = new Color(0.55f, 0.52f, 0.58f, 0.90f);
                    }
                    else
                    {
                        pbImg.color = new Color(0.18f, 0.15f, 0.13f, 0.95f);
                    }
                }
                if (pbdBtn != null && pbImg != null) pbdBtn.SetNormalColor(pbImg.color);
                if (pBtn != null)
                {
                    int reqStage = stageNum - 1;
                    pBtn.onClick.AddListener(() =>
                    {
                        PlayButtonClickSound();
                        if (pbdBtn != null) pbdBtn.AnimateClick(() => ShowToast($"이전 층({reqStage}층)을 먼저 클리어해야 도전할 수 있습니다!"));
                        else ShowToast($"이전 층({reqStage}층)을 먼저 클리어해야 도전할 수 있습니다!");
                    });
                }
            }

            var pbtTmp = playBtnTr.Find("Text")?.GetComponent<TextMeshProUGUI>();
            if (pbtTmp != null)
            {
                pbtTmp.text = isUnlocked
                    ? (isCleared ? "<b><size=34><color=#FFF4D0>재도전하기</color></size></b>" : "<b><size=34><color=#FFF4D0>도전하기</color></size></b>")
                    : "<b><size=30><color=#888078>잠김</color></size></b>";
                pbtTmp.alignment = TextAlignmentOptions.Center;
                if (koreanFont != null) pbtTmp.font = koreanFont;
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>에디터에서 3D 타이틀 던전·캐러셀·UI 패널 및 세부 카드를 씬/프리팹 저장용으로 사전 베이크합니다.</summary>
    public void BakeLobbySceneAndUI()
    {
        totalStages = 5;
        EnsureAssets();
        FindOrCreateCanvas();
        EnsureFullscreenBackground();

        var torchRenderer = HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform);
        torchRenderer?.RebuildAndBake(_fullscreenBgTransform);

        if (titlePanel == null) titlePanel = FindPanelInField("Panel_DungeonTitle", E_UIField.Fixed);
        if (stageSelectPanel == null) stageSelectPanel = FindPanelInField("Panel_StageSelect", E_UIField.Normal0);
        if (subStageSelectPanel == null) subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);
        if (rankingPanel == null) rankingPanel = FindPanelInField("Panel_Ranking", E_UIField.Normal0);
        if (rankingPanel != null && _rankingPanelView == null)
            _rankingPanelView = rankingPanel.GetComponent<HDungeonRankingPanel>();

        var carousel = HDungeonStagePreviewCarousel.CreateOrGet();
        carousel?.RebuildAndBake();

        if (stageSelectPanel != null)
        {
            EnsureStageSelectBackdropDim(stageSelectPanel.transform);
            ConfigureStageSelectCleanLayout(stageSelectPanel.transform);
            var rawImg = stageSelectPanel.transform.Find("DioramaRawImage")?.GetComponent<RawImage>();
            if (rawImg != null && carousel != null)
            {
                rawImg.texture = carousel.GetRenderTexture();
                rawImg.color = Color.white;
            }
            _btnPlayImg = stageSelectPanel.transform.Find("Btn_PLAY")?.GetComponent<Image>();
            _btnPlayText = stageSelectPanel.transform.Find("Btn_PLAY/Text_Main")?.GetComponent<TextMeshProUGUI>();
            _btnPlaySubText = stageSelectPanel.transform.Find("Btn_PLAY/Text_Sub")?.GetComponent<TextMeshProUGUI>();
            RefreshCarouselUI(1);
        }

        if (subStageSelectPanel != null)
        {
            var bgOverlayImg = subStageSelectPanel.transform.Find("BgOverlay")?.GetComponent<Image>();
            if (bgOverlayImg != null)
                bgOverlayImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);
            var content = subStageSelectPanel.transform.Find("SubStageCardsScrollView/Viewport/Content");
            if (content != null) BuildSubStageCards(content, forceRebuild: true);
        }

        RefreshProfileBadges();
        carousel?.SetVisible(false);
        torchRenderer?.SetVisible(true);

        if (_fullscreenBgImage != null) _fullscreenBgImage.enabled = false;
        if (titlePanel != null) titlePanel.SetActive(true);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
    }
#endif

    /// <summary>세부 스테이지 패널(프리팹 셸)의 뒤로가기/좌우 스크롤 버튼 이벤트를 연결합니다.</summary>
    private void WireSubStagePanelButtons()
    {
        if (subStageSelectPanel == null) return;
        var root = subStageSelectPanel.transform;
        var scroll = root.Find("SubStageCardsScrollView")?.GetComponent<ScrollRect>();

        var back = root.Find("Btn_BackToWorldSelect");
        if (back != null)
        {
            var btn = back.GetComponent<Button>();
            var dBtn = back.GetComponent<HDungeonUIButton>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                if (dBtn != null) dBtn.AnimateClick(() => CloseSubStageSelect());
                else CloseSubStageSelect();
            });
        }

        void WireScroll(string name, float delta)
        {
            var tr = root.Find(name);
            if (tr == null || scroll == null) return;
            var btn = tr.GetComponent<Button>();
            var dBtn = tr.GetComponent<HDungeonUIButton>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                HSoundMng.PlayEffect(SoundClipNames.ScrollSound);
                System.Action move = () =>
                {
                    float targetPos = Mathf.Clamp01(scroll.horizontalNormalizedPosition + delta);
                    DOTween.To(() => scroll.horizontalNormalizedPosition, x => scroll.horizontalNormalizedPosition = x, targetPos, 0.25f).SetEase(Ease.OutCubic);
                };
                if (dBtn != null) dBtn.AnimateClick(() => move()); else move();
            });
        }
        WireScroll("Btn_ScrollLeft", -0.25f);
        WireScroll("Btn_ScrollRight", 0.25f);
    }

    public void ShowSubStageSelect()
    {
        // NormalField 1의 Panel_SubStageSelect 프리팹 셸을 재사용하고, 카드만 최신 기록으로 다시 채웁니다.
        if (subStageSelectPanel == null)
            subStageSelectPanel = FindPanelInField("Panel_SubStageSelect", E_UIField.Normal1);
        if (subStageSelectPanel == null)
            CreateSubStageSelectPanel();

        var content = subStageSelectPanel.transform.Find("SubStageCardsScrollView/Viewport/Content");
        if (content != null) BuildSubStageCards(content);
        WireSubStagePanelButtons();
        var subScroll = subStageSelectPanel.transform.Find("SubStageCardsScrollView")?.GetComponent<ScrollRect>();
        if (subScroll != null) subScroll.horizontalNormalizedPosition = 0f;

        RefreshProfileBadges();
        // 뒤쪽 월드 선택 UI와 캐러셀을 숨겨 겹침을 방지하고, 3D 툰 던전 배경을 은은하게 비춥니다
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);

        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }
        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        (HDungeonTitle3DTorchRenderer.Instance ?? HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform))?.SetVisible(true);

        var bgOverlayImg = subStageSelectPanel.transform.Find("BgOverlay")?.GetComponent<Image>();
        if (bgOverlayImg != null)
        {
            bgOverlayImg.color = new Color(0.02f, 0.015f, 0.045f, 0.58f);
        }

        ResetAllButtons(subStageSelectPanel);
        subStageSelectPanel.SetActive(true);
        subStageSelectPanel.transform.SetAsLastSibling();
    }

    public void CloseSubStageSelect()
    {
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        ShowStageSelect();
    }

    private static void EnsureStageSelectBackdropDim(Transform stagePanel)
    {
        if (stagePanel == null) return;
        var existing = stagePanel.Find("StageSelectBackdropDim");
        Image img;
        if (existing == null)
        {
            var obj = new GameObject("StageSelectBackdropDim", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(stagePanel, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            img = obj.GetComponent<Image>();
            existing = obj.transform;
        }
        else
        {
            img = existing.GetComponent<Image>();
        }
        if (img != null)
        {
            img.color = new Color(0.03f, 0.025f, 0.055f, 0.96f);
            img.raycastTarget = false;
        }
        existing.SetAsFirstSibling();
    }

    /// <summary>
    /// 스테이지 선택 상단 '테마(월드) 선택' 위치를 맵 이름 헤더 플레이트로 전환하고,
    /// 상단 3개 탭 바 및 하단 중복 이름 카드를 숨겨 중앙 3D 모형이 가려지지 않게 정리합니다.
    /// </summary>
    private void ConfigureStageSelectCleanLayout(Transform stagePanel)
    {
        if (stagePanel == null) return;

        var topHeader = stagePanel.Find("TopCenterHeader") as RectTransform;
        if (topHeader != null)
        {
            topHeader.anchorMin = new Vector2(0.5f, 1f);
            topHeader.anchorMax = new Vector2(0.5f, 1f);
            topHeader.pivot = new Vector2(0.5f, 1f);
            topHeader.anchoredPosition = new Vector2(0f, -22f);
            topHeader.sizeDelta = new Vector2(680f, 96f);

            var headerPlateSprite = HDungeonUITheme.HeaderSprite;
            var headerImg = topHeader.GetComponent<Image>() ?? topHeader.gameObject.AddComponent<Image>();
            if (headerPlateSprite != null)
            {
                headerImg.sprite = headerPlateSprite;
                headerImg.type = Image.Type.Sliced;
                headerImg.pixelsPerUnitMultiplier = 1.0f;
                headerImg.color = Color.white;
            }
            else
            {
                headerImg.color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
            }
            headerImg.raycastTarget = false;

            var titleTr = topHeader.Find("StageSelectTitle") as RectTransform;
            if (titleTr != null)
            {
                titleTr.anchorMin = Vector2.zero;
                titleTr.anchorMax = Vector2.one;
                titleTr.offsetMin = new Vector2(24f, 6f);
                titleTr.offsetMax = new Vector2(-24f, -6f);

                var tmp = titleTr.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    _stageTitleText = tmp;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.fontSize = 46f;
                    tmp.characterSpacing = 1.5f;
                    tmp.enableWordWrapping = false;
                    tmp.raycastTarget = false;
                    if (koreanFont != null) tmp.font = koreanFont;
                }
            }
        }

        var stepBar = stagePanel.Find("WorldStepNavigationBar");
        if (stepBar != null) stepBar.gameObject.SetActive(false);

        var centerCard = stagePanel.Find("CenterStageInfoCard");
        if (centerCard != null) centerCard.gameObject.SetActive(false);

        _statusBadgeBg = null;
        _stageStatusText = null;
        _stageDescText = null;
        _stageRecordText = null;
    }

    private static string BuildProfileBadgeText(string nick)
    {
        return $"<b><size=22><color=#FDE68A>수습기사</color> <color=#A8977E>[이름 변경]</color></size></b>\n<b><size=32><color=#FFFFFF>{nick}</color></size></b>";
    }

    /// <summary>프리팹으로 저장된 패널의 프로필 배지 닉네임을 현재 닉네임으로 갱신합니다 (프리팹에 저장된 이름이 그대로 보이지 않도록).</summary>
    private void RefreshProfileBadges()
    {
        string nick = HClearRecordBoard.HasNickName ? HClearRecordBoard.NickName : "지휘관";
        foreach (var panel in new[] { titlePanel, stageSelectPanel, subStageSelectPanel })
        {
            if (panel == null) continue;
            var text = panel.transform.Find("UserProfileBadge/Text")?.GetComponent<TextMeshProUGUI>();
            if (text != null) text.text = BuildProfileBadgeText(nick);
        }
    }

    public void ShowTitle()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        RefreshProfileBadges();
        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 0.5f);
        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(true);

        ResetAllButtons(titlePanel);
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg != null && !HDungeonStoryIntroCutscene.IsPlaying)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }
            titlePanel.SetActive(true);
        }
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
    }

    public void ShowStageSelect()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        RefreshProfileBadges();

        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }
        EnsureStageSelectBackdropDim(stageSelectPanel?.transform);
        ConfigureStageSelectCleanLayout(stageSelectPanel?.transform);

        (HDungeonTitle3DTorchRenderer.Instance ?? HDungeonTitle3DTorchRenderer.AttachOrGet(_fullscreenBgTransform))?.SetVisible(false);

        var carousel = HDungeonStagePreviewCarousel.Instance ?? HDungeonStagePreviewCarousel.CreateOrGet();
        if (carousel != null)
        {
            carousel.SetVisible(true);
            int targetTheme = 1; // 테마 1(던전: 마왕의 성탑) 기본 선택
            carousel.SetIndexImmediate(targetTheme);
            RefreshCarouselUI(targetTheme);
        }

        ResetAllButtons(stageSelectPanel);
        if (carousel != null && carousel.PreviewCamera != null)
        {
            carousel.PreviewCamera.Render();
        }
        if (titlePanel != null) titlePanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(true);
    }

    public void ShowRanking()
    {
        if (titlePanel == null || stageSelectPanel == null || rankingPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null)
        {
            _fullscreenBgImage.enabled = false;
        }

        HDungeonStagePreviewCarousel.Instance?.SetVisible(false);
        HDungeonTitle3DTorchRenderer.Instance?.SetVisible(true);

        ResetAllButtons(rankingPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        if (subStageSelectPanel != null) subStageSelectPanel.SetActive(false);
        rankingPanel.SetActive(true);
        _rankingPanelView.Open();
        if (HSoundMng.I != null) HSoundMng.PlayEffect(SoundClipNames.Open);
    }

    private void ResetAllButtons(GameObject panel)
    {
        if (panel == null) return;
        var buttons = panel.GetComponentsInChildren<Button>(true);
        foreach (var btn in buttons)
        {
            if (btn != null)
            {
                btn.transition = Selectable.Transition.None;
                var nav = btn.navigation;
                nav.mode = Navigation.Mode.None;
                btn.navigation = nav;
            }
        }
        var dButtons = panel.GetComponentsInChildren<HDungeonUIButton>(true);
        foreach (var b in dButtons)
        {
            if (b != null) b.ResetToRestState();
        }
    }

    public void RefreshStageSelectButtons()
    {
        var carousel = HDungeonStagePreviewCarousel.Instance;
        if (carousel != null)
        {
            int targetTheme = Mathf.Clamp(carousel.CurrentIndex, 1, 3);
            carousel.SetIndexImmediate(targetTheme);
            RefreshCarouselUI(targetTheme);
        }
        else
        {
            RefreshCarouselUI(1);
        }
    }

    public static string FormatTime(float time)
    {
        if (time <= 0.01f) return "--:--";
        int minutes = Mathf.FloorToInt(time / 60f);
        float seconds = time % 60f;
        return string.Format("{0:00}:{1:00.00}", minutes, seconds);
    }

    public void StartStage(int stageIndex)
    {
        HSoundMng.PlayEffect(SoundClipNames.StartButton);
        PlayerPrefs.SetInt("SelectedStage", stageIndex);
        PlayerPrefs.Save();

        // [리뉴얼] 게임 씬을 5_RenewGameScene으로 (이름은 HRenewSceneNames에서 관리)
        HSceneLoadingOverlay.LoadScene(HRenewSceneNames.GameScene);
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}

/// <summary>
/// 3D 디오라마 화면을 마우스 드래그 또는 모바일 터치 스와이프로 좌우 전환할 수 있게 해주는 핸들러
/// </summary>
public class HCarouselSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private Action _onSwipeLeft;
    private Action _onSwipeRight;
    private Vector2 _dragStartPos;
    private bool _swiped;

    public void Init(Action onSwipeLeft, Action onSwipeRight)
    {
        _onSwipeLeft = onSwipeLeft;
        _onSwipeRight = onSwipeRight;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragStartPos = eventData.position;
        _swiped = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_swiped) return;
        float deltaX = eventData.position.x - _dragStartPos.x;
        if (Mathf.Abs(deltaX) > 60f)
        {
            _swiped = true;
            if (deltaX < 0f) _onSwipeLeft?.Invoke();
            else _onSwipeRight?.Invoke();
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _swiped = false;
    }
}