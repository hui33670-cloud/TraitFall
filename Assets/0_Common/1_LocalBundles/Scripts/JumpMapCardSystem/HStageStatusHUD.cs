using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 인게임 상단 스테이지 진행도 게이지, 클리어 타임, 데스 카운트, 크리스탈 심볼을
/// 텍스트 남발 없이 깔끔하게 표시하는 HUD 컴포넌트입니다.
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
    private int _collectedCrystals = 0;
    private int _totalCrystals = 3;
    private float _stageStartZ = 0f;
    private float _stageGoalZ = 50f;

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

        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            var oldStatus = canvas.transform.Find("StageStatusBar");
            if (oldStatus != null) Destroy(oldStatus.gameObject);
            var oldBadge = canvas.transform.Find("UIRoot/SafeAreaPanel/StageTitleBadge") ?? canvas.transform.Find("StageTitleBadge");
            if (oldBadge != null && oldBadge.Find("ObjectiveText") != null) Destroy(oldBadge.gameObject);
            var oldToast = canvas.transform.Find("UIRoot/SafeAreaPanel/FeedbackToastBanner") ?? canvas.transform.Find("FeedbackToastBanner");
            if (oldToast != null) Destroy(oldToast.gameObject);
        }

        CreateStageBadge();
        CreateStatsPanel();
        CreateCenterBannerUI();

        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawn;
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawn;

        _isInitialized = true;
        RefreshCourseBounds();
        UpdateStatsDisplay();
    }

    private void Update()
    {
        if (!_isInitialized) return;

        if (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))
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

    private Transform GetSafeUIParent()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return transform;
        var safeArea = canvas.transform.Find("UIRoot/SafeAreaPanel") ?? canvas.transform.Find("SafeAreaPanel");
        if (safeArea != null)
        {
            var saComp = safeArea.GetComponent<Crystal.SafeArea>();
            if (saComp == null) saComp = safeArea.gameObject.AddComponent<Crystal.SafeArea>();
            saComp.enabled = true;
            return safeArea;
        }
        return canvas.transform;
    }

    private void CreateStageBadge()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageTitleBadge");
        if (existing != null)
        {
            var t = existing.Find("TitleText");
            if (t != null) stageTitleText = t.GetComponent<TextMeshProUGUI>();
            var pf = existing.Find("ProgressBarBg/ProgressBarFill");
            if (pf != null) _progressBarFill = pf.GetComponent<Image>();
            var rectExist = existing.GetComponent<RectTransform>();
            if (rectExist != null)
            {
                rectExist.anchoredPosition = new Vector2(24f, -20f);
                rectExist.sizeDelta = new Vector2(370f, 68f);
            }
            return;
        }

        GameObject badgeObj = new GameObject("StageTitleBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(parent, false);

        var rect = badgeObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(24f, -20f);
        rect.sizeDelta = new Vector2(370f, 68f);

        var bg = badgeObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(bg, 3f);
        bg.raycastTarget = false;

        GameObject textObj = new GameObject("TitleText", typeof(RectTransform));
        textObj.transform.SetParent(badgeObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.25f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = new Vector2(16f, 2f);
        textRect.offsetMax = new Vector2(-12f, -4f);

        stageTitleText = textObj.AddComponent<TextMeshProUGUI>();
        stageTitleText.alignment = TextAlignmentOptions.Left;
        stageTitleText.fontSize = 22f;
        stageTitleText.color = HDungeonUITheme.Gold;
        stageTitleText.enableWordWrapping = false;
        stageTitleText.overflowMode = TextOverflowModes.Ellipsis;
        stageTitleText.raycastTarget = false;
        if (_koreanFont != null) stageTitleText.font = _koreanFont;

        // 하단 슬림 코스 진행도 바 (글씨 없이 시각적 게이지로만 표시)
        GameObject progBgObj = new GameObject("ProgressBarBg", typeof(RectTransform), typeof(Image));
        progBgObj.transform.SetParent(badgeObj.transform, false);
        var progBgRect = progBgObj.GetComponent<RectTransform>();
        progBgRect.anchorMin = new Vector2(0f, 0f);
        progBgRect.anchorMax = new Vector2(1f, 0f);
        progBgRect.pivot = new Vector2(0.5f, 0f);
        progBgRect.offsetMin = new Vector2(16f, 7f);
        progBgRect.offsetMax = new Vector2(-14f, 12f);
        var progBgImg = progBgObj.GetComponent<Image>();
        progBgImg.color = HDungeonUITheme.Track;
        progBgImg.raycastTarget = false;

        GameObject progFillObj = new GameObject("ProgressBarFill", typeof(RectTransform), typeof(Image));
        progFillObj.transform.SetParent(progBgObj.transform, false);
        var progFillRect = progFillObj.GetComponent<RectTransform>();
        progFillRect.anchorMin = new Vector2(0f, 0f);
        progFillRect.anchorMax = new Vector2(0f, 1f);
        progFillRect.pivot = new Vector2(0f, 0.5f);
        progFillRect.anchoredPosition = Vector2.zero;
        progFillRect.sizeDelta = new Vector2(0f, 0f);
        _progressBarFill = progFillObj.GetComponent<Image>();
        _progressBarFill.color = HDungeonUITheme.Ember;
        _progressBarFill.raycastTarget = false;

        RefreshBadgeTitleText();
    }

    private void CreateStatsPanel()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageStatsPanel");
        if (existing != null)
        {
            var t = existing.Find("StatsText");
            if (t != null) timerText = t.GetComponent<TextMeshProUGUI>();
            var rectExist = existing.GetComponent<RectTransform>();
            if (rectExist != null)
            {
                rectExist.sizeDelta = new Vector2(300f, 68f);
                rectExist.anchoredPosition = new Vector2(-220f, -20f);
            }
            return;
        }

        GameObject panelObj = new GameObject("StageStatsPanel", typeof(RectTransform), typeof(Image));
        panelObj.transform.SetParent(parent, false);

        var rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-220f, -20f);
        rect.sizeDelta = new Vector2(300f, 68f);

        var bg = panelObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(bg, 3f);
        bg.raycastTarget = false;

        GameObject textObj = new GameObject("StatsText", typeof(RectTransform));
        textObj.transform.SetParent(panelObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12f, 0f);
        textRect.offsetMax = new Vector2(-12f, 0f);

        timerText = textObj.AddComponent<TextMeshProUGUI>();
        timerText.alignment = TextAlignmentOptions.Center;
        timerText.fontSize = 20f;
        timerText.color = HDungeonUITheme.TextBody;
        timerText.enableWordWrapping = false;
        timerText.raycastTarget = false;
        if (_koreanFont != null) timerText.font = _koreanFont;
    }

    private void CreateCenterBannerUI()
    {
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageCenterBanner");
        if (existing != null)
        {
            _centerBannerRoot = existing.gameObject;
            _centerBannerGroup = _centerBannerRoot.GetComponent<CanvasGroup>();
            var titleTr = existing.Find("BannerBox/BannerTitle");
            var subTr = existing.Find("BannerBox/BannerSub");
            if (titleTr != null) _centerBannerTitle = titleTr.GetComponent<TextMeshProUGUI>();
            if (subTr != null) _centerBannerSub = subTr.GetComponent<TextMeshProUGUI>();
            return;
        }

        _centerBannerRoot = new GameObject("StageCenterBanner", typeof(RectTransform), typeof(CanvasGroup));
        _centerBannerRoot.transform.SetParent(parent, false);

        var rootRect = _centerBannerRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.72f);
        rootRect.anchorMax = new Vector2(0.5f, 0.72f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = Vector2.zero;
        rootRect.sizeDelta = new Vector2(620f, 120f);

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
        HDungeonUITheme.StylePanel(boxImg, 1.6f);
        boxImg.raycastTarget = false;

        GameObject titleObj = new GameObject("BannerTitle", typeof(RectTransform));
        titleObj.transform.SetParent(boxObj.transform, false);
        var titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.42f);
        titleRect.anchorMax = new Vector2(1f, 0.94f);
        titleRect.offsetMin = new Vector2(20f, 0f);
        titleRect.offsetMax = new Vector2(-20f, 0f);

        _centerBannerTitle = titleObj.AddComponent<TextMeshProUGUI>();
        _centerBannerTitle.alignment = TextAlignmentOptions.Center;
        _centerBannerTitle.fontSize = 32f;
        _centerBannerTitle.color = HDungeonUITheme.Gold;
        _centerBannerTitle.raycastTarget = false;
        if (_koreanFont != null) _centerBannerTitle.font = _koreanFont;

        GameObject subObj = new GameObject("BannerSub", typeof(RectTransform));
        subObj.transform.SetParent(boxObj.transform, false);
        var subRect = subObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.08f);
        subRect.anchorMax = new Vector2(1f, 0.44f);
        subRect.offsetMin = new Vector2(20f, 0f);
        subRect.offsetMax = new Vector2(-20f, 0f);

        _centerBannerSub = subObj.AddComponent<TextMeshProUGUI>();
        _centerBannerSub.alignment = TextAlignmentOptions.Center;
        _centerBannerSub.fontSize = 18f;
        _centerBannerSub.color = HDungeonUITheme.Parchment;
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

        if (stageTitleText == null)
            CreateStageBadge();

        RefreshBadgeTitleText();

        if (showBanner)
        {
            ShowStageIntroBanner(stageName, subtitle);
        }
    }

    private void RefreshBadgeTitleText()
    {
        if (stageTitleText == null) return;
        if (_koreanFont != null) stageTitleText.font = _koreanFont;

        if (!string.IsNullOrEmpty(_currentStageSubtitle))
            stageTitleText.text = $"<b><color=#FBBF24>{_currentStageName}</color></b>  <size=80%><color=#D9BF8C>{_currentStageSubtitle}</color></size>";
        else
            stageTitleText.text = $"<b><color=#FBBF24>{_currentStageName}</color></b>";
    }

    public void RefreshCourseBounds()
    {
        var player = HPlatformerPlayer.I != null ? HPlatformerPlayer.I : FindObjectOfType<HPlatformerPlayer>();
        if (player == null) return;

        _stageStartZ = player.spawnPosition.z;
        float bestGoalZ = _stageStartZ + 48f;
        float bestDx = float.MaxValue;

        var goals = FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < goals.Length; i++)
        {
            if (goals[i] == null) continue;
            float dx = Mathf.Abs(goals[i].transform.position.x - player.spawnPosition.x);
            if (dx < bestDx)
            {
                bestDx = dx;
                bestGoalZ = goals[i].transform.position.z;
            }
        }
        _stageGoalZ = Mathf.Max(_stageStartZ + 15f, bestGoalZ);
    }

    private void UpdateProgressDisplay()
    {
        var player = HPlatformerPlayer.I;
        if (player == null) return;

        float totalDist = Mathf.Max(10f, _stageGoalZ - _stageStartZ);
        float progress = Mathf.Clamp01((player.transform.position.z - _stageStartZ) / totalDist);

        if (_progressBarFill != null && _progressBarFill.transform.parent is RectTransform bgRect)
        {
            float fullWidth = bgRect.rect.width > 10f ? bgRect.rect.width : 248f;
            _progressBarFill.rectTransform.sizeDelta = new Vector2(fullWidth * progress, 0f);
            _progressBarFill.color = Color.Lerp(HDungeonUITheme.Ember, HDungeonUITheme.Gold, progress);
        }
    }

    public void UpdateCrystalDisplay(int collected, int total)
    {
        _collectedCrystals = collected;
        _totalCrystals = Mathf.Max(1, total);
        UpdateStatsDisplay();
    }

    /// <summary>
    /// 불필요한 텍스트 토스트 알림 비활성화 (시각 이펙트 중심으로 피드백 일원화)
    /// </summary>
    public void ShowFeedbackToast(string message, Color accentColor)
    {
        // 텍스트 과잉 표시를 막기 위해 의도적으로 출력하지 않음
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
            _centerBannerSub.text = !string.IsNullOrEmpty(subtitle)
                ? subtitle
                : "카드를 드래그하여 발판에 능력을 부여하고 골 지점에 도달하세요!";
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
        EnsureKoreanFont();
        int minutes = Mathf.FloorToInt(_elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(_elapsedTime % 60f);

        if (timerText != null)
        {
            if (_koreanFont != null) timerText.font = _koreanFont;
            timerText.text = $"<color=#A8977E>TIME</color> <b><color=#FFF4D0>{minutes:00}:{seconds:00}</color></b>   <color=#5A4A38>|</color>   <color=#A8977E>FALL</color> <b><color=#E8705A>{_deathCount}</color></b>";
        }
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawn;
    }
}
