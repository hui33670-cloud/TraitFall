using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 인게임 화면 상단 중앙의 스테이지 표시와, 좌측 중단의 플레이 시간·데스 수 HUD.
/// UICardInventoryHUD.CreateRetryButtons()와 동일하게 코드로 UI를 직접 생성합니다.
/// </summary>
public class HStageStatusHUD : MonoBehaviour
{
    [Header("[스테이지 정보]")]
    public string stageName = "스테이지 1";

    [Header("[폰트 에셋 설정 (TMP)]")]
    public TMP_FontAsset fontAsset;

    [Header("[스탯 패널 위치 및 크기 설정 (노치 회피 좌상단 배치)]")]
    public Vector2 statsPosition = new Vector2(30f, -24f);
    public Vector2 cardSize = new Vector2(138f, 66f);
    public float cardSpacing = 8f;
    public float labelFontSize = 13.5f;
    public float valueFontSize = 22f;

    private TextMeshProUGUI _stageText;
    private TextMeshProUGUI _timeText;
    private TextMeshProUGUI _deathText;

    public static HStageStatusHUD I { get; private set; }
    public float ElapsedTime => _elapsedTime;
    public int DeathCount => _deathCount;

    private float _elapsedTime;
    private int _deathCount;
    private Canvas _parentCanvas;

    private void Awake()
    {
        I = this;
        _parentCanvas = GetComponentInParent<Canvas>();
        EnsureKoreanFont();
        CreateStageBadge();
        CreateStatsPanel();
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
    }

    private void OnDisable()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void Update()
    {
        // 카드 드래프트 팝업이 떠 있거나 게임이 아직 시작되지 않았으면 시간 정지
        if (HGameInstance.I != null && !HGameInstance.I.isGameStarted) return;

        _elapsedTime += Time.deltaTime;
        UpdateTimeText();
    }

    /// <summary>
    /// 인스펙터에 폰트가 지정되지 않았을 때 프로젝트 내 한글 SDF 폰트를 자동 로드
    /// </summary>
    public void EnsureKoreanFont()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            }
        }
    }

    /// <summary>스테이지 재도전/재시작 시 플레이 시간과 데스 수를 0으로 되돌립니다.</summary>
    public void ResetStats()
    {
        _elapsedTime = 0f;
        _deathCount = 0;
        UpdateTimeText();
        UpdateDeathText();
    }

    /// <summary>스테이지 표시 문구를 갱신하고 화면 중앙에 진입 배너를 표시합니다.</summary>
    public void SetStageName(string name, string subtitle = null, bool showBanner = true)
    {
        stageName = name;
        if (_stageText != null)
            _stageText.text = stageName;

        if (showBanner)
        {
            ShowStageEnterBanner(name, subtitle);
        }
    }

    /// <summary>
    /// 스테이지 진입 시 화면 중앙에 "몇 스테이지"인지 화려하고 눈에 띄게 알림 배너를 띄웁니다.
    /// </summary>
    public void ShowStageEnterBanner(string stageTitle, string subtitle = "지급 패시브 3종 장착 완료!")
    {
        EnsureKoreanFont();
        EnsureStageBannerUI();

        if (_bannerTitleText != null)
            _bannerTitleText.text = stageTitle;

        if (_bannerSubtitleText != null)
        {
            _bannerSubtitleText.text = !string.IsNullOrEmpty(subtitle) ? subtitle : "3종의 특성 패시브를 활용하여 골 지점에 도달하세요!";
            _bannerSubtitleText.gameObject.SetActive(!string.IsNullOrEmpty(_bannerSubtitleText.text));
        }

        if (_bannerCoroutine != null)
            StopCoroutine(_bannerCoroutine);

        _bannerCoroutine = StartCoroutine(AnimateStageBannerRoutine());
    }

    private CanvasGroup _stageBannerCanvasGroup;
    private TextMeshProUGUI _bannerTitleText;
    private TextMeshProUGUI _bannerSubtitleText;
    private RectTransform _bannerRect;
    private Coroutine _bannerCoroutine;

    private void EnsureStageBannerUI()
    {
        Transform canvasTrans = GetSafeUIParent();
        var existing = canvasTrans.Find("StageEnterBanner");
        if (existing != null)
        {
            _stageBannerCanvasGroup = existing.GetComponent<CanvasGroup>();
            _bannerRect = existing.GetComponent<RectTransform>();
            _bannerTitleText = existing.Find("Title")?.GetComponent<TextMeshProUGUI>();
            _bannerSubtitleText = existing.Find("Subtitle")?.GetComponent<TextMeshProUGUI>();
            return;
        }

        GameObject bannerObj = new GameObject("StageEnterBanner", typeof(RectTransform), typeof(CanvasGroup));
        bannerObj.transform.SetParent(canvasTrans, false);
        _stageBannerCanvasGroup = bannerObj.GetComponent<CanvasGroup>();
        _stageBannerCanvasGroup.alpha = 0f;
        _stageBannerCanvasGroup.blocksRaycasts = false;

        _bannerRect = bannerObj.GetComponent<RectTransform>();
        _bannerRect.anchorMin = new Vector2(0.5f, 0.5f);
        _bannerRect.anchorMax = new Vector2(0.5f, 0.5f);
        _bannerRect.pivot = new Vector2(0.5f, 0.5f);
        _bannerRect.anchoredPosition = new Vector2(0f, 90f);
        _bannerRect.sizeDelta = new Vector2(460f, 130f);

        // 배경 패널 (던전 돌 질감)
        GameObject bgObj = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObj.transform.SetParent(bannerObj.transform, false);
        var bgRect = bgObj.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImg = bgObj.GetComponent<Image>();
        bgImg.color = new Color(0.16f, 0.12f, 0.10f, 0.96f);
        var stoneSprite = Resources.Load<Sprite>("T_DungeonStone");
        if (stoneSprite != null)
        {
            bgImg.sprite = stoneSprite;
            bgImg.type = Image.Type.Simple;
        }

        // 상단 포인트 골드 라인
        GameObject lineObj = new GameObject("TopAccentLine", typeof(RectTransform), typeof(Image));
        lineObj.transform.SetParent(bannerObj.transform, false);
        var lineRect = lineObj.GetComponent<RectTransform>();
        lineRect.anchorMin = new Vector2(0.05f, 1f);
        lineRect.anchorMax = new Vector2(0.95f, 1f);
        lineRect.pivot = new Vector2(0.5f, 1f);
        lineRect.anchoredPosition = new Vector2(0f, 0f);
        lineRect.sizeDelta = new Vector2(0f, 4f);
        var lineImg = lineObj.GetComponent<Image>();
        lineImg.color = new Color(1.0f, 0.65f, 0.25f, 0.95f);

        // 타이틀 (예: "1층: 잊혀진 회랑")
        GameObject titleObj = new GameObject("Title", typeof(RectTransform));
        titleObj.transform.SetParent(bannerObj.transform, false);
        var titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.45f);
        titleRect.anchorMax = new Vector2(1f, 0.92f);
        titleRect.offsetMin = new Vector2(20f, 0f);
        titleRect.offsetMax = new Vector2(-20f, 0f);
        _bannerTitleText = titleObj.AddComponent<TextMeshProUGUI>();
        _bannerTitleText.alignment = TextAlignmentOptions.Center;
        _bannerTitleText.fontSize = 34f;
        _bannerTitleText.fontStyle = FontStyles.Bold;
        _bannerTitleText.color = new Color(1.0f, 0.88f, 0.45f);
        if (fontAsset != null) _bannerTitleText.font = fontAsset;

        // 서브타이틀
        GameObject subObj = new GameObject("Subtitle", typeof(RectTransform));
        subObj.transform.SetParent(bannerObj.transform, false);
        var subRect = subObj.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.1f);
        subRect.anchorMax = new Vector2(1f, 0.45f);
        subRect.offsetMin = new Vector2(20f, 0f);
        subRect.offsetMax = new Vector2(-20f, 0f);
        _bannerSubtitleText = subObj.AddComponent<TextMeshProUGUI>();
        _bannerSubtitleText.alignment = TextAlignmentOptions.Center;
        _bannerSubtitleText.fontSize = 15f;
        _bannerSubtitleText.color = new Color(0.92f, 0.78f, 0.62f);
        if (fontAsset != null) _bannerSubtitleText.font = fontAsset;
    }

    private System.Collections.IEnumerator AnimateStageBannerRoutine()
    {
        if (_stageBannerCanvasGroup == null) yield break;

        // 1. Fade-In + Scale Punch (0.28s)
        float elapsed = 0f;
        float inDuration = 0.28f;
        Vector3 startScale = new Vector3(0.82f, 0.82f, 1f);
        Vector3 targetScale = Vector3.one;

        while (elapsed < inDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / inDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            _stageBannerCanvasGroup.alpha = smoothT;
            if (_bannerRect != null) _bannerRect.localScale = Vector3.Lerp(startScale, targetScale, smoothT);
            yield return null;
        }

        _stageBannerCanvasGroup.alpha = 1f;
        if (_bannerRect != null) _bannerRect.localScale = Vector3.one;

        // 2. 화면에 머무르는 시간 (1.8s)
        yield return new WaitForSecondsRealtime(1.8f);

        // 3. Fade-Out (0.45s)
        elapsed = 0f;
        float outDuration = 0.45f;
        while (elapsed < outDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / outDuration);
            _stageBannerCanvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }

        _stageBannerCanvasGroup.alpha = 0f;
    }

    private void HandlePlayerRespawned()
    {
        _deathCount++;
        UpdateDeathText();
    }

    private void UpdateTimeText()
    {
        if (_timeText == null) return;
        int minutes = Mathf.FloorToInt(_elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(_elapsedTime % 60f);
        _timeText.text = $"{minutes:00}:{seconds:00}";
    }

    private void UpdateDeathText()
    {
        if (_deathText == null) return;
        _deathText.text = _deathCount.ToString();
    }

    /// <summary>화면 상단 중앙에 스테이지 이름 배지를 생성합니다.</summary>
    private void CreateStageBadge()
    {
        Transform canvasTrans = GetSafeUIParent();
        if (canvasTrans.Find("StageBadge") != null) return;

        GameObject badgeObj = new GameObject("StageBadge", typeof(RectTransform), typeof(Image));
        badgeObj.transform.SetParent(canvasTrans, false);

        var rect = badgeObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -20f);
        rect.sizeDelta = new Vector2(150f, 34f);

        var img = badgeObj.GetComponent<Image>();
        img.color = new Color(0.18f, 0.13f, 0.11f, 0.95f);
        var stone = Resources.Load<Sprite>("T_DungeonStone");
        if (stone != null) { img.sprite = stone; img.type = Image.Type.Simple; }

        // 테두리
        var borderObj = new GameObject("Border", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(badgeObj.transform, false);
        var bRect = borderObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(2f, 2f);
        bRect.offsetMax = new Vector2(-2f, -2f);
        var bImg = borderObj.GetComponent<Image>();
        bImg.color = new Color(0.85f, 0.65f, 0.35f, 0.8f);
        bImg.raycastTarget = false;

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(badgeObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        _stageText = textObj.AddComponent<TextMeshProUGUI>();
        _stageText.alignment = TextAlignmentOptions.Center;
        _stageText.fontSize = 16f;
        _stageText.fontStyle = FontStyles.Bold;
        _stageText.color = new Color(1.0f, 0.90f, 0.65f);
        _stageText.text = stageName;
        if (fontAsset != null) _stageText.font = fontAsset;
    }

    private Transform GetSafeUIParent()
    {
        Transform canvasTrans = _parentCanvas != null ? _parentCanvas.transform : transform;
        if (_parentCanvas != null)
        {
            var safeArea = _parentCanvas.transform.Find("UIRoot/SafeAreaPanel") ?? _parentCanvas.transform.Find("SafeAreaPanel");
            if (safeArea != null) return safeArea;
        }
        return canvasTrans;
    }

    /// <summary>화면 좌측 상단(노치 회피 구역)에 시간·데스 수 스탯 패널을 생성합니다.</summary>
    private void CreateStatsPanel()
    {
        Transform canvasTrans = GetSafeUIParent();
        if (canvasTrans.Find("StageStatsPanel") != null) return;

        GameObject groupObj = new GameObject("StageStatsPanel", typeof(RectTransform));
        groupObj.transform.SetParent(canvasTrans, false);

        var groupRect = groupObj.GetComponent<RectTransform>();
        // 노치 회피: 화면 좌측 상단(Top-Left) 앵커링
        groupRect.anchorMin = new Vector2(0f, 1f);
        groupRect.anchorMax = new Vector2(0f, 1f);
        groupRect.pivot = new Vector2(0f, 1f);
        groupRect.anchoredPosition = statsPosition;
        groupRect.sizeDelta = new Vector2(cardSize.x, cardSize.y * 2f + cardSpacing);

        var layout = groupObj.AddComponent<VerticalLayoutGroup>();
        layout.spacing = cardSpacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        _timeText = CreateStatCard(groupObj.transform, "TIME 시간", "00:00", new Color(1.0f, 0.72f, 0.35f));
        _deathText = CreateStatCard(groupObj.transform, "FALL 낙하", "0", new Color(0.95f, 0.45f, 0.40f));
    }

    private TextMeshProUGUI CreateStatCard(Transform parent, string label, string initialValue, Color valueColor)
    {
        GameObject cardObj = new GameObject($"Stat_{label}", typeof(RectTransform), typeof(Image));
        cardObj.transform.SetParent(parent, false);

        var rect = cardObj.GetComponent<RectTransform>();
        rect.sizeDelta = cardSize;

        var img = cardObj.GetComponent<Image>();
        img.color = new Color(0.18f, 0.13f, 0.10f, 0.95f);
        var stone = Resources.Load<Sprite>("T_DungeonStone");
        if (stone != null) { img.sprite = stone; img.type = Image.Type.Simple; }

        var borderObj = new GameObject("Border", typeof(RectTransform), typeof(Image));
        borderObj.transform.SetParent(cardObj.transform, false);
        var bRect = borderObj.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = new Vector2(2f, 2f);
        bRect.offsetMax = new Vector2(-2f, -2f);
        var bImg = borderObj.GetComponent<Image>();
        bImg.color = new Color(0.75f, 0.55f, 0.35f, 0.65f);
        bImg.raycastTarget = false;

        var labelObj = new GameObject("Label", typeof(RectTransform));
        labelObj.transform.SetParent(cardObj.transform, false);
        var labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0.52f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.offsetMin = new Vector2(14f, 0f);
        labelRect.offsetMax = new Vector2(-8f, -4f);
        var labelText = labelObj.AddComponent<TextMeshProUGUI>();
        labelText.alignment = TextAlignmentOptions.MidlineLeft;
        labelText.fontSize = labelFontSize;
        labelText.color = new Color(0.85f, 0.70f, 0.55f);
        labelText.text = label;
        if (fontAsset != null) labelText.font = fontAsset;

        var valueObj = new GameObject("Value", typeof(RectTransform));
        valueObj.transform.SetParent(cardObj.transform, false);
        var valueRect = valueObj.GetComponent<RectTransform>();
        valueRect.anchorMin = new Vector2(0f, 0f);
        valueRect.anchorMax = new Vector2(1f, 0.54f);
        valueRect.offsetMin = new Vector2(14f, 4f);
        valueRect.offsetMax = new Vector2(-8f, 0f);
        var valueText = valueObj.AddComponent<TextMeshProUGUI>();
        valueText.alignment = TextAlignmentOptions.MidlineLeft;
        valueText.fontSize = valueFontSize;
        valueText.fontStyle = FontStyles.Bold;
        valueText.color = valueColor;
        valueText.text = initialValue;
        if (fontAsset != null) valueText.font = fontAsset;

        return valueText;
    }
}
