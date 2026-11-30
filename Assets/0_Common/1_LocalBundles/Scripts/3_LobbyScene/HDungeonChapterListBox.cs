using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 스테이지 선택 하단 CircularScrollingList에서 개별 챕터 카드를 표시하는 ListBox.
/// </summary>
public class HDungeonChapterListBox : ListBox
{
    [SerializeField] private Image _backgroundImage;
    [SerializeField] private Outline _outline;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _statusText;

    private int _chapterIndex = 1;
    private string _chapterName = string.Empty;
    private string _statusLabel = string.Empty;
    private bool _isPlayable = true;
    private Color _accentColor = new Color(0.98f, 0.78f, 0.30f, 1f);
    private float _focusWeight;

    public int ChapterIndex => _chapterIndex;
    public bool IsPlayable => _isPlayable;

    protected override void OnInitialized()
    {
        CacheReferences();
        ConfigureButton();
        ApplyFocusVisual();
    }

    public void BindUIReferences(
        Image backgroundImage,
        Outline outline,
        CanvasGroup canvasGroup,
        TMP_Text titleText,
        TMP_Text statusText)
    {
        _backgroundImage = backgroundImage;
        _outline = outline;
        _canvasGroup = canvasGroup;
        _titleText = titleText;
        _statusText = statusText;
        ConfigureButton();
    }

    public void ApplyFont(TMP_FontAsset fontAsset)
    {
        if (fontAsset == null) return;
        CacheReferences();
        if (_titleText != null) _titleText.font = fontAsset;
        if (_statusText != null) _statusText.font = fontAsset;
    }

    public void ApplyPreviewState(IListContent content, float positionRatio)
    {
        UpdateDisplayContent(content);
        OnBoxMoved(positionRatio);
    }

    public override void OnBoxMoved(float positionRatio)
    {
        CacheReferences();
        // 5슬롯 순환 바 기준 좌우 인접 카드(|positionRatio|≈0.4)와 중앙(|positionRatio|≈0) 대비 계산
        _focusWeight = Mathf.Clamp01(1f - Mathf.Abs(positionRatio) / 0.36f);
        ApplyFocusVisual();
    }

    protected override void UpdateDisplayContent(IListContent content)
    {
        CacheReferences();
        if (content is not HDungeonChapterListBank.ChapterContent chapter) return;

        _chapterIndex = chapter.ChapterIndex;
        _chapterName = chapter.ChapterName;
        _statusLabel = chapter.StatusLabel;
        _isPlayable = chapter.IsPlayable;
        _accentColor = chapter.AccentColor;

        RefreshTextAndColors();
        ApplyFocusVisual();
    }

    private void CacheReferences()
    {
        if (_backgroundImage == null) _backgroundImage = GetComponent<Image>();
        if (_outline == null) _outline = GetComponent<Outline>();
        if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
        if (_titleText == null) _titleText = transform.Find("TitleText")?.GetComponent<TMP_Text>();
        if (_statusText == null) _statusText = transform.Find("StatusText")?.GetComponent<TMP_Text>();
    }

    private void ConfigureButton()
    {
        if (!TryGetComponent<Button>(out var btn)) return;
        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
    }

    private void RefreshTextAndColors()
    {
        if (_titleText != null)
        {
            string titleHex = _isPlayable ? "#FFF4D0" : "#B8BCC8";
            _titleText.text = $"<b><color={titleHex}>{_chapterIndex}. {_chapterName}</color></b>";
        }

        if (_statusText != null)
        {
            string badgeHex = _isPlayable ? "#FDE047" : "#9BA3B4";
            _statusText.text = $"<b><color={badgeHex}>{_statusLabel}</color></b>";
        }
    }

    private void ApplyFocusVisual()
    {
        bool hasSprite = _backgroundImage != null && _backgroundImage.sprite != null;
        if (_backgroundImage != null)
        {
            Color unfocused = hasSprite
                ? new Color(0.62f, 0.58f, 0.70f, 0.94f)
                : new Color(0.08f, 0.07f, 0.10f, 0.90f);
            Color focused = hasSprite
                ? (_isPlayable ? Color.white : new Color(0.86f, 0.86f, 0.94f, 1.0f))
                : (_isPlayable ? new Color(0.24f, 0.17f, 0.08f, 0.98f) : new Color(0.16f, 0.17f, 0.22f, 0.96f));
            _backgroundImage.color = Color.Lerp(unfocused, focused, _focusWeight);
        }

        if (_outline != null)
        {
            _outline.enabled = !hasSprite;
            Color unfocusedOutline = new Color(0.36f, 0.32f, 0.28f, 0.55f);
            _outline.effectColor = Color.Lerp(unfocusedOutline, _accentColor, _focusWeight);
        }

        if (_canvasGroup != null)
        {
            _canvasGroup.alpha = Mathf.Lerp(0.74f, 1.0f, _focusWeight);
        }
    }
}
