using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 인게임 화면 하단 3개 카드 슬롯 HUD.
/// 마우스 드래그 & 드롭으로 씬의 발판에 카드를 끌어다 놓거나,
/// 숫자키(1, 2, 3) 또는 클릭 후 발판을 지정하여 능력을 부여합니다.
/// </summary>
public class UICardInventoryHUD : MonoBehaviour
{
    [System.Serializable]
    public class CardSlotUI
    {
        public GameObject rootObject;
        public Image iconImage;
        public Image frameImage;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI usesText;
        public TextMeshProUGUI keyText;
        public Image cooldownOverlay;
        public TextMeshProUGUI cooldownText;
        public Button useButton;

        [HideInInspector] public CardData cardData;
        [HideInInspector] public int remainingUses;
        [HideInInspector] public float cooldownTimer;
        [HideInInspector] public CardDragDropSlot dragDropSlot;
    }

    [Header("[슬롯 3개]")]
    [SerializeField] private CardSlotUI[] _slots = new CardSlotUI[3];

    [Header("[폰트 에셋 설정 (TMP)]")]
    public TMP_FontAsset fontAsset;

    [Header("[문구 포맷 설정]")]
    public string remainingUsesFormat = "남음: {0}/{1}";
    public string infiniteUsesText = "무제한";
    public string exhaustedText = "소진";
    public string guideDefaultText = "카드를 발판으로 끌어다 놓거나 [1, 2, 3]으로 선택하세요.";
    public string guideTargetingText = "능력을 부여할 발판을 클릭하세요. (취소: 우클릭)";

    [Header("[가이드 텍스트 UI]")]
    public TextMeshProUGUI guideText;

    [Header("[카드 등급 색상]")]
    [SerializeField] private Color[] _rarityColors =
    {
        new Color(0.6f, 0.6f, 0.65f),  // Common
        new Color(0.3f, 0.65f, 1.0f),  // Rare
        new Color(0.7f, 0.4f, 0.95f),  // Epic
        new Color(1.0f, 0.75f, 0.2f),  // Legendary
    };

    // 타겟팅 모드 상태
    private int _selectedSlotForTargeting = -1;
    private PuzzleInteractableObject _targetingHoveredObj;

    // 드래그 고스트 UI
    private GameObject _dragGhostObject;
    private CanvasGroup _dragGhostCanvasGroup;
    private TextMeshProUGUI _dragGhostText;
    private Canvas _parentCanvas;
    private bool _isHoveringTarget = false;

    private Action<int, CardData> _onCardUseCallback;
    private bool _isInitialized = false;

    private void Awake()
    {
        _parentCanvas = GetComponentInParent<Canvas>();
        EnsureKoreanFont();
        InitDragGhost();
    }

    private void Start()
    {
        EnsureKoreanFont();

        if (guideText != null)
        {
            if (fontAsset != null) guideText.font = fontAsset;
            guideText.text = guideDefaultText;
        }

        CreateRetryButtons();
    }

    /// <summary>
    /// 인스펙터에 폰트가 지정되지 않았을 때 프로젝트 내 한글 SDF 폰트를 자동 로드
    /// </summary>
    public void EnsureKoreanFont()
    {
        if (fontAsset == null)
        {
            // Resources 폴더의 기본 한글 SDF 폰트 시도
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Maplestory Bold SDF");
            }
        }
    }

    private void Update()
    {
        if (!_isInitialized) return;

        HandleKeyboardInputs();
        UpdateCooldowns();
        HandleTargetingModeInput();
    }

    private void HandleKeyboardInputs()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
            ToggleTargetingMode(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
            ToggleTargetingMode(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
            ToggleTargetingMode(2);
        else if (kb.escapeKey.wasPressedThisFrame)
            CancelTargetingMode();
        else if (kb.rKey.wasPressedThisFrame)
        {
            if (GameScene.I != null)
            {
                GameScene.I.RestartStage(keepCards: true);
            }
        }
    }

    private void UpdateCooldowns()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot.cardData == null) continue;

            if (slot.cooldownTimer > 0f)
            {
                slot.cooldownTimer -= Time.deltaTime;
                if (slot.cooldownTimer <= 0f)
                {
                    slot.cooldownTimer = 0f;
                }
                UpdateSlotVisual(i);
            }
        }
    }

    /// <summary>
    /// 타겟팅 모드일 때 마우스 포인터 레이캐스트 및 좌/우클릭 처리
    /// </summary>
    private void HandleTargetingModeInput()
    {
        if (_selectedSlotForTargeting < 0) return;

        var mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 mousePos = mouse.position.ReadValue();

        // 마우스 호버 감지
        PuzzleInteractableObject hitTarget = CardDragDropSlot.FindPuzzleObjectUnderScreenPoint(mousePos);

        if (hitTarget != _targetingHoveredObj)
        {
            if (_targetingHoveredObj != null)
                _targetingHoveredObj.OnCardHoverExit();

            if (hitTarget != null)
                hitTarget.OnCardHoverEnter(GetCardData(_selectedSlotForTargeting));

            _targetingHoveredObj = hitTarget;
        }

        // 좌클릭: 능력 부여
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (hitTarget != null)
            {
                CardData card = GetCardData(_selectedSlotForTargeting);
                if (card != null)
                {
                    if (hitTarget.HasTrait)
                    {
                        ShowWarningNotice("이미 능력이 부여된 발판입니다!");
                    }
                    else if (hitTarget.ApplyCardTrait(card))
                    {
                        ConsumeCardUse(_selectedSlotForTargeting);
                        CancelTargetingMode();
                        return;
                    }
                }
            }
        }

        // 우클릭: 타겟팅 취소
        if (mouse.rightButton.wasPressedThisFrame)
        {
            CancelTargetingMode();
        }
    }

    public void ToggleTargetingMode(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Length) return;
        if (!CanUseSlot(slotIndex)) return;

        if (_selectedSlotForTargeting == slotIndex)
        {
            CancelTargetingMode();
        }
        else
        {
            _selectedSlotForTargeting = slotIndex;
            if (guideText != null)
                guideText.text = guideTargetingText;

            HighlightSelectedSlot(_selectedSlotForTargeting);
        }
    }

    public void CancelTargetingMode()
    {
        if (_targetingHoveredObj != null)
        {
            _targetingHoveredObj.OnCardHoverExit();
            _targetingHoveredObj = null;
        }

        _selectedSlotForTargeting = -1;
        if (guideText != null)
            guideText.text = guideDefaultText;

        HighlightSelectedSlot(-1);
    }

    private void HighlightSelectedSlot(int activeIndex)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].rootObject == null) continue;
            var scale = (i == activeIndex) ? Vector3.one * 1.12f : Vector3.one;
            _slots[i].rootObject.transform.localScale = scale;
        }
    }

    /// <summary>
    /// 이미 능력이 있는 발판 클릭/드롭 시 경고 메시지 일시 출력
    /// </summary>
    public void ShowWarningNotice(string message)
    {
        if (guideText != null)
        {
            StopCoroutine(nameof(WarningNoticeRoutine));
            StartCoroutine(WarningNoticeRoutine(message));
        }
    }

    private System.Collections.IEnumerator WarningNoticeRoutine(string message)
    {
        guideText.text = $"<color=#FF3333>{message}</color>";
        yield return new WaitForSeconds(2.0f);
        guideText.text = (_selectedSlotForTargeting >= 0) ? guideTargetingText : guideDefaultText;
    }

    /// <summary>
    /// 드래프트된 3장의 카드를 슬롯에 세팅합니다.
    /// </summary>
    public void SetupCards(List<CardData> selectedCards, Action<int, CardData> onUseCallback)
    {
        _onCardUseCallback = onUseCallback;
        EnsureKoreanFont();
        gameObject.SetActive(true);

        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (i < selectedCards.Count && selectedCards[i] != null)
            {
                slot.cardData = selectedCards[i];
                slot.cardData.maxUses = 1; // 무조건 1회 사용으로 엄격 제한!
                slot.remainingUses = 1;
                slot.cooldownTimer = 0f;

                int slotIndex = i;

                // 드래그 앤 드롭 컴포넌트를 rootObject 및 useButton에 부착
                GameObject targetObj = slot.useButton != null ? slot.useButton.gameObject : slot.rootObject;
                if (targetObj != null)
                {
                    var dds = targetObj.GetComponent<CardDragDropSlot>();
                    if (dds == null) dds = targetObj.AddComponent<CardDragDropSlot>();
                    dds.slotIndex = slotIndex;
                    dds.hud = this;
                    slot.dragDropSlot = dds;
                }

                if (slot.rootObject != null && slot.rootObject != targetObj)
                {
                    var rootDds = slot.rootObject.GetComponent<CardDragDropSlot>();
                    if (rootDds == null) rootDds = slot.rootObject.AddComponent<CardDragDropSlot>();
                    rootDds.slotIndex = slotIndex;
                    rootDds.hud = this;
                }

                if (slot.keyText != null)
                    slot.keyText.text = $"[{i + 1}]";

                SetSlotActive(slot, true);
                UpdateSlotVisual(i);
            }
            else
            {
                slot.cardData = null;
                SetSlotActive(slot, false);
            }
        }

        _isInitialized = true;
    }

    public bool CanUseSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Length) return false;
        var slot = _slots[slotIndex];
        if (slot.cardData == null) return false;
        if (slot.cardData.maxUses > 0 && slot.remainingUses <= 0) return false;
        if (slot.cooldownTimer > 0f) return false;
        return true;
    }

    public CardData GetCardData(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Length) return null;
        return _slots[slotIndex].cardData;
    }

    public void ConsumeCardUse(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Length) return;
        var slot = _slots[slotIndex];
        if (slot.cardData == null) return;

        if (slot.cardData.maxUses > 0)
        {
            slot.remainingUses--;
        }
        slot.cooldownTimer = slot.cardData.cooldown;

        if (_selectedSlotForTargeting == slotIndex)
        {
            CancelTargetingMode();
        }

        UpdateSlotVisual(slotIndex);
        CheckAllCardsExhausted();

        _onCardUseCallback?.Invoke(slotIndex, slot.cardData);
    }

    // [드래그 앤 드롭 이벤트 연동] ========================================

    public void OnBeginDragCard(int slotIndex, Vector2 screenPos)
    {
        CancelTargetingMode();
        var card = GetCardData(slotIndex);
        if (card == null) return;

        SetDragGhostHoverState(false);

        if (_dragGhostObject != null)
        {
            _dragGhostObject.SetActive(true);
            if (_dragGhostText != null)
            {
                _dragGhostText.text = $"[부여] {card.cardName}";
                if (fontAsset != null) _dragGhostText.font = fontAsset;
            }
            UpdateDragGhostPosition(screenPos);
        }
    }

    public void OnDragCard(int slotIndex, Vector2 screenPos)
    {
        if (_dragGhostObject != null && _dragGhostObject.activeSelf)
        {
            UpdateDragGhostPosition(screenPos);
        }
    }

    public void OnEndDragCard(int slotIndex, bool success)
    {
        SetDragGhostHoverState(false);
        if (_dragGhostObject != null)
        {
            _dragGhostObject.SetActive(false);
        }
    }

    /// <summary>
    /// 발판 위에 마우스가 올라갔을 때 드래그 UI를 80% 반투명(alpha 0.2)으로 낮추고
    /// 마우스 우하단으로 살짝 비켜나게 하여 블록과 화살표의 시야를 100% 확보합니다.
    /// </summary>
    public void SetDragGhostHoverState(bool isHovering)
    {
        _isHoveringTarget = isHovering;
        if (_dragGhostCanvasGroup != null)
        {
            _dragGhostCanvasGroup.alpha = isHovering ? 0.22f : 0.9f;
        }
    }

    private void UpdateDragGhostPosition(Vector2 screenPos)
    {
        if (_dragGhostObject == null) return;

        // 발판 호버 중일 때는 우하단(+35, -35)으로 비켜서서 화살표 시야 개방, 평상시에는 우상단(+20, +20)
        Vector2 offset = _isHoveringTarget ? new Vector2(35f, -35f) : new Vector2(20f, 20f);
        Vector2 offsetPos = screenPos + offset;

        if (_parentCanvas != null && _parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            _dragGhostObject.transform.position = offsetPos;
        }
        else if (_parentCanvas != null)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _parentCanvas.transform as RectTransform,
                offsetPos,
                _parentCanvas.worldCamera,
                out Vector2 localPoint
            );
            (_dragGhostObject.transform as RectTransform).localPosition = localPoint;
        }
    }

    private void InitDragGhost()
    {
        if (_dragGhostObject != null) return;

        _dragGhostObject = new GameObject("DragGhost_Runtime", typeof(RectTransform), typeof(CanvasGroup));
        _dragGhostObject.transform.SetParent(transform, false);

        _dragGhostCanvasGroup = _dragGhostObject.GetComponent<CanvasGroup>();
        _dragGhostCanvasGroup.blocksRaycasts = false; // UI 레이캐스트 차단 절대 방지
        _dragGhostCanvasGroup.interactable = false;
        _dragGhostCanvasGroup.alpha = 0.9f;

        var rt = _dragGhostObject.GetComponent<RectTransform>();
        // 날렵하고 컴팩트한 크기로 마우스 주변 가림 최소화
        rt.sizeDelta = new Vector2(124, 34);

        var bg = _dragGhostObject.AddComponent<Image>();
        bg.color = new Color(0.12f, 0.18f, 0.28f, 0.9f);
        bg.raycastTarget = false; // 레이캐스트 차단 방지

        var textObj = new GameObject("GhostText", typeof(RectTransform));
        textObj.transform.SetParent(_dragGhostObject.transform, false);
        _dragGhostText = textObj.AddComponent<TextMeshProUGUI>();
        _dragGhostText.raycastTarget = false;
        _dragGhostText.alignment = TextAlignmentOptions.Center;
        _dragGhostText.fontSize = 15;
        _dragGhostText.color = Color.yellow;
        if (fontAsset != null) _dragGhostText.font = fontAsset;

        var textRt = textObj.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.sizeDelta = Vector2.zero;

        _dragGhostObject.SetActive(false);
    }

    private void UpdateSlotVisual(int slotIndex)
    {
        var slot = _slots[slotIndex];
        if (slot.cardData == null)
        {
            SetSlotActive(slot, false);
            return;
        }

        bool isExhausted = slot.cardData.maxUses > 0 && slot.remainingUses <= 0;

        // [사용자 요청] 쓰면 UI에서 완전히 안 보이게 숨김 처리!
        if (isExhausted)
        {
            SetSlotActive(slot, false);
            return;
        }

        // 사용 가능한 카드는 보이도록 활성화
        SetSlotActive(slot, true);

        EnsureKoreanFont();

        if (fontAsset != null)
        {
            if (slot.nameText != null) slot.nameText.font = fontAsset;
            if (slot.usesText != null) slot.usesText.font = fontAsset;
            if (slot.keyText != null) slot.keyText.font = fontAsset;
            if (slot.cooldownText != null) slot.cooldownText.font = fontAsset;
        }

        if (slot.nameText != null)
            slot.nameText.text = slot.cardData.cardName;

        if (slot.usesText != null)
        {
            slot.usesText.text = "1회용";
        }

        if (slot.frameImage != null && _rarityColors.Length > 0)
        {
            int rIdx = Mathf.Clamp((int)slot.cardData.rarity, 0, _rarityColors.Length - 1);
            slot.frameImage.color = _rarityColors[rIdx];
        }

        if (slot.iconImage != null && slot.cardData.icon != null)
        {
            slot.iconImage.sprite = slot.cardData.icon;
            slot.iconImage.enabled = true;
        }

        bool isOnCooldown = slot.cooldownTimer > 0f;

        if (slot.cooldownOverlay != null)
        {
            slot.cooldownOverlay.gameObject.SetActive(isOnCooldown);
            if (isOnCooldown && slot.cardData.cooldown > 0f)
                slot.cooldownOverlay.fillAmount = slot.cooldownTimer / slot.cardData.cooldown;
        }

        if (slot.cooldownText != null)
        {
            if (isOnCooldown)
            {
                slot.cooldownText.gameObject.SetActive(true);
                slot.cooldownText.text = $"{slot.cooldownTimer:F1}s";
            }
            else
            {
                slot.cooldownText.gameObject.SetActive(false);
            }
        }

        // Button은 드래그를 가로채지 않도록 interactable 유지하되 이벤트는 CardDragDropSlot이 처리
        if (slot.useButton != null)
        {
            slot.useButton.interactable = !isOnCooldown;
        }
    }

    private void SetSlotActive(CardSlotUI slot, bool active)
    {
        if (slot.rootObject != null)
            slot.rootObject.SetActive(active);
        else if (slot.useButton != null)
            slot.useButton.gameObject.SetActive(active);
    }

    private void CheckAllCardsExhausted()
    {
        bool allUsed = true;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].cardData != null && _slots[i].remainingUses > 0)
            {
                allUsed = false;
                break;
            }
        }

        if (allUsed && guideText != null)
        {
            guideText.text = "<color=#A0AEC0>모든 카드 능력을 사용했습니다. (재도전: R)</color>";
        }
    }

    /// <summary>
    /// 모든 카드 슬롯의 사용 횟수와 쿨다운을 완전히 복구하고 UI를 다시 보이게 합니다.
    /// </summary>
    public void ResetAllCardUses()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot == null || slot.cardData == null) continue;

            slot.cardData.maxUses = 1; // 1회 사용 강제
            slot.remainingUses = 1;
            slot.cooldownTimer = 0f;
            SetSlotActive(slot, true); // 슬롯 다시 표시!
            UpdateSlotVisual(i);
        }
        CancelTargetingMode();

        if (guideText != null)
            guideText.text = guideDefaultText;
    }

    /// <summary>
    /// 카드 재선택 드래프트 팝업 오픈 시 기존 슬롯들을 숨기고 타겟팅 모드를 정리합니다.
    /// </summary>
    public void ClearAndHideSlots()
    {
        CancelTargetingMode();
        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot != null)
            {
                slot.cardData = null;
                SetSlotActive(slot, false);
            }
        }

        if (guideText != null)
            guideText.text = guideDefaultText;
    }

    /// <summary>
    /// 화면 우상단에 직관적인 '다시 도전(R)' 버튼을 생성합니다.
    /// </summary>
    private void CreateRetryButtons()
    {
        Transform canvasTrans = _parentCanvas != null ? _parentCanvas.transform : transform;
        if (canvasTrans.Find("RetryButtonGroup") != null) return;

        GameObject groupObj = new GameObject("RetryButtonGroup", typeof(RectTransform));
        groupObj.transform.SetParent(canvasTrans, false);

        var groupRect = groupObj.GetComponent<RectTransform>();
        groupRect.anchorMin = new Vector2(1f, 1f);
        groupRect.anchorMax = new Vector2(1f, 1f);
        groupRect.pivot = new Vector2(1f, 1f);
        groupRect.anchoredPosition = new Vector2(-25f, -25f);
        groupRect.sizeDelta = new Vector2(170f, 46f);

        var layout = groupObj.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleRight;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        // 다시 도전 (R) 버튼
        CreateSingleTopButton(groupObj.transform, "Btn_RetryStage", "<b><color=#48BB78>[재시작]</color> 다시 도전 <color=#F6E05E>(R)</color></b>",
            new Color(0.12f, 0.40f, 0.28f, 0.92f), 160f, 42f, () =>
            {
                if (GameScene.I != null)
                {
                    GameScene.I.RestartStage(keepCards: true);
                }
            });
    }

    private void CreateSingleTopButton(Transform parent, string name, string text, Color bgColor, float width, float height, Action onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(parent, false);

        var rect = btnObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);

        var img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        var btn = btnObj.GetComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        btn.colors = colors;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(btnObj.transform, false);

        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.text = text;
        tmp.fontSize = 15f;
        tmp.color = Color.white;
        if (fontAsset != null) tmp.font = fontAsset;
    }
}
