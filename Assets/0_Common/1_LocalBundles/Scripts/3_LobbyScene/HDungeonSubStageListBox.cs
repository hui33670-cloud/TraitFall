using System;
using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 세부 층 선택(Panel_SubStageSelect) CircularScrollingList에서 개별 층 카드(1~5층)를 표시·조작하는 ListBox.
/// - 해금된 층: 기믹 설명, 별, 최고 기록, 도전/재도전 버튼 표시
/// - 미해금 층: 봉인된 구역 안내, 별/타이머 슬롯, 하단 '잠금' 버튼 표시(클릭 시 해금 조건 토스트 출력)
/// </summary>
public class HDungeonSubStageListBox : ListBox, IPointerClickHandler
{
    [SerializeField] private Image _cardBackgroundImage;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private Image _topBadgeImage;
    [SerializeField] private TextMeshProUGUI _topBadgeText;
    [SerializeField] private GameObject _artFrameObject;
    [SerializeField] private Image _artFrameImage;
    [SerializeField] private Image _medallionImage;
    [SerializeField] private TextMeshProUGUI _floorLabelText;
    [SerializeField] private TextMeshProUGUI _descText;
    [SerializeField] private TextMeshProUGUI _starsText;
    [SerializeField] private GameObject _timerBoxObject;
    [SerializeField] private Image _timerBoxImage;
    [SerializeField] private TextMeshProUGUI _timerText;
    [SerializeField] private Button _enterButton;
    [SerializeField] private Image _enterButtonImage;
    [SerializeField] private HDungeonUIButton _enterDungeonButton;
    [SerializeField] private TextMeshProUGUI _enterButtonText;

    private int _stageNumber = 1;
    private bool _isUnlocked = true;
    private float _focusWeight = 1f;
    private Action<int> _onUnlockedEnterClicked;
    private Action<HDungeonSubStageListBox> _onLockedCardClicked;

    public int StageNumber => _stageNumber;
    public bool IsUnlocked => _isUnlocked;

    public void BindUIReferences(
        Image cardBackgroundImage,
        CanvasGroup canvasGroup,
        Image topBadgeImage,
        TextMeshProUGUI topBadgeText,
        GameObject artFrameObject,
        Image artFrameImage,
        Image medallionImage,
        TextMeshProUGUI floorLabelText,
        TextMeshProUGUI descText,
        TextMeshProUGUI starsText,
        GameObject timerBoxObject,
        Image timerBoxImage,
        TextMeshProUGUI timerText,
        Button enterButton,
        Image enterButtonImage,
        HDungeonUIButton enterDungeonButton,
        TextMeshProUGUI enterButtonText)
    {
        _cardBackgroundImage = cardBackgroundImage;
        _canvasGroup = canvasGroup;
        _topBadgeImage = topBadgeImage;
        _topBadgeText = topBadgeText;
        _artFrameObject = artFrameObject;
        _artFrameImage = artFrameImage;
        _medallionImage = medallionImage;
        _floorLabelText = floorLabelText;
        _descText = descText;
        _starsText = starsText;
        _timerBoxObject = timerBoxObject;
        _timerBoxImage = timerBoxImage;
        _timerText = timerText;
        _enterButton = enterButton;
        _enterButtonImage = enterButtonImage;
        _enterDungeonButton = enterDungeonButton;
        _enterButtonText = enterButtonText;
    }

    public void BindActionHandlers(
        Action<int> onUnlockedEnterClicked,
        Action<HDungeonSubStageListBox> onLockedCardClicked)
    {
        _onUnlockedEnterClicked = onUnlockedEnterClicked;
        _onLockedCardClicked = onLockedCardClicked;
    }

    public void ApplyFont(TMP_FontAsset fontAsset)
    {
        if (fontAsset == null) return;
        CacheReferences();
        if (_topBadgeText != null) _topBadgeText.font = fontAsset;
        if (_floorLabelText != null) _floorLabelText.font = fontAsset;
        if (_descText != null) _descText.font = fontAsset;
        if (_starsText != null) _starsText.font = fontAsset;
        if (_timerText != null) _timerText.font = fontAsset;
        if (_enterButtonText != null) _enterButtonText.font = fontAsset;
    }

    public void ApplyPreviewState(IListContent content, float positionRatio)
    {
        UpdateDisplayContent(content);
        OnBoxMoved(positionRatio);
    }

    public override void OnBoxMoved(float positionRatio)
    {
        CacheReferences();
        // 중앙(0) 카드는 또렷하게, 좌우 인접 카드는 살짝 톤을 낮춰 입체감 강조
        _focusWeight = Mathf.Clamp01(1f - Mathf.Abs(positionRatio) / 0.45f);
        if (_canvasGroup != null)
            _canvasGroup.alpha = Mathf.Lerp(0.86f, 1.0f, _focusWeight);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData == null || eventData.dragging) return;
        if (Vector2.Distance(eventData.pressPosition, eventData.position) > 15f) return;

        // 사이드 카드는 클릭 시 중앙으로 포커스 이동
        if (ScrollingList != null && ContentID != ScrollingList.GetFocusingContentID())
        {
            ScrollingList.SelectContentID(ContentID);
            return;
        }

        if (!_isUnlocked)
            _onLockedCardClicked?.Invoke(this);
    }

    protected override void OnInitialized()
    {
        CacheReferences();
        OnBoxMoved(0f);
    }

    protected override void UpdateDisplayContent(IListContent content)
    {
        CacheReferences();
        if (content is not HDungeonSubStageListBank.SubStageContent data) return;

        _stageNumber = data.stageNumber;
        _isUnlocked = data.isUnlocked;

        var headerPlateSprite = HDungeonUITheme.HeaderSprite;
        var figmaBackSprite = HDungeonUITheme.RoundBtnSprite;
        var figmaStoneSprite = HDungeonUITheme.PanelSprite;
        var figmaPrimaryBtnSprite = HDungeonUITheme.ButtonSprite(HDungeonUITheme.ButtonStyle.Primary);

        if (_cardBackgroundImage != null)
        {
            if (figmaStoneSprite != null)
            {
                _cardBackgroundImage.sprite = figmaStoneSprite;
                _cardBackgroundImage.type = Image.Type.Sliced;
                _cardBackgroundImage.pixelsPerUnitMultiplier = 1.0f;
                _cardBackgroundImage.color = _isUnlocked ? Color.white : new Color(0.60f, 0.56f, 0.62f, 0.90f);
            }
            else
            {
                _cardBackgroundImage.color = _isUnlocked
                    ? new Color(0.10f, 0.08f, 0.07f, 0.98f)
                    : new Color(0.08f, 0.07f, 0.07f, 0.92f);
            }
            _cardBackgroundImage.raycastTarget = true;
        }

        if (_topBadgeImage != null && headerPlateSprite != null)
        {
            _topBadgeImage.sprite = headerPlateSprite;
            _topBadgeImage.type = Image.Type.Sliced;
            _topBadgeImage.pixelsPerUnitMultiplier = 1.0f;
            _topBadgeImage.color = _isUnlocked ? Color.white : new Color(0.55f, 0.52f, 0.58f, 0.90f);
        }

        if (_topBadgeText != null)
        {
            string tagHex = ColorUtility.ToHtmlStringRGB(data.tagColor);
            _topBadgeText.text = $"<b><size=30><color=#FFF4D0>{data.stageName}</color></size></b>  <size=22><color=#{tagHex}>[{data.difficultyTag}]</color></size>";
            _topBadgeText.fontSize = 28f;
            _topBadgeText.alignment = TextAlignmentOptions.Center;
            _topBadgeText.raycastTarget = false;
        }

        if (_artFrameObject != null) _artFrameObject.SetActive(true);
        if (_starsText != null) _starsText.gameObject.SetActive(true);
        if (_timerBoxObject != null) _timerBoxObject.SetActive(true);

        if (_artFrameImage != null)
        {
            HDungeonUITheme.StyleInset(_artFrameImage, 1f);
            if (!_isUnlocked && HDungeonUITheme.RowBarSprite != null)
                _artFrameImage.color = new Color(0.65f, 0.60f, 0.68f, 0.78f);
        }
        if (_medallionImage != null)
        {
            if (HDungeonUITheme.MedallionSprite != null) _medallionImage.sprite = HDungeonUITheme.MedallionSprite;
            _medallionImage.color = _isUnlocked ? Color.white : new Color(0.60f, 0.56f, 0.62f, 0.85f);
        }
        if (_floorLabelText != null)
        {
            _floorLabelText.text = $"<b>{_stageNumber}F</b>";
            _floorLabelText.fontSize = 18f;
            _floorLabelText.alignment = TextAlignmentOptions.Center;
            _floorLabelText.color = _isUnlocked ? new Color(1.0f, 0.94f, 0.72f) : new Color(0.65f, 0.62f, 0.68f);
            _floorLabelText.raycastTarget = false;
        }
        if (_descText != null)
        {
            string tagHex = ColorUtility.ToHtmlStringRGB(data.tagColor);
            _descText.text = _isUnlocked
                ? $"<b><size=26><color=#{tagHex}>{data.gimmickTitle}</color></size></b>\n<size=20><color=#FFF4D0>{data.description}</color></size>"
                : "<b><size=26><color=#D1D5DB>봉인된 구역</color></size></b>\n<size=19><color=#9CA3AF>이전 층을 클리어하여\n해금할 수 있습니다.</color></size>";
            _descText.fontSize = 22f;
            _descText.lineSpacing = 4f;
            _descText.alignment = TextAlignmentOptions.Center;
            _descText.raycastTarget = false;
        }
        if (_starsText != null)
        {
            _starsText.text = $"<size=44>{HStageRecordStore.ToRichText(data.starMask)}</size>";
            _starsText.alignment = TextAlignmentOptions.Center;
            _starsText.raycastTarget = false;
        }
        if (_timerBoxImage != null) HDungeonUITheme.StyleInset(_timerBoxImage, 1f);
        if (_timerText != null)
        {
            string formattedTimer = (data.bestTime > 0.01f) ? HDungeonStageSelectHUD.FormatTime(data.bestTime) : "--:--";
            _timerText.text = data.bestTime > 0.01f
                ? $"<b><size=22><color=#FDE68A>클리어 타이머</color></size></b>\n<b><size=36><color=#FFF6D6>{formattedTimer}</color></size></b>"
                : "<b><size=22><color=#A89F91>클리어 타이머</color></size></b>\n<b><size=32><color=#777068>--:--</color></size></b>";
            _timerText.lineSpacing = 4f;
            _timerText.alignment = TextAlignmentOptions.Center;
            _timerText.raycastTarget = false;
        }

        if (_enterButton != null)
        {
            _enterButton.gameObject.SetActive(true);
            _enterButton.transition = Selectable.Transition.None;
            var nav = _enterButton.navigation;
            nav.mode = Navigation.Mode.None;
            _enterButton.navigation = nav;
            _enterButton.onClick.RemoveAllListeners();

            if (_isUnlocked)
            {
                if (_enterButtonImage != null)
                {
                    if (figmaPrimaryBtnSprite != null)
                    {
                        _enterButtonImage.sprite = figmaPrimaryBtnSprite;
                        _enterButtonImage.type = Image.Type.Sliced;
                        _enterButtonImage.pixelsPerUnitMultiplier = 1.0f;
                        _enterButtonImage.color = Color.white;
                    }
                    else
                    {
                        _enterButtonImage.color = data.isCleared
                            ? new Color(0.20f, 0.45f, 0.22f, 1f)
                            : new Color(0.58f, 0.38f, 0.10f, 1f);
                    }
                }
                if (_enterDungeonButton != null && _enterButtonImage != null)
                    _enterDungeonButton.SetNormalColor(_enterButtonImage.color);

                if (_enterButtonText != null)
                {
                    _enterButtonText.text = data.isCleared
                        ? "<b><size=34><color=#FFF4D0>재도전하기</color></size></b>"
                        : "<b><size=34><color=#FFF4D0>도전하기</color></size></b>";
                    _enterButtonText.alignment = TextAlignmentOptions.Center;
                    _enterButtonText.raycastTarget = false;
                }

                int targetStage = _stageNumber;
                _enterButton.onClick.AddListener(() =>
                {
                    if (_enterDungeonButton != null && _enterDungeonButton.WasDragRelease) return;
                    if (_enterDungeonButton != null)
                        _enterDungeonButton.AnimateClick(() => _onUnlockedEnterClicked?.Invoke(targetStage));
                    else
                        _onUnlockedEnterClicked?.Invoke(targetStage);
                });
            }
            else
            {
                if (_enterButtonImage != null)
                {
                    if (figmaBackSprite != null)
                    {
                        _enterButtonImage.sprite = figmaBackSprite;
                        _enterButtonImage.type = Image.Type.Sliced;
                        _enterButtonImage.pixelsPerUnitMultiplier = 1.0f;
                        _enterButtonImage.color = new Color(0.55f, 0.52f, 0.58f, 0.90f);
                    }
                    else
                    {
                        _enterButtonImage.color = new Color(0.18f, 0.15f, 0.13f, 0.95f);
                    }
                }
                if (_enterDungeonButton != null && _enterButtonImage != null)
                    _enterDungeonButton.SetNormalColor(_enterButtonImage.color);

                if (_enterButtonText != null)
                {
                    _enterButtonText.text = "<b><size=30><color=#78716C>잠금</color></size></b>";
                    _enterButtonText.alignment = TextAlignmentOptions.Center;
                    _enterButtonText.raycastTarget = false;
                }

                _enterButton.onClick.AddListener(() =>
                {
                    if (_enterDungeonButton != null && _enterDungeonButton.WasDragRelease) return;
                    if (_enterDungeonButton != null)
                        _enterDungeonButton.AnimateClick(() => _onLockedCardClicked?.Invoke(this));
                    else
                        _onLockedCardClicked?.Invoke(this);
                });
            }
        }
    }

    private void CacheReferences()
    {
        if (_cardBackgroundImage == null) _cardBackgroundImage = GetComponent<Image>();
        if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
        if (_topBadgeImage == null) _topBadgeImage = transform.Find("TopBadge")?.GetComponent<Image>();
        if (_topBadgeText == null) _topBadgeText = transform.Find("TopBadge/Text")?.GetComponent<TextMeshProUGUI>();
        if (_artFrameObject == null) _artFrameObject = transform.Find("ArtFrame")?.gameObject;
        if (_artFrameImage == null && _artFrameObject != null) _artFrameImage = _artFrameObject.GetComponent<Image>();
        if (_medallionImage == null) _medallionImage = transform.Find("ArtFrame/R_FloorMedallion")?.GetComponent<Image>();
        if (_floorLabelText == null) _floorLabelText = transform.Find("ArtFrame/R_FloorMedallion/FloorLabel")?.GetComponent<TextMeshProUGUI>();
        if (_descText == null) _descText = transform.Find("ArtFrame/Desc")?.GetComponent<TextMeshProUGUI>();
        if (_starsText == null) _starsText = transform.Find("Stars")?.GetComponent<TextMeshProUGUI>();
        if (_timerBoxObject == null) _timerBoxObject = transform.Find("TimerBox")?.gameObject;
        if (_timerBoxImage == null && _timerBoxObject != null) _timerBoxImage = _timerBoxObject.GetComponent<Image>();
        if (_timerText == null) _timerText = transform.Find("TimerBox/TimerText")?.GetComponent<TextMeshProUGUI>();
        if (_enterButton == null) _enterButton = transform.Find("Btn_EnterStage")?.GetComponent<Button>();
        if (_enterButtonImage == null && _enterButton != null) _enterButtonImage = _enterButton.GetComponent<Image>();
        if (_enterDungeonButton == null && _enterButton != null) _enterDungeonButton = _enterButton.GetComponent<HDungeonUIButton>();
        if (_enterButtonText == null) _enterButtonText = transform.Find("Btn_EnterStage/Text")?.GetComponent<TextMeshProUGUI>();
    }
}
