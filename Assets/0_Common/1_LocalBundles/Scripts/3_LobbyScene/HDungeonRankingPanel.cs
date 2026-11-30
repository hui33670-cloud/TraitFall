using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 랭킹 화면. 1~5스테이지를 모두 클리어한 플레이어들의 종합 순위(합산 총 시간)만 표시하는 던전 테마 패널입니다.
/// ScrollRect를 사용하여 최대 100위 및 내 주변 순위를 부드럽게 스크롤하며 확인할 수 있습니다.
/// </summary>
public class HDungeonRankingPanel : MonoBehaviour
{
    private const float RowHeight = 44f;
    private const string OverallSubtitleText = "1~5스테이지 모두 클리어 시 종합 순위에 등록됩니다 (총 클리어 시간 순)";

    private static readonly Color RowEven = new Color(1.00f, 1.00f, 1.00f, 0.85f);
    private static readonly Color RowOdd = new Color(0.82f, 0.78f, 0.88f, 0.65f);
    private static readonly Color RowMine = new Color(1.00f, 0.88f, 0.55f, 0.95f);
    private static readonly Color RankGold = new Color(1.00f, 0.82f, 0.20f);
    private static readonly Color RankSilver = new Color(0.82f, 0.84f, 0.88f);
    private static readonly Color RankBronze = new Color(0.82f, 0.52f, 0.28f);

    private static readonly float[] ColumnX = { -440f, -150f, 230f, 470f };
    private static readonly float[] ColumnW = { 120f, 420f, 260f, 200f };

    private class RowSlot
    {
        public GameObject root;
        public Image background;
        public TextMeshProUGUI rankText;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI valueText;
        public TextMeshProUGUI extraText;
    }

    private TMP_FontAsset _koreanFont;
    private TMP_FontAsset _headerFont;
    private Action _onBack;

    private readonly List<RowSlot> _rows = new List<RowSlot>();
    private ScrollRect _scrollRect;
    private RectTransform _scrollContent;

    private GameObject _stageSelector;
    private TextMeshProUGUI _subtitleLabel;
    private TextMeshProUGUI[] _columnHeaders = new TextMeshProUGUI[4];
    private TextMeshProUGUI _emptyText;
    private TextMeshProUGUI _footerText;
    private Image _overallTabImage;
    private Button _chapter1TabBtn;
    private Button _chapter2TabBtn;
    private Image _chapter1TabImg;
    private Image _chapter2TabImg;
    private TextMeshProUGUI _chapter1TabLabel;
    private TextMeshProUGUI _chapter2TabLabel;

    private int _totalStages = 5;
    private int _currentChapter = HChapterContext.ChapterDungeon;
    public int CurrentChapter => _currentChapter;

    /// <summary>랭킹 패널을 만들어 parent 아래에 붙입니다. 처음엔 비활성 상태입니다.</summary>
    public static HDungeonRankingPanel Create(Transform parent, TMP_FontAsset koreanFont, TMP_FontAsset headerFont, Sprite backSprite, int totalStages, Action onBack)
    {
        var panelObj = new GameObject("Panel_Ranking", typeof(RectTransform));
        panelObj.transform.SetParent(parent, false);
        var rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var panel = panelObj.AddComponent<HDungeonRankingPanel>();
        panel._koreanFont = koreanFont;
        panel._headerFont = headerFont;
        panel._totalStages = Mathf.Max(1, totalStages);
        panel._onBack = onBack;
        panel.Build(backSprite);
        panelObj.SetActive(false);
        return panel;
    }

    /// <summary>프리팹(Panel_Ranking) 인스턴스에 런타임 참조와 버튼 이벤트를 바인딩합니다.</summary>
    public void InitializeFromPrefab(TMP_FontAsset koreanFont, TMP_FontAsset headerFont, int totalStages, Action onBack)
    {
        _koreanFont = koreanFont;
        _headerFont = headerFont;
        _totalStages = Mathf.Max(1, totalStages);
        _onBack = onBack;

        var titleTr = transform.Find("Title_Ranking");
        if (titleTr is RectTransform titleRect)
        {
            ApplyTopHeaderRect(titleRect, new Vector2(0f, -22f), new Vector2(700f, 74f));
        }

        // 층별 순위 탭·층 선택 UI는 제거/숨김 처리하고 종합 순위 단일 화면으로 고정
        var tabStage = transform.Find("Tab_Stage");
        if (tabStage != null) tabStage.gameObject.SetActive(false);

        var tabOverall = transform.Find("Tab_Overall");
        if (tabOverall != null)
        {
            _overallTabImage = ConfigureOverallBanner(tabOverall.gameObject, _koreanFont);
        }

        var content = transform.Find("ContentPanel");
        if (content != null)
        {
            if (content is RectTransform contentRect)
            {
                contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 0.5f);
                contentRect.pivot = new Vector2(0.5f, 0.5f);
                contentRect.anchoredPosition = new Vector2(0f, -87f);
            }
            var contentImg = content.GetComponent<Image>();
            if (contentImg != null)
            {
                HDungeonUITheme.StylePanel(contentImg, 1f);
                var outline = content.GetComponent<Outline>();
                if (outline != null && HDungeonUITheme.PanelSprite != null) outline.enabled = false;
            }

            _stageSelector = content.Find("StageSelector")?.gameObject;
            if (_stageSelector != null) _stageSelector.SetActive(false);

            _subtitleLabel = content.Find("Subtitle")?.GetComponent<TextMeshProUGUI>();
            for (int i = 0; i < _columnHeaders.Length; i++)
                _columnHeaders[i] = content.Find($"ColumnHeader_{i}")?.GetComponent<TextMeshProUGUI>();

            var scrollTr = content.Find("RankingScrollView");
            if (scrollTr != null)
            {
                _scrollRect = scrollTr.GetComponent<ScrollRect>();
                _scrollContent = scrollTr.Find("Viewport/ScrollContent")?.GetComponent<RectTransform>();
            }
            _emptyText = content.Find("EmptyText")?.GetComponent<TextMeshProUGUI>();
            _footerText = content.Find("Footer")?.GetComponent<TextMeshProUGUI>();
        }

        var backTr = transform.Find("Btn_BackToTitle");
        if (backTr != null) WireButton(backTr.gameObject, () => _onBack?.Invoke(), replaceExisting: true);
        EnsureChapterTabs();
    }

    /// <summary>화면을 열 때 호출합니다. 5스테이지까지 모두 클리어한 완주자들의 종합 순위를 표시합니다.</summary>
    public void Open()
    {
        Open(HChapterContext.GetSelectedChapter());
    }

    public void Open(int chapter)
    {
        _currentChapter = chapter == HChapterContext.ChapterForest
            ? HChapterContext.ChapterForest
            : HChapterContext.ChapterDungeon;
        gameObject.SetActive(true);
        EnsureChapterTabs();
        FitContentToViewport();
        Refresh();
    }

    // ── 구성 ──────────────────────────────────────────────

    private void Build(Sprite backSprite)
    {
        var titleTmp = CreateText("Title_Ranking", transform, "RANKING", 46f, HDungeonUITheme.Gold, new Vector2(0f, -22f), new Vector2(700f, 74f), _headerFont, FontStyles.Bold, 8f);
        ApplyTopHeaderRect(titleTmp.rectTransform, new Vector2(0f, -22f), new Vector2(700f, 74f));

        var overallBanner = CreateOverallBanner("Tab_Overall", "<b>종합 순위</b>", new Vector2(0f, -110f));
        _overallTabImage = overallBanner.GetComponent<Image>();

        var content = new GameObject("ContentPanel", typeof(RectTransform), typeof(Image));
        content.transform.SetParent(transform, false);
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 0.5f);
        contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.anchoredPosition = new Vector2(0f, -87f);
        contentRect.sizeDelta = new Vector2(1200f, 660f);
        HDungeonUITheme.StylePanel(content.GetComponent<Image>(), 1f);

        _subtitleLabel = CreateText("Subtitle", content.transform, OverallSubtitleText, 18f, HDungeonUITheme.Muted, new Vector2(0f, 285f), new Vector2(980f, 40f), _koreanFont);

        for (int i = 0; i < _columnHeaders.Length; i++)
        {
            _columnHeaders[i] = CreateText($"ColumnHeader_{i}", content.transform, string.Empty, 18f, HDungeonUITheme.Ember, new Vector2(ColumnX[i], 228f), new Vector2(ColumnW[i], 32f), _koreanFont, FontStyles.Bold);
            if (i == 1) _columnHeaders[i].alignment = TextAlignmentOptions.MidlineLeft;
        }

        // 스크롤뷰 구축 (Viewport + ContentSizeFitter + VerticalLayoutGroup)
        BuildScrollView(content.transform);

        _emptyText = CreateText("EmptyText", content.transform, "아직 5스테이지까지 완주한 기록이 없습니다.\n1~5층을 모두 클리어하고 첫 기록을 남겨보세요!", 24f, HDungeonUITheme.Muted, new Vector2(0f, 0f), new Vector2(880f, 120f), _koreanFont);
        _footerText = CreateText("Footer", content.transform, string.Empty, 18f, HDungeonUITheme.Gold, new Vector2(0f, -296f), new Vector2(1100f, 30f), _koreanFont);

        CreateBackButton(backSprite);
        EnsureChapterTabs();
    }

    private void EnsureChapterTabs()
    {
        if (_chapter1TabBtn == null)
        {
            var existing1 = transform.Find("Tab_Chapter1") as RectTransform;
            if (existing1 != null)
            {
                _chapter1TabBtn = existing1.GetComponent<Button>();
                _chapter1TabImg = existing1.GetComponent<Image>();
                _chapter1TabLabel = existing1.Find("Text")?.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                CreateChapterTabButton("Tab_Chapter1", "1장 · 마왕의 성탑", new Vector2(-340f, -110f), HChapterContext.ChapterDungeon, out _chapter1TabBtn, out _chapter1TabImg, out _chapter1TabLabel);
            }
        }

        if (_chapter2TabBtn == null)
        {
            var existing2 = transform.Find("Tab_Chapter2") as RectTransform;
            if (existing2 != null)
            {
                _chapter2TabBtn = existing2.GetComponent<Button>();
                _chapter2TabImg = existing2.GetComponent<Image>();
                _chapter2TabLabel = existing2.Find("Text")?.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                CreateChapterTabButton("Tab_Chapter2", "2장 · 신비의 고대숲", new Vector2(340f, -110f), HChapterContext.ChapterForest, out _chapter2TabBtn, out _chapter2TabImg, out _chapter2TabLabel);
            }
        }

        UpdateChapterTabVisuals();
    }

    private void CreateChapterTabButton(
        string name,
        string label,
        Vector2 anchoredPos,
        int chapter,
        out Button button,
        out Image image,
        out TextMeshProUGUI text)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        obj.transform.SetParent(transform, false);
        var rect = obj.GetComponent<RectTransform>();
        ApplyTopHeaderRect(rect, anchoredPos, new Vector2(280f, 54f));

        image = obj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(image, HDungeonUITheme.ButtonStyle.Secondary, 1f);
        text = CreateText("Text", obj.transform, $"<b>{label}</b>", 20f, HDungeonUITheme.TextBody, Vector2.zero, Vector2.zero, _koreanFont);
        Stretch(text.rectTransform);
        button = obj.GetComponent<Button>();
        WireButton(obj, () =>
        {
            if (_currentChapter == chapter) return;
            _currentChapter = chapter;
            Refresh();
        }, replaceExisting: true);
    }

    private void UpdateChapterTabVisuals()
    {
        ApplyChapterTabStyle(_chapter1TabImg, _chapter1TabLabel, _currentChapter == HChapterContext.ChapterDungeon);
        ApplyChapterTabStyle(_chapter2TabImg, _chapter2TabLabel, _currentChapter == HChapterContext.ChapterForest);
    }

    private static void ApplyChapterTabStyle(Image img, TextMeshProUGUI label, bool active)
    {
        if (img != null)
        {
            HDungeonUITheme.StyleButton(img, active ? HDungeonUITheme.ButtonStyle.Primary : HDungeonUITheme.ButtonStyle.Secondary, 1f);
            var hBtn = img.GetComponent<HDungeonUIButton>();
            if (hBtn != null) hBtn.SetNormalColor(img.color);
        }
        if (label != null)
        {
            label.color = active ? HDungeonUITheme.Gold : HDungeonUITheme.Muted;
        }
    }

    private void BuildScrollView(Transform parent)
    {
        var scrollObj = new GameObject("RankingScrollView", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(parent, false);
        var sRect = scrollObj.GetComponent<RectTransform>();
        sRect.anchorMin = sRect.anchorMax = new Vector2(0.5f, 0.5f);
        sRect.pivot = new Vector2(0.5f, 0.5f);
        sRect.anchoredPosition = new Vector2(0f, -32f);
        sRect.sizeDelta = new Vector2(1140f, 470f);

        _scrollRect = scrollObj.GetComponent<ScrollRect>();
        _scrollRect.horizontal = false;
        _scrollRect.vertical = true;
        _scrollRect.movementType = ScrollRect.MovementType.Clamped;
        _scrollRect.scrollSensitivity = 35f;

        var viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        viewportObj.transform.SetParent(scrollObj.transform, false);
        var vpRect = viewportObj.GetComponent<RectTransform>();
        Stretch(vpRect);
        var vpImg = viewportObj.GetComponent<Image>();
        vpImg.color = Color.clear;
        _scrollRect.viewport = vpRect;

        var contentListObj = new GameObject("ScrollContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentListObj.transform.SetParent(viewportObj.transform, false);
        _scrollContent = contentListObj.GetComponent<RectTransform>();
        _scrollContent.anchorMin = new Vector2(0f, 1f);
        _scrollContent.anchorMax = new Vector2(1f, 1f);
        _scrollContent.pivot = new Vector2(0.5f, 1f);
        _scrollContent.sizeDelta = Vector2.zero;
        _scrollRect.content = _scrollContent;

        var layout = contentListObj.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = contentListObj.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private RowSlot GetRowSlot(int index)
    {
        while (_rows.Count <= index)
        {
            _rows.Add(CreateRow(_scrollContent, _rows.Count, ColumnX, ColumnW));
        }
        return _rows[index];
    }

    private RowSlot CreateRow(Transform parent, int index, float[] columnX, float[] columnW)
    {
        var slot = new RowSlot();

        slot.root = new GameObject($"Row_{index}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        slot.root.transform.SetParent(parent, false);
        var rect = slot.root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1120f, RowHeight);

        var le = slot.root.GetComponent<LayoutElement>();
        le.preferredHeight = RowHeight;
        le.minHeight = RowHeight;

        slot.background = slot.root.GetComponent<Image>();
        if (HDungeonUITheme.RowBarSprite != null)
        {
            slot.background.sprite = HDungeonUITheme.RowBarSprite;
            slot.background.type = Image.Type.Sliced;
            slot.background.pixelsPerUnitMultiplier = 1f;
        }
        slot.background.raycastTarget = false;

        slot.rankText = CreateText("Rank", slot.root.transform, string.Empty, 21f, HDungeonUITheme.TextBody, new Vector2(columnX[0], 0f), new Vector2(columnW[0], RowHeight), _koreanFont, FontStyles.Bold);
        slot.nameText = CreateText("Name", slot.root.transform, string.Empty, 21f, HDungeonUITheme.TextBody, new Vector2(columnX[1], 0f), new Vector2(columnW[1], RowHeight), _koreanFont);
        slot.nameText.alignment = TextAlignmentOptions.MidlineLeft;
        slot.valueText = CreateText("Value", slot.root.transform, string.Empty, 21f, HDungeonUITheme.TextBody, new Vector2(columnX[2], 0f), new Vector2(columnW[2], RowHeight), _koreanFont);
        slot.extraText = CreateText("Extra", slot.root.transform, string.Empty, 19f, HDungeonUITheme.Muted, new Vector2(columnX[3], 0f), new Vector2(columnW[3], RowHeight), _koreanFont);
        return slot;
    }

    private static void ApplyTopHeaderRect(RectTransform rect, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        if (rect == null) return;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    private void FitContentToViewport()
    {
        var panelRect = transform as RectTransform;
        var contentRect = transform.Find("ContentPanel") as RectTransform;
        if (panelRect == null || contentRect == null) return;

        Canvas.ForceUpdateCanvases();
        float availW = panelRect.rect.width;
        float availH = panelRect.rect.height;
        if (availW <= 0f || availH <= 0f) return;

        float scaleX = availW < 1240f ? (availW - 40f) / 1200f : 1f;
        float scaleY = availH < 860f ? (availH - 200f) / 660f : 1f;
        float fit = Mathf.Clamp(Mathf.Min(1f, scaleX, scaleY), 0.7f, 1f);
        contentRect.localScale = Vector3.one * fit;
    }

    private GameObject CreateOverallBanner(string name, string richText, Vector2 position)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(transform, false);
        var rect = obj.GetComponent<RectTransform>();
        ApplyTopHeaderRect(rect, position, new Vector2(340f, 64f));
        var label = CreateText("Text", obj.transform, richText, 26f, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero, _koreanFont);
        Stretch(label.rectTransform);
        ConfigureOverallBanner(obj, _koreanFont);
        return obj;
    }

    private static Image ConfigureOverallBanner(GameObject bannerObj, TMP_FontAsset koreanFont)
    {
        if (bannerObj == null) return null;
        if (bannerObj.TryGetComponent<RectTransform>(out var rect))
        {
            ApplyTopHeaderRect(rect, new Vector2(0f, -110f), new Vector2(340f, 64f));
        }
        if (bannerObj.TryGetComponent<Button>(out var btn))
        {
            btn.onClick.RemoveAllListeners();
            btn.enabled = false;
        }
        if (bannerObj.TryGetComponent<HDungeonUIButton>(out var hBtn))
        {
            hBtn.enabled = false;
        }
        var img = bannerObj.GetComponent<Image>();
        if (img != null)
        {
            HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Primary, 1f);
            img.raycastTarget = false;
        }
        var label = bannerObj.transform.Find("Text")?.GetComponent<TextMeshProUGUI>();
        if (label != null)
        {
            label.text = "<b>종합 순위</b>";
            label.fontSize = 26f;
            label.color = HDungeonUITheme.Gold;
            if (koreanFont != null) label.font = koreanFont;
        }
        return img;
    }

    private void CreateBackButton(Sprite backSprite)
    {
        var obj = new GameObject("Btn_BackToTitle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        obj.transform.SetParent(transform, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -20f);
        rect.sizeDelta = new Vector2(220f, 76f);
        var image = obj.GetComponent<Image>();
        if (backSprite != null)
        {
            image.sprite = backSprite;
            image.color = Color.white;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }
        else
        {
            HDungeonUITheme.StyleButton(image, HDungeonUITheme.ButtonStyle.Secondary, 1f);
        }
        WireButton(obj, () => _onBack?.Invoke());
        var label = CreateText("Text", obj.transform, "<b><color=#FFF4D0>< 메인 화면</color></b>", 28f, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero, _koreanFont);
        Stretch(label.rectTransform);
    }

    private static void WireButton(GameObject obj, Action onClick, bool replaceExisting = false, string soundClipName = SoundClipNames.ButtonClick)
    {
        var button = obj.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        var dungeonButton = obj.GetComponent<HDungeonUIButton>();
        if (replaceExisting) button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            HSoundMng.PlayEffect(soundClipName);
            if (dungeonButton != null) dungeonButton.AnimateClick(() => onClick?.Invoke());
            else onClick?.Invoke();
        });
    }

    // ── 동작 ──────────────────────────────────────────────

    public void Refresh()
    {
        EnsureChapterTabs();
        UpdateChapterTabVisuals();
        if (_stageSelector != null) _stageSelector.SetActive(false);
        if (_overallTabImage != null) HDungeonUITheme.StyleButton(_overallTabImage, HDungeonUITheme.ButtonStyle.Primary, 1f);
        if (_subtitleLabel != null)
        {
            _subtitleLabel.gameObject.SetActive(true);
            string chTitle = HChapterContext.GetChapterTitle(_currentChapter);
            _subtitleLabel.text = $"[{chTitle}] 1~5스테이지 모두 클리어 시 종합 순위에 등록됩니다 (총 클리어 시간 순)";
        }

        RefreshOverallTab();
        ResetScrollToTop();
    }

    private void ResetScrollToTop()
    {
        if (_scrollRect != null)
        {
            _scrollRect.verticalNormalizedPosition = 1f;
            Canvas.ForceUpdateCanvases();
            _scrollRect.verticalNormalizedPosition = 1f;
        }
    }

    private void RefreshOverallTab()
    {
        SetColumnHeaders("순위", "닉네임", "클리어 층", "총 시간");

        var slice = HClearRecordBoard.GetOverallRanking(_currentChapter);
        string chapterTitle = HChapterContext.GetChapterTitle(_currentChapter);

        int used = 0;
        for (int i = 0; i < slice.top.Count; i++)
        {
            var entry = slice.top[i];
            FillRow(used++, entry.rank, entry.item.nickName, $"{entry.item.clearedCount} / {_totalStages} 층", FormatTime(entry.item.totalTime), slice.mine != null && entry.item.nickName == slice.mine.item.nickName);
        }

        AppendAround(slice, ref used, entry => $"{entry.item.clearedCount} / {_totalStages} 층", entry => FormatTime(entry.item.totalTime), entry => entry.item.nickName);
        HideRowsFrom(used);

        if (_emptyText != null)
        {
            _emptyText.text = $"아직 [{chapterTitle}] 5스테이지까지 완주한 기록이 없습니다.\n1~5층을 모두 클리어하고 첫 기록을 남겨보세요!";
            _emptyText.gameObject.SetActive(slice.totalCount == 0);
        }

        if (_footerText != null)
        {
            if (!HClearRecordBoard.HasNickName)
            {
                _footerText.text = $"지휘관 이름을 등록하고 [{chapterTitle}] 1~{_totalStages}스테이지를 클리어하면 순위에 등록됩니다";
            }
            else if (slice.mine != null)
            {
                _footerText.text = $"내 순위: <b>{slice.mine.rank}위</b>  ·  {slice.mine.item.nickName}  ·  {chapterTitle} 1~{_totalStages}층 완주  ·  총 {FormatTime(slice.mine.item.totalTime)}";
            }
            else
            {
                int clearedCount = HClearRecordBoard.GetClearedStageCount(_currentChapter, _totalStages);
                _footerText.text = clearedCount > 0
                    ? $"{HClearRecordBoard.NickName}  ·  [{chapterTitle}] 현재 {clearedCount} / {_totalStages}층 클리어 (5층까지 모두 클리어 시 순위 등록)"
                    : $"{HClearRecordBoard.NickName}  ·  [{chapterTitle}] 1~{_totalStages}스테이지까지 모두 클리어 시 종합 순위에 등록됩니다";
            }
        }
    }

    /// <summary>내가 상위 밖이면 생략 표시("···") 뒤에 내 주변 줄을 붙입니다.</summary>
    private void AppendAround<T>(HRankingSlice<T> slice, ref int used, Func<HRanked<T>, string> value, Func<HRanked<T>, string> extra, Func<HRanked<T>, string> nickName)
    {
        if (slice.around.Count == 0) return;

        FillGapRow(used++);
        foreach (var entry in slice.around)
        {
            FillRow(used++, entry.rank, nickName(entry), value(entry), extra(entry), slice.mine != null && entry.rank == slice.mine.rank && nickName(entry) == nickName(slice.mine));
        }
    }

    private void SetColumnHeaders(string rank, string name, string value, string extra)
    {
        _columnHeaders[0].text = rank;
        _columnHeaders[1].text = name;
        _columnHeaders[2].text = value;
        _columnHeaders[3].text = extra;
    }

    private void FillRow(int index, int rank, string nickName, string value, string extra, bool isMine)
    {
        var slot = GetRowSlot(index);
        slot.root.SetActive(true);
        slot.background.color = isMine ? RowMine : (index % 2 == 0 ? RowEven : RowOdd);
        slot.rankText.text = rank.ToString();
        slot.rankText.color = rank == 1 ? RankGold : rank == 2 ? RankSilver : rank == 3 ? RankBronze : HDungeonUITheme.TextBody;
        slot.nameText.text = isMine ? $"<b>{nickName}</b>  <color=#FBBF24>◀ 나</color>" : nickName;
        slot.nameText.color = isMine ? HDungeonUITheme.Gold : HDungeonUITheme.TextBody;
        slot.valueText.text = value;
        slot.valueText.color = isMine ? HDungeonUITheme.Gold : HDungeonUITheme.TextBody;
        slot.extraText.text = extra;
    }

    private void FillGapRow(int index)
    {
        var slot = GetRowSlot(index);
        slot.root.SetActive(true);
        slot.background.color = Color.clear;
        slot.rankText.text = "···";
        slot.rankText.color = HDungeonUITheme.Muted;
        slot.nameText.text = string.Empty;
        slot.valueText.text = string.Empty;
        slot.extraText.text = string.Empty;
    }

    private void HideRowsFrom(int index)
    {
        for (int i = Mathf.Max(0, index); i < _rows.Count; i++)
            _rows[i].root.SetActive(false);
    }

    private static string FormatTime(float seconds)
    {
        return $"{Mathf.FloorToInt(seconds / 60f):00}:{seconds % 60f:00.0}";
    }

    // ── 생성 헬퍼 ─────────────────────────────────────────

    private TextMeshProUGUI CreateText(string name, Transform parent, string richText, float fontSize, Color color, Vector2 position, Vector2 size, TMP_FontAsset font, FontStyles style = FontStyles.Normal, float characterSpacing = 0f)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = obj.GetComponent<TextMeshProUGUI>();
        text.text = richText;
        text.fontSize = fontSize;
        text.color = color;
        text.fontStyle = style;
        text.characterSpacing = characterSpacing;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        if (font != null) text.font = font;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
