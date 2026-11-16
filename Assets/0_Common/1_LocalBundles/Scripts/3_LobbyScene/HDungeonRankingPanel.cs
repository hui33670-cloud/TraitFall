using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 랭킹 화면. 층별 순위 탭(층 선택 ◀ ▶)과 종합 순위 탭을 가진 던전 테마 패널입니다.
/// ScrollRect를 사용하여 최대 100위 및 내 주변 순위를 부드럽게 스크롤하며 확인할 수 있습니다.
/// </summary>
public class HDungeonRankingPanel : MonoBehaviour
{
    private enum E_RankingTab { Stage, Overall }

    private const float RowHeight = 44f;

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

    private TextMeshProUGUI _stageLabel;
    private GameObject _stageSelector;
    private TextMeshProUGUI _subtitleLabel;
    private TextMeshProUGUI[] _columnHeaders = new TextMeshProUGUI[4];
    private TextMeshProUGUI _emptyText;
    private TextMeshProUGUI _footerText;
    private Image _stageTabImage;
    private Image _overallTabImage;

    private E_RankingTab _tab = E_RankingTab.Stage;
    private int _stageNumber = 1;
    private int _totalStages = 5;
    private JumpMapStageDatabase _stageDatabase;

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

        var tabStage = transform.Find("Tab_Stage");
        var tabOverall = transform.Find("Tab_Overall");
        if (tabStage != null)
        {
            _stageTabImage = tabStage.GetComponent<Image>();
            WireButton(tabStage.gameObject, () => SetTab(E_RankingTab.Stage), replaceExisting: true);
        }
        if (tabOverall != null)
        {
            _overallTabImage = tabOverall.GetComponent<Image>();
            WireButton(tabOverall.gameObject, () => SetTab(E_RankingTab.Overall), replaceExisting: true);
        }

        var content = transform.Find("ContentPanel");
        if (content != null)
        {
            var contentImg = content.GetComponent<Image>();
            if (contentImg != null)
            {
                HDungeonUITheme.StylePanel(contentImg, 1f);
                var outline = content.GetComponent<Outline>();
                if (outline != null && HDungeonUITheme.PanelSprite != null) outline.enabled = false;
            }

            _stageSelector = content.Find("StageSelector")?.gameObject;
            if (_stageSelector != null)
            {
                _stageLabel = _stageSelector.transform.Find("StageLabel")?.GetComponent<TextMeshProUGUI>();
                var prevTr = _stageSelector.transform.Find("Btn_PrevStage");
                if (prevTr != null) WireButton(prevTr.gameObject, () => ChangeStage(-1), replaceExisting: true);
                var nextTr = _stageSelector.transform.Find("Btn_NextStage");
                if (nextTr != null) WireButton(nextTr.gameObject, () => ChangeStage(1), replaceExisting: true);
            }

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
    }

    /// <summary>화면을 열 때 호출합니다. 선택했던 층을 기본 층으로 보여주되, 해당 층에 기록이 없으면 기록이 있는 첫 층을 자동 표시합니다.</summary>
    public void Open()
    {
        gameObject.SetActive(true);
        _stageNumber = Mathf.Clamp(PlayerPrefs.GetInt("SelectedStage", 1), 1, _totalStages);
        if (HClearRecordBoard.GetStageRanking(_stageNumber).totalCount == 0)
        {
            for (int s = 1; s <= _totalStages; s++)
            {
                if (HClearRecordBoard.GetStageRanking(s).totalCount > 0)
                {
                    _stageNumber = s;
                    break;
                }
            }
        }
        _tab = E_RankingTab.Stage;
        Refresh();
    }

    // ── 구성 ──────────────────────────────────────────────

    private void Build(Sprite backSprite)
    {
        CreateText("Title_Ranking", transform, "RANKING", 46f, HDungeonUITheme.Gold, new Vector2(0f, 430f), new Vector2(700f, 80f), _headerFont, FontStyles.Bold, 8f);

        // 탭 버튼 모바일 최적화 확대 (300x68, 폰트 24)
        var stageTab = CreateTabButton("Tab_Stage", "<b>층별 순위</b>", new Vector2(-165f, 360f), () => SetTab(E_RankingTab.Stage));
        var overallTab = CreateTabButton("Tab_Overall", "<b>종합 순위</b>", new Vector2(165f, 360f), () => SetTab(E_RankingTab.Overall));
        _stageTabImage = stageTab.GetComponent<Image>();
        _overallTabImage = overallTab.GetComponent<Image>();

        var content = new GameObject("ContentPanel", typeof(RectTransform), typeof(Image));
        content.transform.SetParent(transform, false);
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = contentRect.anchorMax = new Vector2(0.5f, 0.5f);
        contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.anchoredPosition = new Vector2(0f, -30f);
        contentRect.sizeDelta = new Vector2(1200f, 660f);
        HDungeonUITheme.StylePanel(content.GetComponent<Image>(), 1f);

        BuildStageSelector(content.transform);
        _subtitleLabel = CreateText("Subtitle", content.transform, "전체 층 기록을 합산합니다 (클리어 층 수 → 총 시간 순)", 18f, HDungeonUITheme.Muted, new Vector2(0f, 285f), new Vector2(900f, 40f), _koreanFont);

        for (int i = 0; i < _columnHeaders.Length; i++)
        {
            _columnHeaders[i] = CreateText($"ColumnHeader_{i}", content.transform, string.Empty, 18f, HDungeonUITheme.Ember, new Vector2(ColumnX[i], 228f), new Vector2(ColumnW[i], 32f), _koreanFont, FontStyles.Bold);
            if (i == 1) _columnHeaders[i].alignment = TextAlignmentOptions.MidlineLeft;
        }

        // 스크롤뷰 구축 (Viewport + ContentSizeFitter + VerticalLayoutGroup)
        BuildScrollView(content.transform);

        _emptyText = CreateText("EmptyText", content.transform, "아직 기록이 없습니다.\n던전을 클리어하고 첫 기록을 남겨보세요!", 24f, HDungeonUITheme.Muted, new Vector2(0f, 0f), new Vector2(800f, 120f), _koreanFont);
        _footerText = CreateText("Footer", content.transform, string.Empty, 18f, HDungeonUITheme.Gold, new Vector2(0f, -296f), new Vector2(1100f, 30f), _koreanFont);

        CreateBackButton(backSprite);
    }

    private void BuildStageSelector(Transform parent)
    {
        _stageSelector = new GameObject("StageSelector", typeof(RectTransform));
        _stageSelector.transform.SetParent(parent, false);
        var rect = _stageSelector.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 285f);
        rect.sizeDelta = new Vector2(900f, 64f);

        CreateSmallButton("Btn_PrevStage", _stageSelector.transform, "<b>◀</b>", new Vector2(-330f, 0f), () => ChangeStage(-1));
        CreateSmallButton("Btn_NextStage", _stageSelector.transform, "<b>▶</b>", new Vector2(330f, 0f), () => ChangeStage(1));
        _stageLabel = CreateText("StageLabel", _stageSelector.transform, string.Empty, 28f, HDungeonUITheme.TextBody, Vector2.zero, new Vector2(520f, 56f), _koreanFont, FontStyles.Bold);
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

    private GameObject CreateTabButton(string name, string richText, Vector2 position, Action onClick)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        obj.transform.SetParent(transform, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(300f, 68f);
        HDungeonUITheme.StyleButton(obj.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Secondary, 1f);
        WireButton(obj, onClick);
        var label = CreateText("Text", obj.transform, richText, 24f, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero, _koreanFont);
        Stretch(label.rectTransform);
        return obj;
    }

    private void CreateSmallButton(string name, Transform parent, string richText, Vector2 position, Action onClick)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(92f, 64f);
        HDungeonUITheme.StyleButton(obj.GetComponent<Image>(), HDungeonUITheme.ButtonStyle.Icon, 1f);
        WireButton(obj, onClick);
        var label = CreateText("Text", obj.transform, richText, 28f, HDungeonUITheme.Gold, Vector2.zero, Vector2.zero, _koreanFont);
        Stretch(label.rectTransform);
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

    private static void WireButton(GameObject obj, Action onClick, bool replaceExisting = false)
    {
        var button = obj.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        var dungeonButton = obj.GetComponent<HDungeonUIButton>();
        if (replaceExisting) button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dungeonButton != null) dungeonButton.AnimateClick(() => onClick?.Invoke());
            else onClick?.Invoke();
        });
    }

    // ── 동작 ──────────────────────────────────────────────

    private void SetTab(E_RankingTab tab)
    {
        if (_tab == tab) return;
        _tab = tab;
        Refresh();
    }

    private void ChangeStage(int delta)
    {
        int next = Mathf.Clamp(_stageNumber + delta, 1, _totalStages);
        if (next == _stageNumber) return;
        _stageNumber = next;
        Refresh();
    }

    public void Refresh()
    {
        bool isStageTab = _tab == E_RankingTab.Stage;
        HDungeonUITheme.StyleButton(_stageTabImage, isStageTab ? HDungeonUITheme.ButtonStyle.Primary : HDungeonUITheme.ButtonStyle.Secondary, 1f);
        HDungeonUITheme.StyleButton(_overallTabImage, isStageTab ? HDungeonUITheme.ButtonStyle.Secondary : HDungeonUITheme.ButtonStyle.Primary, 1f);
        _stageSelector.SetActive(isStageTab);
        _subtitleLabel.gameObject.SetActive(!isStageTab);

        if (isStageTab) RefreshStageTab();
        else RefreshOverallTab();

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

    private void RefreshStageTab()
    {
        _stageLabel.text = GetStageDisplayName(_stageNumber);
        SetColumnHeaders("순위", "닉네임", "클리어 시간", "1위와 차이");

        var slice = HClearRecordBoard.GetStageRanking(_stageNumber);
        float bestTime = slice.top.Count > 0 ? slice.top[0].item.clearTime : 0f;

        int used = 0;
        for (int i = 0; i < slice.top.Count; i++)
            FillRow(used++, slice.top[i].rank, slice.top[i].item.nickName, FormatTime(slice.top[i].item.clearTime), FormatGap(slice.top[i].item.clearTime, bestTime, slice.top[i].rank), slice.mine != null && slice.top[i].rank == slice.mine.rank && slice.top[i].item.nickName == slice.mine.item.nickName);

        AppendAround(slice, ref used, entry => FormatTime(entry.item.clearTime), entry => FormatGap(entry.item.clearTime, bestTime, entry.rank), entry => entry.item.nickName);
        HideRowsFrom(used);

        _emptyText.gameObject.SetActive(slice.totalCount == 0);
        _footerText.text = BuildStageFooter(slice, bestTime);
    }

    private void RefreshOverallTab()
    {
        SetColumnHeaders("순위", "닉네임", "클리어 층", "총 시간");

        var slice = HClearRecordBoard.GetOverallRanking();

        int used = 0;
        for (int i = 0; i < slice.top.Count; i++)
        {
            var entry = slice.top[i];
            FillRow(used++, entry.rank, entry.item.nickName, $"{entry.item.clearedCount} / {_totalStages} 층", FormatTime(entry.item.totalTime), slice.mine != null && entry.item.nickName == slice.mine.item.nickName);
        }

        AppendAround(slice, ref used, entry => $"{entry.item.clearedCount} / {_totalStages} 층", entry => FormatTime(entry.item.totalTime), entry => entry.item.nickName);
        HideRowsFrom(used);

        _emptyText.gameObject.SetActive(slice.totalCount == 0);
        _footerText.text = slice.mine != null
            ? $"내 순위: <b>{slice.mine.rank}위</b>  ·  {slice.mine.item.nickName}  ·  {slice.mine.item.clearedCount}개 층 클리어  ·  총 {FormatTime(slice.mine.item.totalTime)}"
            : $"{HClearRecordBoard.NickName}  ·  아직 클리어한 층이 없습니다";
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

    private string BuildStageFooter(HRankingSlice<HClearRecord> slice, float bestTime)
    {
        if (slice.mine == null)
            return $"{HClearRecordBoard.NickName}  ·  이 층 기록이 아직 없습니다";

        string footer = $"내 순위: <b>{slice.mine.rank}위</b>  ·  {slice.mine.item.nickName}  ·  {FormatTime(slice.mine.item.clearTime)}";
        if (slice.mine.rank > 1)
            footer += $"  ·  1위까지 <color=#E8705A>+{slice.mine.item.clearTime - bestTime:F1}초</color>";
        return footer;
    }

    private string GetStageDisplayName(int stageNumber)
    {
        if (_stageDatabase == null) _stageDatabase = JumpMapStageDatabase.LoadOrCreateDatabase();
        var stage = _stageDatabase != null ? _stageDatabase.GetStageByNumber(stageNumber) : null;
        return stage != null && !string.IsNullOrEmpty(stage.stageName) ? stage.stageName : $"{stageNumber}층";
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

    private static string FormatGap(float time, float bestTime, int rank)
    {
        return rank <= 1 ? "—" : $"+{time - bestTime:F1}초";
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
