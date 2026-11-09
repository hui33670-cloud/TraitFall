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
            if (oldBadge != null) Destroy(oldBadge.gameObject);
            var oldStats = canvas.transform.Find("UIRoot/SafeAreaPanel/StageStatsPanel") ?? canvas.transform.Find("StageStatsPanel");
            if (oldStats != null) Destroy(oldStats.gameObject);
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
        UpdateProgressDisplay();
        UpdateStatsDisplay();
    }

    private void Update()
    {
        if (!_isInitialized) return;

        if (HGameInstance.I != null && (!HGameInstance.I.isGameStarted || HGameInstance.I.isPaused))
            return;

        if (HTutorialVideoGuide.IsTutorialActive)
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
        Transform parent = GetSafeUIParent();
        var existing = parent.Find("StageCenterBanner");
        if (existing != null)
        {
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
            stageTitleText.text = $"<b><color=#FDE047>{_currentStageName}</color></b>  <size=84%><color=#FFF4D0>{_currentStageSubtitle}</color></size>";
        else
            stageTitleText.text = $"<b><color=#FDE047>{_currentStageName}</color></b>";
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
            float fullWidth = bgRect.rect.width > 10f ? bgRect.rect.width : 380f;
            _progressBarFill.rectTransform.sizeDelta = new Vector2(fullWidth * progress, 0f);
            _progressBarFill.color = Color.Lerp(new Color(0.96f, 0.56f, 0.14f, 1f), new Color(1.0f, 0.86f, 0.28f, 1f), progress);
        }

        if (_progressPercentText != null)
        {
            int pct = Mathf.RoundToInt(progress * 100f);
            _progressPercentText.text = $"<b>{pct}%</b>";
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
            timerText.text = $"<b><color=#FDE68A>시간</color> <color=#FFFFFF>{minutes:00}:{seconds:00}</color>   <color=#786854>|</color>   <color=#FDE68A>추락</color> <color=#FCA5A5>{_deathCount}회</color></b>";
        }
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawn;
    }
}
