using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 인게임 상단 스테이지 진행도 게이지, 클리어 타임, 추락 횟수를
/// 고대비 다크 판타지 프레임과 큼직한 타이포그래피로 선명하게 표시하는 HUD 컴포넌트입니다.
/// </summary>
public class HStageStatusHUD : MonoBehaviour
{
    public static HStageStatusHUD I { get; private set; }

    [Header("[텍스트 참조 (미지정 시 자동 생성)]")]
    public TMP_FontAsset fontAsset;
    public TextMeshProUGUI stageTitleText;
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI deathCountText;

    private TMP_FontAsset _koreanFont;
    private float _elapsedTime = 0f;
    private int _deathCount = 0;
    private bool _isInitialized = false;
    private string _currentStageName = "1층";
    private string _currentStageSubtitle = "";

    private GameObject _centerBannerRoot;
    private CanvasGroup _centerBannerGroup;
    private TextMeshProUGUI _centerBannerTitle;
    private TextMeshProUGUI _centerBannerSub;
    private Coroutine _bannerRoutine;

    private Image _progressBarFill;
    private TextMeshProUGUI _progressPercentText;
    private int _collectedCrystals = 0;
    private int _totalCrystals = 3;
    private float _stageStartZ = 0f;
    private float _stageGoalZ = 50f;
    private float _lastProgressWidth = -1f;
    private int _lastProgressPct = -1;
    private int _lastStatsMinutes = -1;
    private int _lastStatsSeconds = -1;
    private int _lastStatsDeaths = -1;
    private bool _isQuestStaticDirty = true;
    private int _lastQuestDeaths = -1;
    private int _lastQuestMaxDeaths = -1;
    private int _lastQuestRemainSeconds = int.MinValue;
    private bool _lastQuestHasTimeGoal;
    private int _lastQuestHeaderState = -1;

    // --- 스테이지 퀘스트(별 3개 목표) ---
    private int _questStageNumber;
    private float _questParTime;
    private int _questMaxDeaths = HStageRecordStore.MaxDeathsForStar;
    private bool _questActive;
    private GameObject _questPanel;
    private readonly TextMeshProUGUI[] _questLabels = new TextMeshProUGUI[3];
    private readonly TextMeshProUGUI[] _questStates = new TextMeshProUGUI[3];
    private TextMeshProUGUI _questHeaderText;
    private TextMeshProUGUI _questArrow;
    private TextMeshProUGUI _questRecordText;
    private RectTransform _questBodyRect;
    private CanvasGroup _questBodyGroup;
    private bool _questExpanded;
    private bool _questUserToggled;
    private Coroutine _questAutoRoutine;

    public float ElapsedTime => _elapsedTime;
    public int DeathCount => _deathCount;

    private void Awake()
    {
        I = this;
        EnsureKoreanFont();
    }

    private void Start()
    {
        EnsureKoreanFont();

        if (FindFirstObjectByType<HRenewStageHUD>() != null)
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                var oldStatus = canvas.transform.Find("StageStatusBar");
                if (oldStatus != null) Destroy(oldStatus.gameObject);
                var oldBadge = canvas.transform.Find("UIRoot/SafeAreaPanel/StageTitleBadge") ?? canvas.transform.Find("StageTitleBadge");
                if (oldBadge != null) Destroy(oldBadge.gameObject);
                var oldStats = canvas.transform.Find("UIRoot/SafeAreaPanel/StageStatsPanel") ?? canvas.transform.Find("StageStatsPanel");
                if (oldStats != null) Destroy(oldStats.gameObject);
                var oldToast = canvas.transform.Find("UIRoot/SafeAreaPanel/FeedbackToastBanner") ?? canvas.transform.Find("FeedbackToastBanner");
                if (oldToast != null) Destroy(oldToast.gameObject);
            }
        }
        else
        {
            CreateStageBadge();
            CreateStatsPanel();
            CreateQuestPanel();
            CreateCenterBannerUI();
        }

        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawn;
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawn;

        _isInitialized = true;
        RefreshCourseBounds();
        UpdateProgressDisplay();
        UpdateStatsDisplay();
    }

    private void Update()
    {
        if (!_isInitialized) return;

        if (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))
            return;

        if (HTutorialVideoGuide.IsTutorialActive
            || HStage1InteractiveTutorial.IsTimerPaused
            || HRenewSettingsModal.IsOpen
            || HDungeonSettingsModal.IsOpen
            || HDungeonStoryIntroCutscene.IsPlaying)
            return;

        _elapsedTime += Time.deltaTime;
        UpdateProgressDisplay();
        UpdateStatsDisplay();
    }

    private void EnsureKoreanFont()
    {
        if (_koreanFont == null || _koreanFont.name.Contains("Maplestory"))
        {
            _koreanFont = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (_koreanFont == null)
                _koreanFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
        }
    }

    /// <summary>
    /// HUD를 붙일 UIRoot 레이어. 배지/시간·추락/퀘스트는 항상 떠 있는 고정 UI(FixedField),
    /// 층 이름 안내 배너는 단순 팝업(FrontField). UIRoot가 없는 씬이면 SafeAreaPanel/Canvas로 대체합니다.
    /// </summary>
    private Transform GetSafeUIParent(E_UIField field = E_UIField.Fixed)
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return transform;
        var safeArea = canvas.transform.Find("UIRoot/SafeAreaPanel") ?? canvas.transform.Find("SafeAreaPanel");
        if (safeArea != null)
        {
            var saComp = safeArea.GetComponent<Crystal.SafeArea>();
            if (saComp == null) saComp = safeArea.gameObject.AddComponent<Crystal.SafeArea>();
            saComp.enabled = true;
            var layer = UIMng.GetField(field);
            return layer != null ? layer : safeArea;
        }
        return canvas.transform;
    }

    private void StyleHighContrastHudBox(GameObject obj, Image bg)
    {
        var stoneSprite = Resources.Load<Sprite>("UI/panel_dungeon_stone");
        if (stoneSprite != null)
        {
            bg.sprite = stoneSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }
        else
        {
            bg.color = new Color(0.07f, 0.06f, 0.05f, 0.95f);
            var outline = obj.GetComponent<Outline>() ?? obj.AddComponent<Outline>();
            outline.effectColor = new Color(0.92f, 0.70f, 0.28f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);
        }
        bg.raycastTarget = false;

        var shadow = obj.GetComponent<Shadow>() ?? obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(0f, -3f);
    }

    private void CreateStageBadge()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageTitleBadge");
        if (existing != null)
        {
            // 씬에 배치된 프리팹(HUD_StageTitleBadge)이 있으면 그대로 연결해서 사용
            if (BindStageBadge(existing)) return;
            Destroy(existing.gameObject);
        }

        GameObject badgeObj = new GameObject("StageTitleBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(parent, false);

        var rect = badgeObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -20f);
        rect.sizeDelta = new Vector2(420f, 82f);

        var bg = badgeObj.GetComponent<Image>();
        StyleHighContrastHudBox(badgeObj, bg);

        GameObject textObj = new GameObject("TitleText", typeof(RectTransform));
        textObj.transform.SetParent(badgeObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.36f);
        textRect.anchorMax = new Vector2(0.80f, 0.96f);
        textRect.offsetMin = new Vector2(18f, 0f);
        textRect.offsetMax = new Vector2(-8f, 0f);

        stageTitleText = textObj.AddComponent<TextMeshProUGUI>();
        stageTitleText.alignment = TextAlignmentOptions.MidlineLeft;
        stageTitleText.fontSize = 24f;
        stageTitleText.color = new Color(1.0f, 0.95f, 0.80f);
        stageTitleText.enableWordWrapping = false;
        stageTitleText.overflowMode = TextOverflowModes.Ellipsis;
        stageTitleText.raycastTarget = false;
        if (_koreanFont != null) stageTitleText.font = _koreanFont;

        // 우측 진행도 퍼센트 라벨
        GameObject pctObj = new GameObject("ProgressPercentText", typeof(RectTransform));
        pctObj.transform.SetParent(badgeObj.transform, false);
        var pctRect = pctObj.GetComponent<RectTransform>();
        pctRect.anchorMin = new Vector2(0.76f, 0.36f);
        pctRect.anchorMax = new Vector2(1f, 0.96f);
        pctRect.offsetMin = Vector2.zero;
        pctRect.offsetMax = new Vector2(-16f, 0f);

        _progressPercentText = pctObj.AddComponent<TextMeshProUGUI>();
        _progressPercentText.alignment = TextAlignmentOptions.MidlineRight;
        _progressPercentText.fontSize = 19f;
        _progressPercentText.color = new Color(0.99f, 0.86f, 0.35f);
        _progressPercentText.text = "<b>0%</b>";
        _progressPercentText.raycastTarget = false;
        if (_koreanFont != null) _progressPercentText.font = _koreanFont;

        // 하단 고시인성 코스 진행도 바 (두께 12px + 골드 테두리)
        GameObject progBgObj = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image), typeof(Outline));
        progBgObj.transform.SetParent(badgeObj.transform, false);
        var progBgRect = progBgObj.GetComponent<RectTransform>();
        progBgRect.anchorMin = new Vector2(0f, 0f);
        progBgRect.anchorMax = new Vector2(1f, 0f);
        progBgRect.pivot = new Vector2(0.5f, 0f);
        progBgRect.offsetMin = new Vector2(18f, 12f);
        progBgRect.offsetMax = new Vector2(-16f, 24f);
        var progBgImg = progBgObj.GetComponent<Image>();
        progBgImg.color = new Color(0.03f, 0.02f, 0.02f, 0.98f);
        progBgImg.raycastTarget = false;

        var progOut = progBgObj.GetComponent<Outline>();
        progOut.effectColor = new Color(0.65f, 0.48f, 0.24f, 0.85f);
        progOut.effectDistance = new Vector2(1.2f, -1.2f);

        GameObject progFillObj = new GameObject("ProgressBarFill", typeof(RectTransform), typeof(Image));
        progFillObj.transform.SetParent(progBgObj.transform, false);
        var progFillRect = progFillObj.GetComponent<RectTransform>();
        progFillRect.anchorMin = new Vector2(0f, 0f);
        progFillRect.anchorMax = new Vector2(0f, 1f);
        progFillRect.pivot = new Vector2(0f, 0.5f);
        progFillRect.anchoredPosition = Vector2.zero;
        progFillRect.sizeDelta = new Vector2(0f, 0f);
        _progressBarFill = progFillObj.GetComponent<Image>();
        _progressBarFill.color = new Color(0.98f, 0.72f, 0.18f, 1f);
        _progressBarFill.raycastTarget = false;

        RefreshBadgeTitleText();
    }

    private void CreateStatsPanel()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageStatsPanel");
        if (existing != null)
        {
            if (BindStatsPanel(existing)) return;
            Destroy(existing.gameObject);
        }

        GameObject panelObj = new GameObject("StageStatsPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(parent, false);

        var rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-220f, -20f);
        rect.sizeDelta = new Vector2(330f, 74f);

        var bg = panelObj.GetComponent<Image>();
        StyleHighContrastHudBox(panelObj, bg);

        GameObject textObj = new GameObject("StatsText", typeof(RectTransform));
        textObj.transform.SetParent(panelObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(14f, 0f);
        textRect.offsetMax = new Vector2(-14f, 0f);

        timerText = textObj.AddComponent<TextMeshProUGUI>();
        timerText.alignment = TextAlignmentOptions.Center;
        timerText.fontSize = 22.5f;
        timerText.color = new Color(1.0f, 0.96f, 0.85f);
        timerText.enableWordWrapping = false;
        timerText.raycastTarget = false;
        if (_koreanFont != null) timerText.font = _koreanFont;
    }

    private void CreateCenterBannerUI()
    {
        Transform parent = GetSafeUIParent(E_UIField.Front);
        var existing = parent.Find("StageCenterBanner");
        if (existing != null)
        {
            if (BindCenterBanner(existing)) return;
            Destroy(existing.gameObject);
        }

        _centerBannerRoot = new GameObject("StageCenterBanner", typeof(RectTransform), typeof(CanvasGroup));
        _centerBannerRoot.transform.SetParent(parent, false);

        var rootRect = _centerBannerRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.72f);
        rootRect.anchorMax = new Vector2(0.5f, 0.72f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = new Vector2(680f, 132f);

        _centerBannerGroup = _centerBannerRoot.GetComponent<CanvasGroup>();
        _centerBannerGroup.alpha = 0f;
        _centerBannerGroup.blocksRaycasts = false;
        _centerBannerGroup.interactable = false;

        GameObject boxObj = new GameObject("BannerBox", typeof(RectTransform), typeof(Image));
        boxObj.transform.SetParent(_centerBannerRoot.transform, false);
        var boxRect = boxObj.GetComponent<RectTransform>();
        boxRect.anchorMin = Vector2.zero;
        boxRect.anchorMax = Vector2.one;
        boxRect.offsetMin = Vector2.zero;
        boxRect.offsetMax = Vector2.zero;

        var boxImg = boxObj.GetComponent<Image>();
        StyleHighContrastHudBox(boxObj, boxImg);

        GameObject titleObj = new GameObject("BannerTitle", typeof(RectTransform));
        titleObj.transform.SetParent(boxObj.transform, false);
        var titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.44f);
        titleRect.anchorMax = new Vector2(1f, 0.94f);
        titleRect.offsetMin = new Vector2(24f, 0f);
        titleRect.offsetMax = new Vector2(-24f, 0f);

        _centerBannerTitle = titleObj.AddComponent<TextMeshProUGUI>();
        _centerBannerTitle.alignment = TextAlignmentOptions.Center;
        _centerBannerTitle.fontSize = 35f;
        _centerBannerTitle.color = new Color(1.0f, 0.94f, 0.72f);
        _centerBannerTitle.raycastTarget = false;
        if (_koreanFont != null) _centerBannerTitle.font = _koreanFont;

        GameObject subObj = new GameObject("BannerSub", typeof(RectTransform));
        subObj.transform.SetParent(boxObj.transform, false);
        var subRect = subObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.08f);
        subRect.anchorMax = new Vector2(1f, 0.44f);
        subRect.offsetMin = new Vector2(24f, 0f);
        subRect.offsetMax = new Vector2(-24f, 0f);

        _centerBannerSub = subObj.AddComponent<TextMeshProUGUI>();
        _centerBannerSub.alignment = TextAlignmentOptions.Center;
        _centerBannerSub.fontSize = 20f;
        _centerBannerSub.color = new Color(0.96f, 0.90f, 0.78f);
        _centerBannerSub.raycastTarget = false;
        if (_koreanFont != null) _centerBannerSub.font = _koreanFont;

        _centerBannerRoot.SetActive(false);
    }

    public void SetStageName(string stageName, string subtitle = "", bool showBanner = true)
    {
        EnsureKoreanFont();
        _currentStageName = stageName;
        _currentStageSubtitle = subtitle;
        RefreshCourseBounds();

        // [리뉴얼 HUD] 배지는 PF_R_StageHUD가 표시
        // if (stageTitleText == null)
        //     CreateStageBadge();

        RefreshBadgeTitleText();

        // [리뉴얼 HUD] 스테이지 시작 배너는 PF_R_StageBanner(HRenewStageBanner)가 표시
        // if (showBanner)
        // {
        //     ShowStageIntroBanner(stageName, subtitle);
        // }
    }

    private void RefreshBadgeTitleText()
    {
        if (stageTitleText == null) return;
        if (_koreanFont != null) stageTitleText.font = _koreanFont;

        // 맵 이름 옆의 영어 및 부가 텍스트를 제거하고 맵 이름만 깔끔하게 표시
        stageTitleText.text = $"<b><color=#FDE047>{_currentStageName}</color></b>";
    }

    public void RefreshCourseBounds()
    {
        var player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindObjectOfType<HPlatformerPlayer>();
        if (player == null) return;

        _stageStartZ = player.spawnPosition.z;
        float bestGoalZ = _stageStartZ + 48f;
        float bestDx = float.MaxValue;
        float bestSqrDist = float.MaxValue;

        int preferredCourseNumber = GameScene.I != null
            ? ((Mathf.Max(1, GameScene.I.LocalStageNumber) - 1) % 6) + 1
            : -1;
        bool matchedCourseHierarchy = false;

        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < goals.Length; i++)
        {
            if (goals[i] == null) continue;
            bool inPreferredCourse = IsGoalInCourse(goals[i].transform, preferredCourseNumber);
            if (matchedCourseHierarchy && !inPreferredCourse) continue;

            float dx = Mathf.Abs(goals[i].transform.position.x - player.spawnPosition.x);
            float sqrDist = (goals[i].transform.position - player.spawnPosition).sqrMagnitude;
            if ((inPreferredCourse && !matchedCourseHierarchy) ||
                dx < bestDx - 0.5f ||
                (Mathf.Abs(dx - bestDx) <= 0.5f && sqrDist < bestSqrDist))
            {
                if (inPreferredCourse) matchedCourseHierarchy = true;
                bestDx = dx;
                bestSqrDist = sqrDist;
                bestGoalZ = goals[i].transform.position.z;
            }
        }
        _stageGoalZ = Mathf.Max(_stageStartZ + 15f, bestGoalZ);
    }

    private static bool IsGoalInCourse(Transform target, int courseNumber)
    {
        if (target == null || courseNumber < 1) return false;
        string expectedStageGroup = $"[Stage_{courseNumber}_Platforms]";
        Transform current = target;
        while (current != null)
        {
            if (string.Equals(current.name, expectedStageGroup, System.StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (courseNumber == 1 &&
                (string.Equals(current.name, "Environment", System.StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(current.name, "[CustomPuzzlePlatforms]", System.StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            current = current.parent;
        }
        return false;
    }

    private void UpdateProgressDisplay()
    {
        if (_progressBarFill == null && _progressPercentText == null) return;

        var player = HPlatformerPlayer.I;
        if (player == null) return;

        float totalDist = Mathf.Max(10f, _stageGoalZ - _stageStartZ);
        float progress = Mathf.Clamp01((player.transform.position.z - _stageStartZ) / totalDist);

        if (_progressBarFill != null && _progressBarFill.transform.parent is RectTransform bgRect)
        {
            float fullWidth = bgRect.rect.width > 10f ? bgRect.rect.width : 380f;
            float fillWidth = fullWidth * progress;
            if (Mathf.Abs(fillWidth - _lastProgressWidth) > 0.05f)
            {
                _lastProgressWidth = fillWidth;
                _progressBarFill.rectTransform.sizeDelta = new Vector2(fillWidth, 0f);
                _progressBarFill.color = Color.Lerp(new Color(0.96f, 0.56f, 0.14f, 1f), new Color(1.0f, 0.86f, 0.28f, 1f), progress);
            }
        }

        if (_progressPercentText != null)
        {
            int pct = Mathf.RoundToInt(progress * 100f);
            if (pct != _lastProgressPct)
            {
                _lastProgressPct = pct;
                _progressPercentText.text = $"<b>{pct}%</b>";
            }
        }
    }

    public void UpdateCrystalDisplay(int collected, int total)
    {
        _collectedCrystals = collected;
        _totalCrystals = Mathf.Max(1, total);
        UpdateStatsDisplay();
    }

    public void ShowFeedbackToast(string message, Color accentColor)
    {
    }

    public void ShowStageIntroBanner(string title, string subtitle)
    {
        if (_centerBannerRoot == null)
            CreateCenterBannerUI();

        if (_centerBannerRoot == null) return;

        if (_bannerRoutine != null)
            StopCoroutine(_bannerRoutine);

        _bannerRoutine = StartCoroutine(BannerPresentationRoutine(title, subtitle));
    }

    private IEnumerator BannerPresentationRoutine(string title, string subtitle)
    {
        _centerBannerRoot.SetActive(true);
        if (_koreanFont != null)
        {
            if (_centerBannerTitle != null) _centerBannerTitle.font = _koreanFont;
            if (_centerBannerSub != null) _centerBannerSub.font = _koreanFont;
        }

        if (_centerBannerTitle != null)
            _centerBannerTitle.text = $"<b>{title}</b>";

        if (_centerBannerSub != null)
        {
            // 영어가 포함되지 않은 깔끔한 한글 가이드 안내문만 표시
            string cleanSub = !string.IsNullOrEmpty(subtitle) && !System.Text.RegularExpressions.Regex.IsMatch(subtitle, @"[a-zA-Z]")
                ? subtitle
                : "특성 카드를 발판에 부여하여 골 지점에 도달하세요!";
            _centerBannerSub.text = cleanSub;
        }

        var rect = _centerBannerRoot.GetComponent<RectTransform>();
        _centerBannerGroup.DOKill();
        rect.DOKill();

        _centerBannerGroup.alpha = 0f;
        rect.localScale = new Vector3(0.92f, 0.92f, 1f);

        _centerBannerGroup.DOFade(1f, 0.25f).SetEase(Ease.OutQuad);
        rect.DOScale(1f, 0.28f).SetEase(Ease.OutBack);

        yield return new WaitForSeconds(1.8f);

        _centerBannerGroup.DOFade(0f, 0.35f).SetEase(Ease.InQuad);
        yield return new WaitForSeconds(0.35f);

        _centerBannerRoot.SetActive(false);
    }

    public void ResetStats()
    {
        _elapsedTime = 0f;
        _deathCount = 0;
        _lastProgressWidth = -1f;
        _lastProgressPct = -1;
        _lastStatsMinutes = -1;
        _lastStatsSeconds = -1;
        _lastStatsDeaths = -1;
        _lastQuestDeaths = -1;
        _lastQuestRemainSeconds = int.MinValue;
        _lastQuestHeaderState = -1;
        RefreshCourseBounds();
        UpdateProgressDisplay();
        UpdateStatsDisplay();
    }

    private void HandlePlayerRespawn()
    {
        _deathCount++;
        UpdateStatsDisplay();
    }

    private void UpdateStatsDisplay()
    {
        if (timerText != null)
        {
            int minutes = Mathf.FloorToInt(_elapsedTime / 60f);
            int seconds = Mathf.FloorToInt(_elapsedTime % 60f);
            if (minutes != _lastStatsMinutes || seconds != _lastStatsSeconds || _deathCount != _lastStatsDeaths)
            {
                EnsureKoreanFont();
                _lastStatsMinutes = minutes;
                _lastStatsSeconds = seconds;
                _lastStatsDeaths = _deathCount;
                if (_koreanFont != null && timerText.font != _koreanFont) timerText.font = _koreanFont;
                timerText.text = $"<b><color=#FDE68A>시간</color> <color=#FFFFFF>{minutes:00}:{seconds:00}</color>   <color=#786854>|</color>   <color=#FDE68A>추락</color> <color=#FCA5A5>{_deathCount}회</color></b>";
            }
        }

        UpdateQuestTracker();
    }

    // =========================================================================
    // 스테이지 퀘스트 (별 3개 목표) — 우측 끝 접이식 패널 (FixedField)
    //  헤더(퀘스트 + 아직 지킬 수 있는 별 요약 + ▼)를 누르면 목표가 아래로 펼쳐지고, 다시 누르면 접힙니다.
    //  스테이지 시작 시 층 이름 배너가 끝나면 자동으로 펼쳐 목표를 보여준 뒤 몇 초 후 접습니다.
    // =========================================================================

    private const float QuestPanelWidth = 340f;
    private const float QuestHeaderHeight = 56f;
    private const float QuestBodyHeight = 158f;
    private const float QuestBodyGap = 6f;
    private const float QuestAutoPeekDelay = 2.3f;
    private const float QuestAutoCollapseDelay = 4.5f;

    /// <summary>
    /// 이번 스테이지의 별 목표를 설정합니다. ★1 클리어, ★2 추락 maxDeaths회 이하, ★3 parTime 이내 클리어.
    /// showBriefing 이면 스테이지 배너 뒤에 퀘스트 패널을 잠깐 펼쳐 보여줍니다.
    /// </summary>
    public void SetQuestGoals(int stageNumber, float parTime, int maxDeaths, bool showBriefing = true)
    {
        _questStageNumber = stageNumber;
        _questParTime = parTime;
        _questMaxDeaths = Mathf.Max(0, maxDeaths);
        _questActive = true;
        _isQuestStaticDirty = true;
        _lastQuestDeaths = -1;
        _lastQuestMaxDeaths = -1;
        _lastQuestRemainSeconds = int.MinValue;
        _lastQuestHeaderState = -1;

        if (FindFirstObjectByType<HRenewStageHUD>() == null && _questPanel == null)
            CreateQuestPanel();
        if (_questPanel != null) _questPanel.SetActive(true);
        RefreshQuestRecordLine();
        UpdateQuestTracker();
        SetQuestExpanded(false, false);

        if (_questAutoRoutine != null) StopCoroutine(_questAutoRoutine);
        _questAutoRoutine = showBriefing ? StartCoroutine(QuestAutoPeekRoutine()) : null;
    }

    /// <summary>퀘스트 헤더를 눌렀을 때: 펼침/접힘 전환.</summary>
    public void ToggleQuestPanel()
    {
        _questUserToggled = true;
        HSoundMng.PlayButtonClick();
        SetQuestExpanded(!_questExpanded, true);
    }

    private IEnumerator QuestAutoPeekRoutine()
    {
        _questUserToggled = false;
        yield return new WaitForSeconds(QuestAutoPeekDelay);
        if (!_questUserToggled) SetQuestExpanded(true, true);
        yield return new WaitForSeconds(QuestAutoCollapseDelay);
        if (!_questUserToggled) SetQuestExpanded(false, true);
        _questAutoRoutine = null;
    }

    private void SetQuestExpanded(bool isExpanded, bool animate)
    {
        _questExpanded = isExpanded;
        if (_questBodyRect == null || _questBodyGroup == null) return;

        float targetHeight = isExpanded ? QuestBodyHeight : 0f;
        float targetAlpha = isExpanded ? 1f : 0f;
        float targetRot = isExpanded ? 180f : 0f;

        _questBodyRect.DOKill();
        _questBodyGroup.DOKill();
        if (_questArrow != null) _questArrow.rectTransform.DOKill();
        _questBodyGroup.blocksRaycasts = false;

        if (!animate)
        {
            _questBodyRect.sizeDelta = new Vector2(_questBodyRect.sizeDelta.x, targetHeight);
            _questBodyGroup.alpha = targetAlpha;
            if (_questArrow != null) _questArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, targetRot);
            return;
        }

        // 펼칠 때는 살짝 튕기듯(OutBack), 접을 때는 빠르게 말려 올라가듯(InCubic)
        _questBodyRect.DOSizeDelta(new Vector2(_questBodyRect.sizeDelta.x, targetHeight), isExpanded ? 0.34f : 0.24f)
            .SetEase(isExpanded ? Ease.OutBack : Ease.InCubic);
        _questBodyGroup.DOFade(targetAlpha, isExpanded ? 0.22f : 0.18f).SetDelay(isExpanded ? 0.04f : 0f);
        if (_questArrow != null)
            _questArrow.rectTransform.DOLocalRotate(new Vector3(0f, 0f, targetRot), 0.25f).SetEase(Ease.OutQuad);
        if (_questPanel != null)
        {
            _questPanel.transform.DOKill(true);
            _questPanel.transform.DOPunchScale(new Vector3(0.03f, 0.03f, 0f), 0.22f, 6, 0.5f);
        }
    }

    private string GoalTimeLabel() => $"{FormatTime(_questParTime)} 안에 클리어";
    private string GoalDeathLabel() => _questMaxDeaths == 0 ? "한 번도 떨어지지 않기" : $"추락 {_questMaxDeaths}회 이하";

    private static string FormatTime(float seconds)
    {
        seconds = Mathf.Max(0f, seconds);
        int m = Mathf.FloorToInt(seconds / 60f);
        int s = Mathf.FloorToInt(seconds % 60f);
        return $"{m}:{s:00}";
    }

    private TextMeshProUGUI CreateQuestText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, TextAlignmentOptions align, float size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = anchorMin;
        r.anchorMax = anchorMax;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = align;
        t.fontSize = size;
        t.color = new Color(1.0f, 0.96f, 0.85f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        if (_koreanFont != null) t.font = _koreanFont;
        return t;
    }

    private void CreateQuestPanel()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageQuestPanel");
        if (existing != null)
        {
            if (BindQuestPanel(existing)) return;
            Destroy(existing.gameObject);
        }

        // 루트: 화면 우측 끝(톱니바퀴 버튼 바로 아래)에 붙는 헤더 크기의 앵커
        _questPanel = new GameObject("StageQuestPanel", typeof(RectTransform));
        _questPanel.transform.SetParent(parent, false);
        var rect = _questPanel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -106f);
        rect.sizeDelta = new Vector2(QuestPanelWidth, QuestHeaderHeight);

        // 헤더 버튼 (누르면 펼침/접힘)
        var header = new GameObject("QuestHeader", typeof(RectTransform), typeof(Image), typeof(Button));
        header.transform.SetParent(_questPanel.transform, false);
        var hr = header.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0f, 1f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.pivot = new Vector2(0.5f, 1f);
        hr.anchoredPosition = Vector2.zero;
        hr.sizeDelta = new Vector2(0f, QuestHeaderHeight);
        var hImg = header.GetComponent<Image>();
        StyleHighContrastHudBox(header, hImg);
        hImg.raycastTarget = true;
        var hBtn = header.GetComponent<Button>();
        hBtn.transition = Selectable.Transition.None;
        var nav = hBtn.navigation;
        nav.mode = Navigation.Mode.None;
        hBtn.navigation = nav;
        hBtn.onClick.AddListener(ToggleQuestPanel);

        _questHeaderText = CreateQuestText(header.transform, "HeaderText", new Vector2(0f, 0f), new Vector2(0.84f, 1f), TextAlignmentOptions.MidlineLeft, 20f);
        _questHeaderText.rectTransform.offsetMin = new Vector2(18f, 0f);
        _questArrow = CreateQuestText(header.transform, "Arrow", new Vector2(0.84f, 0f), new Vector2(1f, 1f), TextAlignmentOptions.Center, 20f);
        _questArrow.text = "<color=#FDE68A>▼</color>";

        // 본문: 헤더 아래로 높이가 0 → QuestBodyHeight 로 늘어나며 펼쳐짐 (RectMask2D로 잘라서 아래로 드러나는 느낌)
        var body = new GameObject("QuestBody", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(CanvasGroup));
        body.transform.SetParent(_questPanel.transform, false);
        _questBodyRect = body.GetComponent<RectTransform>();
        _questBodyRect.anchorMin = new Vector2(0f, 1f);
        _questBodyRect.anchorMax = new Vector2(1f, 1f);
        _questBodyRect.pivot = new Vector2(0.5f, 1f);
        _questBodyRect.anchoredPosition = new Vector2(0f, -(QuestHeaderHeight + QuestBodyGap));
        _questBodyRect.sizeDelta = new Vector2(0f, 0f);
        StyleHighContrastHudBox(body, body.GetComponent<Image>());
        _questBodyGroup = body.GetComponent<CanvasGroup>();
        _questBodyGroup.alpha = 0f;
        _questBodyGroup.blocksRaycasts = false;
        _questBodyGroup.interactable = false;

        for (int i = 0; i < 3; i++)
        {
            var row = new GameObject($"QuestRow{i + 1}", typeof(RectTransform));
            row.transform.SetParent(body.transform, false);
            var rr = row.GetComponent<RectTransform>();
            rr.anchorMin = new Vector2(0f, 1f);
            rr.anchorMax = new Vector2(1f, 1f);
            rr.pivot = new Vector2(0.5f, 1f);
            rr.anchoredPosition = new Vector2(0f, -12f - i * 38f);
            rr.sizeDelta = new Vector2(-32f, 36f);
            _questLabels[i] = CreateQuestText(row.transform, "Label", new Vector2(0f, 0f), new Vector2(0.66f, 1f), TextAlignmentOptions.MidlineLeft, 18f);
            _questStates[i] = CreateQuestText(row.transform, "State", new Vector2(0.60f, 0f), new Vector2(1f, 1f), TextAlignmentOptions.MidlineRight, 18f);
        }

        var recordRow = new GameObject("QuestRecord", typeof(RectTransform));
        recordRow.transform.SetParent(body.transform, false);
        var rcr = recordRow.GetComponent<RectTransform>();
        rcr.anchorMin = new Vector2(0f, 1f);
        rcr.anchorMax = new Vector2(1f, 1f);
        rcr.pivot = new Vector2(0.5f, 1f);
        rcr.anchoredPosition = new Vector2(0f, -12f - 3 * 38f - 2f);
        rcr.sizeDelta = new Vector2(-32f, 26f);
        _questRecordText = CreateQuestText(recordRow.transform, "Text", Vector2.zero, Vector2.one, TextAlignmentOptions.MidlineRight, 15f);

        _questPanel.SetActive(_questActive);
        SetQuestExpanded(_questExpanded, false);
    }

    private void RefreshQuestRecordLine()
    {
        if (_questRecordText == null) return;
        var record = HStageRecordStore.Get(_questStageNumber);
        _questRecordText.text = record != null && record.clearCount > 0
            ? $"<color=#A8977E>최고 기록</color> {HStageRecordStore.ToRichText(record.starMask)}" +
              (record.bestTime > 0f ? $" <color=#A8977E>{FormatTime(record.bestTime)}</color>" : "")
            : "<color=#A8977E>첫 도전 — 별 3개를 노려보세요!</color>";
    }

    private void UpdateQuestTracker()
    {
        if (!_questActive || _questPanel == null || _questLabels[0] == null) return;

        const string Gold = "<color=#FBBF24>★</color>";
        const string Lost = "<color=#7F1D1D>☆</color>";
        const string Grey = "<color=#6B6256>☆</color>";

        // ★1 클리어 (고정 행)
        if (_isQuestStaticDirty)
        {
            _isQuestStaticDirty = false;
            _questLabels[0].text = $"{Gold} 골인 지점 도달";
            _questStates[0].text = "<color=#D6CBB8>진행 중</color>";
        }

        // ★2 추락 횟수 (값 변경 시에만 갱신)
        bool isDeathOk = _deathCount <= _questMaxDeaths;
        if (_deathCount != _lastQuestDeaths || _questMaxDeaths != _lastQuestMaxDeaths)
        {
            _lastQuestDeaths = _deathCount;
            _lastQuestMaxDeaths = _questMaxDeaths;
            _questLabels[1].text = $"{(isDeathOk ? Gold : Lost)} {GoalDeathLabel()}";
            _questStates[1].text = isDeathOk
                ? $"<b><color=#86EFAC>{_deathCount}/{_questMaxDeaths}</color></b>"
                : "<b><color=#F87171>실패</color></b>";
        }

        // ★3 기준 시간 (초 단위 변경 시에만 갱신)
        bool hasTimeGoal = _questParTime > 0f;
        int ceilRemain = hasTimeGoal ? Mathf.CeilToInt(_questParTime - _elapsedTime) : 0;
        bool isTimeOk = hasTimeGoal && ceilRemain >= 0;
        if (hasTimeGoal != _lastQuestHasTimeGoal || (hasTimeGoal && ceilRemain != _lastQuestRemainSeconds))
        {
            _lastQuestHasTimeGoal = hasTimeGoal;
            _lastQuestRemainSeconds = ceilRemain;
            if (hasTimeGoal)
            {
                _questLabels[2].text = $"{(isTimeOk ? Gold : Lost)} {GoalTimeLabel()}";
                string remainColor = ceilRemain > 10 ? "#86EFAC" : "#FCD34D";
                _questStates[2].text = isTimeOk
                    ? $"<b><color={remainColor}>남은 {FormatTime(ceilRemain)}</color></b>"
                    : "<b><color=#F87171>시간 초과</color></b>";
            }
            else
            {
                _questLabels[2].text = $"{Grey} 시간 목표 없음";
                _questStates[2].text = "";
            }
        }

        // 헤더: 아직 지킬 수 있는 별 개수를 한눈에 (상태 변경 시에만 갱신)
        if (_questHeaderText != null)
        {
            int headerState = (isDeathOk ? 2 : 0) | (isTimeOk ? 4 : (hasTimeGoal ? 1 : 0));
            if (headerState != _lastQuestHeaderState)
            {
                _lastQuestHeaderState = headerState;
                string stars = Gold + (isDeathOk ? Gold : Lost) + (isTimeOk ? Gold : (hasTimeGoal ? Lost : Grey));
                _questHeaderText.text = $"<b><color=#FDE68A>퀘스트</color></b>  {stars}";
            }
        }
    }

    // =========================================================================
    // 프리팹 바인딩 — 씬의 FixedField/FrontField에 배치된 HUD 프리팹을 찾아 참조만 연결합니다.
    // (프리팹이 없거나 구조가 다르면 false → 기존처럼 코드로 생성)
    // =========================================================================

    private bool BindStageBadge(Transform root)
    {
        stageTitleText = root.Find("TitleText")?.GetComponent<TextMeshProUGUI>();
        _progressPercentText = root.Find("ProgressPercentText")?.GetComponent<TextMeshProUGUI>();
        _progressBarFill = root.Find("ProgressBarBg/ProgressBarFill")?.GetComponent<Image>();
        if (stageTitleText == null || _progressPercentText == null || _progressBarFill == null) return false;
        RefreshBadgeTitleText();
        return true;
    }

    private bool BindStatsPanel(Transform root)
    {
        timerText = root.Find("StatsText")?.GetComponent<TextMeshProUGUI>();
        return timerText != null;
    }

    private bool BindCenterBanner(Transform root)
    {
        _centerBannerRoot = root.gameObject;
        _centerBannerGroup = root.GetComponent<CanvasGroup>();
        _centerBannerTitle = root.Find("BannerBox/BannerTitle")?.GetComponent<TextMeshProUGUI>();
        _centerBannerSub = root.Find("BannerBox/BannerSub")?.GetComponent<TextMeshProUGUI>();
        if (_centerBannerGroup == null || _centerBannerTitle == null || _centerBannerSub == null) return false;
        _centerBannerGroup.alpha = 0f;
        _centerBannerRoot.SetActive(false);
        return true;
    }

    private bool BindQuestPanel(Transform root)
    {
        var header = root.Find("QuestHeader");
        var body = root.Find("QuestBody");
        if (header == null || body == null) return false;

        _questHeaderText = header.Find("HeaderText")?.GetComponent<TextMeshProUGUI>();
        _questArrow = header.Find("Arrow")?.GetComponent<TextMeshProUGUI>();
        _questBodyRect = body as RectTransform;
        _questBodyGroup = body.GetComponent<CanvasGroup>();
        _questRecordText = body.Find("QuestRecord/Text")?.GetComponent<TextMeshProUGUI>();
        for (int i = 0; i < 3; i++)
        {
            _questLabels[i] = body.Find($"QuestRow{i + 1}/Label")?.GetComponent<TextMeshProUGUI>();
            _questStates[i] = body.Find($"QuestRow{i + 1}/State")?.GetComponent<TextMeshProUGUI>();
            if (_questLabels[i] == null || _questStates[i] == null) return false;
        }
        var button = header.GetComponent<Button>();
        if (_questHeaderText == null || _questBodyRect == null || _questBodyGroup == null || button == null) return false;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(ToggleQuestPanel);
        _questPanel = root.gameObject;
        _questPanel.SetActive(_questActive);
        SetQuestExpanded(_questExpanded, false);
        return true;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawn;
        StopAllCoroutines();
        if (_centerBannerGroup != null) _centerBannerGroup.DOKill();
        if (_centerBannerRoot != null) _centerBannerRoot.transform.DOKill();
        if (_questBodyRect != null) _questBodyRect.DOKill();
        if (_questBodyGroup != null) _questBodyGroup.DOKill();
        if (_questArrow != null) _questArrow.rectTransform.DOKill();
        if (_questPanel != null) _questPanel.transform.DOKill();
    }
}
