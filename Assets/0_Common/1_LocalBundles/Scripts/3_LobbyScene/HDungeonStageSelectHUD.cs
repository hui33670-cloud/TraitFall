using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 깔끔하고 모던한 다크 판타지 스타일의 메인 타이틀 및 32개 스테이지 선택 창 (Stage Select) UI 관리자.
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
    public Sprite frameCardSprite;

    [System.NonSerialized] public GameObject titlePanel;
    [System.NonSerialized] public GameObject stageSelectPanel;
    [System.NonSerialized] public GameObject rankingPanel;
    private HDungeonRankingPanel _rankingPanelView;

    [Header("[상태]")]
    public int totalStages = 32;

    private Transform _safeAreaContentTransform;
    private Transform _fullscreenBgTransform;
    private Image _fullscreenBgImage;
    private HDungeonAtmosphereVFX _atmosphereVFX;
    private TextMeshProUGUI _progressText;
    private Image _progressBarFill;
    private List<Button> _stageButtons = new List<Button>();

    private void Awake()
    {
        Instance = this;
        EnsureAssets();
        FindOrCreateCanvas();
    }

    private void Start()
    {
        BuildDungeonUI();
        ShowTitle();
        HSoundMng.PlayBgmTrack(SoundClipNames.Bgm, fadeIn: 1.0f);

        // 첫 실행 시 오프닝 스토리 재생 (타이틀 화면 진입을 방해하지 않음)
        PlayIntroCutsceneIfFirstTime();
    }

    private void PlayIntroCutsceneIfFirstTime()
    {
        // [오프닝 스토리 컷씬 & 이름 설정]: 이름이 없거나 첫 진입 시 인트로 -> 이름 설정 플로우 자동 진행
        if (PlayerPrefs.GetInt("IntroStorySeen", 0) == 0 || !HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
    }

    /// <summary>
    /// 게임 시작 버튼 클릭 시 호출:
    /// 닉네임이 등록되어 있지 않으면 인트로 -> 닉네임 설정 플로우를 진행하고,
    /// 이미 닉네임이 있으면 닉네임 수정 없이 즉시 스테이지 선택 화면으로 진입합니다.
    /// (이름 수정은 게임 다시 시작을 통해서만 가능)
    /// </summary>
    public void OnGameStartButtonClicked()
    {
        if (!HClearRecordBoard.HasNickName)
        {
            StartNewGameIntroAndNameFlow();
        }
        else
        {
            ShowStageSelect();
        }
    }

    /// <summary>
    /// 신규 게임 시작 또는 게임 다시 시작 시 인트로 스토리 컷씬을 재생하고,
    /// 완료/스킵 시 이름 설정 모달을 띄워 완료 후 스테이지 선택으로 연결합니다.
    /// </summary>
    public void StartNewGameIntroAndNameFlow()
    {
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }

        HDungeonStoryIntroCutscene.ShowCutscene(() =>
        {
            // 인트로 컷씬 완료(또는 스킵) 시 이름 입력 모달 표시 (필수 모드로 기본 이름 건너뛰기 지원)
            HNicknameModal.Show(true, () =>
            {
                if (titlePanel != null)
                {
                    var cg = titlePanel.GetComponent<CanvasGroup>();
                    if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
                    cg.DOKill();
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }
                ShowStageSelect();
            });
        });
    }

    public void PlayIntroCutscene()
    {
        if (titlePanel != null)
        {
            var cg = titlePanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 0f;
        }

        HDungeonStoryIntroCutscene.ShowCutscene(() =>
        {
            if (titlePanel != null)
            {
                var cg = titlePanel.GetComponent<CanvasGroup>();
                if (cg == null) cg = titlePanel.AddComponent<CanvasGroup>();
                cg.DOKill();
                cg.interactable = true;
                cg.blocksRaycasts = true;
                cg.DOFade(1f, 0.6f).SetUpdate(true);
            }
        });
    }

    public void EnsureAssets()
    {
        if (koreanFont == null || koreanFont.name.Contains("Maplestory"))
        {
            koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (koreanFont == null)
            {
#if UNITY_EDITOR
                koreanFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Malgun_Clean_SDF.asset");
#endif
            }
        }

        if (headerFont == null)
        {
            headerFont = Resources.Load<TMP_FontAsset>("Fonts/Oswald_Bold_SDF");
            if (headerFont == null)
            {
#if UNITY_EDITOR
                headerFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/Fonts/Oswald_Bold_SDF.asset");
#endif
            }
        }

        if (bgTitleSprite == null) bgTitleSprite = Resources.Load<Sprite>("UI/bg_dungeon_title");
        if (bgStagesSprite == null) bgStagesSprite = Resources.Load<Sprite>("UI/bg_dungeon_stages");
        if (bannerHeaderSprite == null) bannerHeaderSprite = Resources.Load<Sprite>("UI/banner_dungeon_header");
        if (btnMenuSprite == null) btnMenuSprite = Resources.Load<Sprite>("UI/btn_title_menu");
        if (btnBackSprite == null) btnBackSprite = Resources.Load<Sprite>("UI/btn_back");
        if (btnClearedSprite == null) btnClearedSprite = Resources.Load<Sprite>("UI/btn_stage_cleared");
        if (btnActiveSprite == null) btnActiveSprite = Resources.Load<Sprite>("UI/btn_stage_active");
        if (btnLockedSprite == null) btnLockedSprite = Resources.Load<Sprite>("UI/btn_stage_locked");
        if (frameCardSprite == null) frameCardSprite = Resources.Load<Sprite>("UI/frame_dungeon_card");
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

        // 1. Fullscreen Background Root (노치 및 화면 전체 영역을 덮는 최하위 레이어)
        var existingBgLayer = rootParent.Find("FullScreen_Background_Layer");
        if (existingBgLayer != null)
        {
            _fullscreenBgTransform = existingBgLayer;
        }
        else
        {
            var bgRootObj = new GameObject("FullScreen_Background_Layer", typeof(RectTransform));
            bgRootObj.transform.SetParent(rootParent, false);
            bgRootObj.transform.SetAsFirstSibling(); // SafeAreaPanel보다 뒤에 렌더링되도록 최하단 형제로 배치

            var bgRect = bgRootObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            _fullscreenBgTransform = bgRootObj.transform;
        }

        // 2. Safe Area Content Transform (노치 및 둥근 모서리에 침범되지 않는 안전 영역 레이어)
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
        if (_fullscreenBgTransform == null) FindOrCreateCanvas();
        if (_fullscreenBgTransform == null) return;

        // 1. 배경 이미지 오브젝트 탐색 또는 생성
        var bgObj = _fullscreenBgTransform.Find("DungeonFullscreenBG");
        if (bgObj == null)
        {
            var go = new GameObject("DungeonFullscreenBG", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_fullscreenBgTransform, false);
            go.transform.SetAsFirstSibling();
            bgObj = go.transform;
        }

        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        // 극단적인 노치 / 모바일 해상도에서도 외곽 공백이 생기지 않도록 살짝 오버스캔
        bgRect.offsetMin = new Vector2(-30f, -30f);
        bgRect.offsetMax = new Vector2(30f, 30f);

        _fullscreenBgImage = bgObj.GetComponent<Image>();
        _fullscreenBgImage.raycastTarget = false;
        _fullscreenBgImage.type = Image.Type.Simple;
        _fullscreenBgImage.sprite = bgTitleSprite;
        _fullscreenBgImage.color = Color.white;

        // 배경 서서히 살아 숨쉬는 듯한 미세 줌 펄스 (살아있는 지하 동굴 분위기)
        bgObj.DOKill();
        bgObj.localScale = Vector3.one;
        bgObj.DOScale(1.032f, 7.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 2. 풀스크린 대기 파티클 효과 (Atmosphere VFX: 부유 먼지, 룬 불씨, 비네트, 안개)
        if (_fullscreenBgTransform.GetComponent<HDungeonAtmosphereVFX>() == null)
        {
            _atmosphereVFX = _fullscreenBgTransform.gameObject.AddComponent<HDungeonAtmosphereVFX>();
        }
    }

    public void BuildDungeonUI()
    {
        EnsureAssets();
        FindOrCreateCanvas();
        EnsureFullscreenBackground();

        // 기존에 생성된 타이틀 및 스테이지 패널 정리 (FindObjectsOfType 씬 전수조사 배제)
        if (_safeAreaContentTransform != null)
        {
            for (int i = _safeAreaContentTransform.childCount - 1; i >= 0; i--)
            {
                var child = _safeAreaContentTransform.GetChild(i);
                if (child != null && (child.name == "Panel_DungeonTitle" || child.name == "Panel_StageSelect" || child.name == "Panel_Ranking"))
                {
                    child.DOKill();
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        titlePanel = null;
        stageSelectPanel = null;
        rankingPanel = null;
        _rankingPanelView = null;

        // 레거시 UI 비활성화
        var fixedField = GameObject.Find("FixedField");
        if (fixedField != null) fixedField.SetActive(false);
        var oldStartBtn = GameObject.Find("GotoGameSceneBtn");
        if (oldStartBtn != null) oldStartBtn.SetActive(false);
        var oldExitBtn = GameObject.Find("ExitBtn");
        if (oldExitBtn != null) oldExitBtn.SetActive(false);

        // 1. 타이틀 패널 생성 (SafeArea 내부의 단일 투명 컨테이너)
        CreateTitlePanel();

        // 2. 스테이지 선택 창 생성 (SafeArea 내부의 단일 투명 컨테이너)
        CreateStageSelectPanel();

        // 3. 랭킹 화면 생성
        _rankingPanelView = HDungeonRankingPanel.Create(_safeAreaContentTransform, koreanFont, headerFont, btnBackSprite, totalStages, ShowTitle);
        rankingPanel = _rankingPanelView.gameObject;
    }

    // =========================================================================
    // 1. 타이틀 화면 (Title Panel)
    // =========================================================================
    private void CreateTitlePanel()
    {
        titlePanel = new GameObject("Panel_DungeonTitle", typeof(RectTransform));
        titlePanel.transform.SetParent(_safeAreaContentTransform, false);

        var rect = titlePanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 배경은 SafeArea 밖의 _fullscreenBgTransform에 위치하므로 패널 내부는 투명하게 유지

        // 중앙 타이틀 헤더 구역 (적정 여백과 정돈된 비율)
        var headerObj = new GameObject("TitleHeaderSection", typeof(RectTransform));
        headerObj.transform.SetParent(titlePanel.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0.5f, 0.70f);
        hRect.anchorMax = new Vector2(0.5f, 0.70f);
        hRect.pivot = new Vector2(0.5f, 0.5f);
        hRect.sizeDelta = new Vector2(1400f, 260f);

        // 메인 타이틀: TRAIT FALL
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

        // [살아있는 게임성 연출] 타이틀 텍스트 부드러운 상하 부유 및 호흡 스케일
        titleTextObj.transform.DOScale(1.025f, 2.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        tText.DOColor(new Color(1.0f, 0.95f, 0.80f, 1f), 2.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 슬림 골드 디바이더 (기존 1060x50 눌림 해결 -> 800x85 & preserveAspect 적용)
        if (bannerHeaderSprite != null)
        {
            var divObj = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
            divObj.transform.SetParent(headerObj.transform, false);
            var dRect = divObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0.5f);
            dRect.anchorMax = new Vector2(0.5f, 0.5f);
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.anchoredPosition = new Vector2(0f, -32f);
            dRect.sizeDelta = new Vector2(800f, 85f);
            var dImg = divObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.preserveAspect = true; // 중요: 중앙 룬/원형 문양이 찌그러지지 않고 본래 비율로 선명하게 표시
            dImg.color = Color.white;
            dImg.raycastTarget = false;

            // 디바이더 부드러운 빛 번짐 펄스
            dImg.DOFade(0.78f, 2.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }

        // 서브타이틀
        var subTextObj = new GameObject("SubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
        subTextObj.transform.SetParent(headerObj.transform, false);
        var subRect = subTextObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 0.5f);
        subRect.anchorMax = new Vector2(0.5f, 0.5f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.anchoredPosition = new Vector2(0f, -82f);
        subRect.sizeDelta = new Vector2(1200f, 36f);
        var subText = subTextObj.GetComponent<TextMeshProUGUI>();
        subText.raycastTarget = false;
        subText.text = "THE RUNIC DUNGEON ABYSS";
        subText.fontSize = 24f;
        subText.characterSpacing = 12f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(0.85f, 0.75f, 0.55f, 0.95f);
        if (headerFont != null) subText.font = headerFont;

        // 서브타이틀 은은한 황금빛 룬 펄스
        subText.DOColor(new Color(0.95f, 0.82f, 0.58f, 1f), 3.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 메뉴 버튼 컨테이너 (게임 시작 / 조작 가이드 / 환경 설정 / 게임 종료 4개 버튼)
        var menuPanel = new GameObject("MenuContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
        menuPanel.transform.SetParent(titlePanel.transform, false);
        var mpRect = menuPanel.GetComponent<RectTransform>();
        mpRect.anchorMin = new Vector2(0.5f, 0.29f);
        mpRect.anchorMax = new Vector2(0.5f, 0.29f);
        mpRect.pivot = new Vector2(0.5f, 0.5f);
        mpRect.sizeDelta = new Vector2(700f, 350f);

        var layout = menuPanel.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;

        // 1. 게임 시작 (신규/미등록 시 인트로->이름 설정 진행, 이미 이름 등록 시 즉시 스테이지 선택 진입)
        CreateCleanMenuButton(menuPanel.transform, "<b><color=#FFF4D0>게임 시작</color></b>", () =>
        {
            OnGameStartButtonClicked();
        }, Color.white, width: 660f, height: 76f, fontSize: 28f);

        // 2. 조작 가이드 (튜토리얼 팝업)
        CreateCleanMenuButton(menuPanel.transform, "<b><color=#FDE68A>조작 가이드</color></b>", () =>
        {
            HDungeonGuideDialogue.ShowTutorialPopup();
        }, new Color(1.0f, 0.92f, 0.65f, 1f), width: 660f, height: 72f, fontSize: 25f);

        // 3. 환경 설정 (사운드 / 닉네임 / 오프닝 스토리 / 진행도 초기화)
        CreateCleanMenuButton(menuPanel.transform, "<b><color=#F5C98A>환경 설정</color></b>", () =>
        {
            HDungeonSettingsModal.Open(isGameScene: false);
        }, new Color(0.96f, 0.79f, 0.54f, 1f), width: 660f, height: 72f, fontSize: 25f);

        // 4. 게임 종료
        CreateCleanMenuButton(menuPanel.transform, "<b><color=#C9B8A0>게임 종료</color></b>", () =>
        {
            if (LobbyScene.I != null)
            {
                LobbyScene.I.ExitBtn();
            }
            else
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }, new Color(0.79f, 0.72f, 0.63f, 1f), width: 660f, height: 72f, fontSize: 25f);

        // 상단 우측 설정 버튼 & 랭킹 버튼 (모바일 터치 친화적으로 크기 대폭 확대)
        CreateTitleTopButtons(titlePanel.transform);

    }

        private void CreateTitleTopButtons(Transform parent)
    {
        // 1. ⚙ 설정 버튼 (맨 우측: -40f, -36f, 사이즈 150x72, 폰트 24f)
        var existingSettings = parent.Find("Btn_TitleSettings");
        if (existingSettings == null)
        {
            var btnObj = new GameObject("Btn_TitleSettings", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
            btnObj.transform.SetParent(parent, false);

            var rect = btnObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-40f, -36f);
            rect.sizeDelta = new Vector2(150f, 72f);

            var img = btnObj.GetComponent<Image>();
            HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);

            var dBtn = btnObj.GetComponent<HDungeonUIButton>();
            var btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                dBtn.AnimateClick(() =>
                {
                    HDungeonSettingsModal.Open(isGameScene: false);
                });
            });

            var textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(btnObj.transform, false);
            var tRect = textObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = Vector2.zero;
            tRect.offsetMax = Vector2.zero;

            var tmp = textObj.GetComponent<TextMeshProUGUI>();
            tmp.text = "<b><color=#FAE6B3>설정</color></b>";
            tmp.fontSize = 24f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            if (koreanFont != null) tmp.font = koreanFont;
        }

        // 2. ★ 랭킹 버튼 (설정 버튼 좌측: -215f, -36f, 사이즈 165x72, 폰트 24f)
        var existingRanking = parent.Find("Btn_TitleRanking");
        if (existingRanking == null)
        {
            var rkObj = new GameObject("Btn_TitleRanking", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
            rkObj.transform.SetParent(parent, false);

            var rkRect = rkObj.GetComponent<RectTransform>();
            rkRect.anchorMin = new Vector2(1f, 1f);
            rkRect.anchorMax = new Vector2(1f, 1f);
            rkRect.pivot = new Vector2(1f, 1f);
            rkRect.anchoredPosition = new Vector2(-215f, -36f);
            rkRect.sizeDelta = new Vector2(165f, 72f);

            var rkImg = rkObj.GetComponent<Image>();
            HDungeonUITheme.StyleButton(rkImg, HDungeonUITheme.ButtonStyle.Secondary, 1.4f);

            var rkdBtn = rkObj.GetComponent<HDungeonUIButton>();
            var rkBtn = rkObj.GetComponent<Button>();
            rkBtn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                rkdBtn.AnimateClick(() =>
                {
                    ShowRanking();
                });
            });

            var rkTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            rkTextObj.transform.SetParent(rkObj.transform, false);
            var rktRect = rkTextObj.GetComponent<RectTransform>();
            rktRect.anchorMin = Vector2.zero;
            rktRect.anchorMax = Vector2.one;
            rktRect.offsetMin = Vector2.zero;
            rktRect.offsetMax = Vector2.zero;

            var rkTmp = rkTextObj.GetComponent<TextMeshProUGUI>();
            rkTmp.text = "<b><color=#FBBF24>★ 랭킹</color></b>";
            rkTmp.fontSize = 24f;
            rkTmp.alignment = TextAlignmentOptions.Center;
            rkTmp.raycastTarget = false;
            if (koreanFont != null) rkTmp.font = koreanFont;
        }
    }

    private GameObject CreateCleanMenuButton(Transform parent, string richText, UnityEngine.Events.UnityAction onClick, Color textColor, float width = 720f, float height = 90f, float fontSize = 26f)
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
            img.color = Color.white;
            img.type = Image.Type.Sliced; // 9-슬라이스로 모서리/보석 눌림 방지
        }
        else
        {
            img.color = new Color(0.11f, 0.12f, 0.16f, 1f);
        }

        var dungeonBtn = btnObj.GetComponent<HDungeonUIButton>();

        var btn = btnObj.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dungeonBtn.AnimateClick(() => onClick?.Invoke());
        });

        // 텍스트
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
    // 2. 스테이지 선택 창 (Stage Select Panel - 4x8 Grid = 32 Stages)
    // =========================================================================
    private void CreateStageSelectPanel()
    {
        stageSelectPanel = new GameObject("Panel_StageSelect", typeof(RectTransform));
        stageSelectPanel.transform.SetParent(_safeAreaContentTransform, false);

        var rect = stageSelectPanel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        // 배경은 SafeArea 밖의 _fullscreenBgTransform에 위치하므로 패널 내부는 투명하게 유지

        // 1) 타이틀 헤더 섹션
        var headerSec = new GameObject("HeaderSection", typeof(RectTransform));
        headerSec.transform.SetParent(stageSelectPanel.transform, false);
        var hsRect = headerSec.GetComponent<RectTransform>();
        hsRect.anchorMin = new Vector2(0.5f, 0.90f);
        hsRect.anchorMax = new Vector2(0.5f, 0.90f);
        hsRect.pivot = new Vector2(0.5f, 0.5f);
        hsRect.sizeDelta = new Vector2(800f, 110f);

        // 타이틀: STAGE SELECT
        var titleObj = new GameObject("Title_StageSelect", typeof(RectTransform), typeof(TextMeshProUGUI));
        titleObj.transform.SetParent(headerSec.transform, false);
        var titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 0.70f);
        titleRect.anchorMax = new Vector2(0.5f, 0.70f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(700f, 50f);
        var titleText = titleObj.GetComponent<TextMeshProUGUI>();
        titleText.text = "STAGE SELECT";
        titleText.fontSize = 46f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.characterSpacing = 8f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = new Color(0.96f, 0.88f, 0.65f);
        if (headerFont != null) titleText.font = headerFont;

        // 슬림 디바이더 (preserveAspect 적용)
        if (bannerHeaderSprite != null)
        {
            var dObj = new GameObject("HeaderDivider", typeof(RectTransform), typeof(Image));
            dObj.transform.SetParent(headerSec.transform, false);
            var dRect = dObj.GetComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0.40f);
            dRect.anchorMax = new Vector2(0.5f, 0.40f);
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.sizeDelta = new Vector2(500f, 55f);
            var dImg = dObj.GetComponent<Image>();
            dImg.sprite = bannerHeaderSprite;
            dImg.preserveAspect = true;
            dImg.color = Color.white;
            dImg.raycastTarget = false;
        }

        // 서브 안내문
        var subObj = new GameObject("SubGuide", typeof(RectTransform), typeof(TextMeshProUGUI));
        subObj.transform.SetParent(headerSec.transform, false);
        var subRect = subObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 0.08f);
        subRect.anchorMax = new Vector2(0.5f, 0.08f);
        subRect.pivot = new Vector2(0.5f, 0.5f);
        subRect.sizeDelta = new Vector2(800f, 26f);
        var subText = subObj.GetComponent<TextMeshProUGUI>();
        subText.text = "클리어 시 다음 층이 개방됩니다. 도전할 던전 층을 선택하세요.";
        subText.fontSize = 15f;
        subText.characterSpacing = 1f;
        subText.alignment = TextAlignmentOptions.Center;
        subText.color = new Color(0.68f, 0.60f, 0.48f, 0.9f);
        if (koreanFont != null) subText.font = koreanFont;

        // 3) 32개 스테이지 그리드 컨테이너 패널
        var panelObj = new GameObject("GridPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(stageSelectPanel.transform, false);
        var pRect = panelObj.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 0.50f);
        pRect.anchorMax = new Vector2(0.5f, 0.50f);
        pRect.pivot = new Vector2(0.5f, 0.5f);
        pRect.sizeDelta = new Vector2(1380f, 630f);
        var pImg = panelObj.GetComponent<Image>();
        pImg.color = new Color(0.035f, 0.027f, 0.02f, 0.93f);
        var pOutline = panelObj.AddComponent<Outline>();
        pOutline.effectColor = new Color(0.54f, 0.40f, 0.20f, 1f);
        pOutline.effectDistance = new Vector2(2f, -2f);

        var gridObj = new GameObject("StageGrid_4x8", typeof(RectTransform), typeof(GridLayoutGroup));
        gridObj.transform.SetParent(panelObj.transform, false);
        var gridRect = gridObj.GetComponent<RectTransform>();
        gridRect.anchorMin = Vector2.zero;
        gridRect.anchorMax = Vector2.one;
        gridRect.offsetMin = new Vector2(25f, 20f);
        gridRect.offsetMax = new Vector2(-25f, -20f);

        var grid = gridObj.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(148f, 126f);
        grid.spacing = new Vector2(20f, 16f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 8;
        grid.childAlignment = TextAnchor.MiddleCenter;

        // 4) 32개 스테이지 버튼 동적 생성
        _stageButtons.Clear();
        int unlockedStage = PlayerPrefs.GetInt("UnlockedStage", 1);

        for (int i = 1; i <= totalStages; i++)
        {
            int stageNum = i;
            var slotObj = CreateCleanStageSlotButton(gridObj.transform, stageNum, unlockedStage);
            _stageButtons.Add(slotObj.GetComponent<Button>());
        }

        // 5) 하단 진행률 바 & 뒤로가기 버튼
        CreateCleanFooterControls(stageSelectPanel.transform, unlockedStage);

        stageSelectPanel.SetActive(false);
    }

    private GameObject CreateCleanStageSlotButton(Transform parent, int stageNum, int unlockedStage)
    {
        bool isUnlocked = stageNum <= unlockedStage;
        var stageRecord = HStageRecordStore.Get(stageNum);
        bool isCleared = stageNum < unlockedStage || stageRecord != null;
        bool isCurrent = stageNum == unlockedStage;

        var btnObj = new GameObject($"StageBtn_{stageNum}", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);

        var rect = btnObj.GetComponent<RectTransform>();
        var img = btnObj.GetComponent<Image>();
        var btn = btnObj.GetComponent<Button>();

        // 스프라이트 적용
        if (isCleared)
        {
            if (btnClearedSprite != null)
            {
                img.sprite = btnClearedSprite;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.14f, 0.12f, 0.09f, 1f);
            }
        }
        else if (isCurrent)
        {
            if (btnActiveSprite != null)
            {
                img.sprite = btnActiveSprite;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.07f, 0.16f, 0.21f, 1f);
            }
        }
        else
        {
            if (btnLockedSprite != null)
            {
                img.sprite = btnLockedSprite;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.09f, 0.09f, 0.12f, 0.95f);
            }
        }

        // 중앙 스테이지 번호 ("01", "02", ...)
        var numObj = new GameObject("NumText", typeof(RectTransform), typeof(TextMeshProUGUI));
        numObj.transform.SetParent(btnObj.transform, false);
        var nRect = numObj.GetComponent<RectTransform>();
        nRect.anchorMin = Vector2.zero;
        nRect.anchorMax = Vector2.one;

        var nText = numObj.GetComponent<TextMeshProUGUI>();
        nText.raycastTarget = false;
        nText.text = stageNum.ToString("D2");
        nText.fontStyle = FontStyles.Bold;
        nText.alignment = TextAlignmentOptions.Center;
        if (headerFont != null) nText.font = headerFont;

        // 하단 상태 표시 배지
        var badgeObj = new GameObject("BadgeText", typeof(RectTransform), typeof(TextMeshProUGUI));
        badgeObj.transform.SetParent(btnObj.transform, false);
        var bdRect = badgeObj.GetComponent<RectTransform>();
        bdRect.anchorMin = new Vector2(0f, 0.09f);
        bdRect.anchorMax = new Vector2(1f, 0.28f);
        bdRect.offsetMin = Vector2.zero;
        bdRect.offsetMax = Vector2.zero;
        var bdText = badgeObj.GetComponent<TextMeshProUGUI>();
        bdText.raycastTarget = false;
        bdText.fontStyle = FontStyles.Bold;
        bdText.alignment = TextAlignmentOptions.Center;

        if (isCleared)
        {
            nRect.offsetMin = new Vector2(0f, 16f);
            nRect.offsetMax = new Vector2(0f, -4f);
            nText.fontSize = 42f;
            nText.color = new Color(1.0f, 0.95f, 0.80f);

bdText.text = HStageRecordStore.ToRichText(stageRecord != null ? stageRecord.starMask : 0);
            bdText.fontSize = 15f;
            bdText.characterSpacing = 2f;
            bdText.color = Color.white;
            if (koreanFont != null) bdText.font = koreanFont;
        }
        else if (isCurrent)
        {
            nRect.offsetMin = new Vector2(0f, 16f);
            nRect.offsetMax = new Vector2(0f, -4f);
            nText.fontSize = 42f;
            nText.color = new Color(1.0f, 0.95f, 0.80f);

            bdText.text = "도 전";
            bdText.fontSize = 14f;
            bdText.characterSpacing = 2f;
            bdText.color = new Color(1.0f, 0.70f, 0.36f);
            if (koreanFont != null) bdText.font = koreanFont;

            // 활성 스테이지 부드러운 펄스 연출
            rect.DOScale(1.04f, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
        }
        else
        {
            nRect.offsetMin = new Vector2(0f, 14f);
            nRect.offsetMax = new Vector2(0f, -4f);
            nText.fontSize = 28f;
            nText.color = new Color(0.42f, 0.40f, 0.36f, 0.9f);

            bdText.text = "LOCKED";
            bdText.fontSize = 10f;
            bdText.characterSpacing = 1f;
            bdText.color = new Color(0.42f, 0.40f, 0.36f, 0.85f);
            if (headerFont != null) bdText.font = headerFont;
        }

        // 버튼 상호작용 (안정적인 HDungeonUIButton 처리)
        btn.interactable = isUnlocked;
        if (isUnlocked)
        {
            var dungeonBtn = btnObj.AddComponent<HDungeonUIButton>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                PlayButtonClickSound();
                dungeonBtn.AnimateClick(() => StartStage(stageNum));
            });
        }

        return btnObj;
    }

    private string BuildProgressLabel(int clearedCount, float percent)
    {
        return $"던전 제패 진행도: {clearedCount} / {totalStages} ({percent:F0}%)   <color=#FBBF24>★</color> {HStageRecordStore.GetTotalStars()} / {totalStages * HStageRecordStore.MaxStars}";
    }

    private void CreateCleanFooterControls(Transform parent, int unlockedStage)
    {
        // 1. 뒤로가기 버튼
        var backBtnObj = new GameObject("Btn_BackToTitle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        backBtnObj.transform.SetParent(parent, false);
        var bRect = backBtnObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.15f, 0.08f);
        bRect.anchorMax = new Vector2(0.15f, 0.08f);
        bRect.pivot = new Vector2(0f, 0.5f);
        bRect.sizeDelta = new Vector2(210f, 52f);

        var bImg = backBtnObj.GetComponent<Image>();
        if (btnBackSprite != null)
        {
            bImg.sprite = btnBackSprite;
            bImg.color = Color.white;
            bImg.type = Image.Type.Sliced;
        }
        else
        {
            bImg.color = new Color(0.11f, 0.12f, 0.16f, 1f);
        }

        var dungeonBtn = backBtnObj.GetComponent<HDungeonUIButton>();
        var bBtn = backBtnObj.GetComponent<Button>();
        bBtn.transition = Selectable.Transition.None;
        bBtn.onClick.AddListener(() =>
        {
            PlayButtonClickSound();
            dungeonBtn.AnimateClick(() => ShowTitle());
        });

        var bTextObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        bTextObj.transform.SetParent(backBtnObj.transform, false);
        var btRect = bTextObj.GetComponent<RectTransform>();
        btRect.anchorMin = Vector2.zero;
        btRect.anchorMax = Vector2.one;
        btRect.offsetMin = Vector2.zero;
        btRect.offsetMax = Vector2.zero;
        var bt = bTextObj.GetComponent<TextMeshProUGUI>();
        bt.raycastTarget = false;
        bt.text = "<b><color=#D9A440>←</color>  타이틀로</b>";
        bt.fontSize = 20f;
        bt.fontStyle = FontStyles.Bold;
        bt.characterSpacing = 1f;
        bt.alignment = TextAlignmentOptions.Center;
        bt.color = new Color(0.98f, 0.90f, 0.70f, 1f);
        if (koreanFont != null) bt.font = koreanFont;

        // 2. 전체 클리어 진행도 바
        var progressContainer = new GameObject("ProgressContainer", typeof(RectTransform));
        progressContainer.transform.SetParent(parent, false);
        var pRect = progressContainer.GetComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.85f, 0.08f);
        pRect.anchorMax = new Vector2(0.85f, 0.08f);
        pRect.pivot = new Vector2(1f, 0.5f);
        pRect.sizeDelta = new Vector2(560f, 50f);

        int clearedCount = Mathf.Clamp(unlockedStage - 1, 0, totalStages);
        float percent = (clearedCount / (float)totalStages) * 100f;

        var pTextObj = new GameObject("Text_Progress", typeof(RectTransform), typeof(TextMeshProUGUI));
        pTextObj.transform.SetParent(progressContainer.transform, false);
        var ptRect = pTextObj.GetComponent<RectTransform>();
        ptRect.anchorMin = new Vector2(0f, 0.5f);
        ptRect.anchorMax = new Vector2(1f, 1f);
        ptRect.offsetMin = Vector2.zero;
        ptRect.offsetMax = Vector2.zero;
        _progressText = pTextObj.GetComponent<TextMeshProUGUI>();
        _progressText.text = BuildProgressLabel(clearedCount, percent);
        _progressText.fontSize = 15f;
        _progressText.fontStyle = FontStyles.Bold;
        _progressText.alignment = TextAlignmentOptions.Right;
        _progressText.color = new Color(0.96f, 0.84f, 0.44f);
        if (koreanFont != null) _progressText.font = koreanFont;

        // 프로그레스 바 배경
        var barBg = new GameObject("BarBG", typeof(RectTransform), typeof(Image));
        barBg.transform.SetParent(progressContainer.transform, false);
        var bbRect = barBg.GetComponent<RectTransform>();
        bbRect.anchorMin = new Vector2(0f, 0f);
        bbRect.anchorMax = new Vector2(1f, 0.38f);
        bbRect.offsetMin = Vector2.zero;
        bbRect.offsetMax = Vector2.zero;
        var bbImg = barBg.GetComponent<Image>();
        bbImg.color = new Color(0.10f, 0.08f, 0.063f, 1f);

        // 프로그레스 바 채우기
        var barFill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
        barFill.transform.SetParent(barBg.transform, false);
        var bfRect = barFill.GetComponent<RectTransform>();
        bfRect.anchorMin = Vector2.zero;
        bfRect.anchorMax = new Vector2(clearedCount / (float)totalStages, 1f);
        bfRect.offsetMin = Vector2.zero;
        bfRect.offsetMax = Vector2.zero;
        _progressBarFill = barFill.GetComponent<Image>();
        _progressBarFill.color = new Color(1.0f, 0.60f, 0.24f, 1f);
    }

    public void ShowTitle()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null && bgTitleSprite != null)
        {
            _fullscreenBgImage.sprite = bgTitleSprite;
        }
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
        if (rankingPanel != null) rankingPanel.SetActive(false);
    }

    public void ShowStageSelect()
    {
        if (titlePanel == null || stageSelectPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null && bgStagesSprite != null)
        {
            _fullscreenBgImage.sprite = bgStagesSprite;
        }
        RefreshStageSelectButtons();
        ResetAllButtons(stageSelectPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(true);
    }

    public void ShowRanking()
    {
        if (titlePanel == null || stageSelectPanel == null || rankingPanel == null) BuildDungeonUI();
        if (_fullscreenBgImage != null && bgStagesSprite != null)
        {
            _fullscreenBgImage.sprite = bgStagesSprite;
        }
        ResetAllButtons(rankingPanel);
        if (titlePanel != null) titlePanel.SetActive(false);
        if (stageSelectPanel != null) stageSelectPanel.SetActive(false);
        rankingPanel.SetActive(true);
        _rankingPanelView.Open();
    }

    private void ResetAllButtons(GameObject panel)
    {
        if (panel == null) return;
        var dButtons = panel.GetComponentsInChildren<HDungeonUIButton>(true);
        foreach (var b in dButtons)
        {
            if (b != null) b.ResetToRestState();
        }
    }

    public void RefreshStageSelectButtons()
    {
        if (stageSelectPanel == null) return;
        var grid = stageSelectPanel.transform.Find("GridPanel/StageGrid_4x8");
        if (grid != null)
        {
            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                var childGo = grid.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(childGo);
                else DestroyImmediate(childGo);
            }

            int unlockedStage = PlayerPrefs.GetInt("UnlockedStage", 1);
            _stageButtons.Clear();
            for (int i = 1; i <= totalStages; i++)
            {
                int stageNum = i;
                var slotObj = CreateCleanStageSlotButton(grid, stageNum, unlockedStage);
                _stageButtons.Add(slotObj.GetComponent<Button>());
            }

            // 푸터 진행도 갱신
            int clearedCount = Mathf.Clamp(unlockedStage - 1, 0, totalStages);
            float percent = (clearedCount / (float)totalStages) * 100f;
            if (_progressText != null)
            {
                _progressText.text = BuildProgressLabel(clearedCount, percent);
            }
            if (_progressBarFill != null)
            {
                var rect = _progressBarFill.rectTransform;
                rect.anchorMax = new Vector2(clearedCount / (float)totalStages, 1f);
            }
        }
    }

    public void StartStage(int stageNumber)
    {
        PlayerPrefs.SetInt("SelectedStage", stageNumber);
        PlayerPrefs.Save();

        // 로딩 화면과 함께 4_GameScene으로 전환
        HSceneLoadingOverlay.LoadScene("4_GameScene");
    }

    private void PlayButtonClickSound()
    {
        HSoundMng.PlayButtonClick();
    }
}
