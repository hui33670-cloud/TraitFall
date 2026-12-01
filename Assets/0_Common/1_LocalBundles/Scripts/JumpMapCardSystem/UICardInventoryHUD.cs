using System;

using System.Collections.Generic;

using DG.Tweening;

using TMPro;

using UnityEngine;

using UnityEngine.EventSystems;

using UnityEngine.InputSystem;

using UnityEngine.UI;



/// <summary>

/// 인게임 화면 하단 3개 카드 슬롯 HUD.

/// 마우스로 카드를 눌러 끌어다(드래그) 씬의 발판 위에 놓으면 능력을 부여합니다.

/// 클릭만으로는(드래그 없이) 아무 동작도 하지 않습니다 — 항상 드래그 앤 드롭으로만 사용합니다.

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

        public TextMeshProUGUI descText;

        public TextMeshProUGUI usesText;

        public TextMeshProUGUI keyText;

        public Image cooldownOverlay;

        public TextMeshProUGUI cooldownText;

        public Button useButton;



        [HideInInspector] public CardData cardData;

        [HideInInspector] public int remainingUses;

        [HideInInspector] public float cooldownTimer;

        [HideInInspector] public CardDragDropSlot dragDropSlot;

        [HideInInspector] public GameObject forbiddenIcon;

    }



    [Header("[슬롯 3개]")]

    [SerializeField] private CardSlotUI[] _slots = new CardSlotUI[3];



    [Header("[카드 핸드 부채꼴 배치]")]

    [Tooltip("손에 쥔 카드처럼 슬롯들을 화면 정중앙 하단에 부채꼴로 겹쳐서 모아 배치합니다.")]

    public bool useFanLayout = true;

    [Tooltip("양 끝 슬롯이 중앙 대비 기울어지는 각도(도)")]

    public float fanRotationDegrees = 5f;

    [Tooltip("슬롯 간 가로 겹침 정도(px). 값이 작을수록 더 촘촘하게 모입니다.")]

    public float fanOverlapX = 214f;

    [Tooltip("양 끝 슬롯이 중앙보다 아래로 처지는 정도(px)")]

    public float fanArcDropY = 12f;

    [Tooltip("가운데(2번) 카드를 추가로 더 내리는 정도(px). 가운데 카드만 유독 위로 떠 보일 때 조절")]

    public float centerCardExtraDropY = 4f;

    [Tooltip("카드 핸드 전체가 화면 맨 아래로부터 떨어지는 여백(px)")]

    public float cardHandBottomMargin = 24f;



    private bool _fanLayoutApplied = false;



    [Header("[카드 비주얼 스타일링]")]

    [Tooltip("슬롯을 실제 트레이딩 카드처럼 세로형 프레임으로 재구성합니다.")]

    public bool styleAsCard = true;

    [Tooltip("카드 한 장의 크기(px). 내부 아이콘/텍스트 배치는 전부 이 값에 비례해서 자동 계산됩니다.")]

    public Vector2 cardSize = new Vector2(225f, 300f);

    [Tooltip("등급 색상 테두리 두께(px)")]

    public float cardBorderThickness = 6f;

    [Tooltip("테두리 안쪽 카드 배경색 (던전 돌 텍스처에 곱해지는 틴트 — 텍스처가 없으면 단색으로 표시)")]

    public Color cardFaceColor = new Color(0.22f, 0.17f, 0.14f, 1f);

    [Tooltip("카드 테두리·배경에 함께 쓰는 던전 돌벽 텍스처. 테두리는 등급색으로, 카드면은 cardFaceColor로 각각 틴트됩니다. 비워두면 기존처럼 단색 카드로 표시됩니다.")]

    public Sprite dungeonStoneTexture;

    [Tooltip("카드 전용 완성형 디자인 템플릿 스프라이트 (Assets/Choi/UI.png). 지정되면 슬롯 전체에 완성형 카드 이미지가 적용됩니다.")]

    public Sprite cardTemplateSprite;

    [Tooltip("아이콘 뒤에서 비치는 횃불 광원 텍스처. 비워두면 표시하지 않습니다.")]

    public Sprite torchGlowSprite;



    private bool _cardStyleApplied = false;



    [Header("[폰트 에셋 설정 (TMP)]")]

    public TMP_FontAsset fontAsset;



    [Header("[문구 포맷 설정]")]

    public string remainingUsesFormat = "남음: {0}/{1}";

    public string infiniteUsesText = "무제한";

    public string exhaustedText = "소진";

    public string guideDefaultText = "카드를 발판으로 끌어다 놓아 능력을 부여하세요.";



    [Header("[가이드 텍스트 UI]")]

    public TextMeshProUGUI guideText;



    [Header("[카드 테두리 색상 (단일 등급)]")]

    [Tooltip("등급 체제 제거로 모든 카드가 일관되게 공유하는 테두리 프레임 색상입니다 (던전 황금/브론즈).")]

    public Color cardFrameColor = new Color(0.88f, 0.65f, 0.35f, 1.0f);

    [SerializeField] private Color[] _rarityColors =

    {

        new Color(0.88f, 0.65f, 0.35f, 1.0f),

    };



    // 카드 핸드 배치 캐시 — 부채꼴 배치가 끝난 뒤 각 슬롯의 "제자리" 위치/회전을 고정값으로 저장해둠

    // (드래그/호버 연출이 여기서 얼마나 벗어났든, 항상 이 절대값으로 정확히 복귀시키기 위함)

    private RectTransform _cardHandContainer;

    private Canvas _parentCanvas;

    private Vector2[] _slotHomeAnchoredPos;

    private float[] _slotHomeRotationZ;



    // 카드 실물 드래그 상태

    [Header("[카드 드래그 연출]")]

    [Tooltip("카드를 드래그하는 동안 줄어드는 배율 (1 = 원래 크기)")]

    public float dragScale = 0.95f;



    private int _draggingSlotIndex = -1;

    private Transform _dragStartParent;

    private Canvas _tutorialDragCanvas;



    [Header("[카드 호버 연출]")]

    [Tooltip("마우스를 올렸을 때 카드가 커지는 배율")]

    public float hoverScale = 1.15f;

    [Tooltip("마우스를 올렸을 때 카드가 위로 떠오르는 정도(px)")]

    public float hoverLiftY = 32f;



    private Action<int, CardData> _onCardUseCallback;

    public static UICardInventoryHUD I { get; private set; }

    private GameObject _settingsMenuRoot;
    private int _lastMenuToggleFrame = -1;

    [Header("[스마트 퀵 캐스트 (Smart Quick Cast)]")]
    [Tooltip("우클릭 자동 블록 설치 비활성화 (직접 드래그 앤 드롭으로만 설치)")]
    public bool enableSmartQuickCast = false;
    public float smartTargetMaxDistance = 26.0f;
    private int _selectedSlotIndex = 0;
    private PuzzleInteractableObject _currentSmartTarget = null;
    private float _cooldownMultiplier = 1.0f;

    private bool _isInitialized = false;



    private void Awake()

    {

        I = this;
        _parentCanvas = GetComponentInParent<Canvas>();

        EnsureKoreanFont();



        // 인스펙터에 설정된 카드 크기/간격 값을 런타임에 덮어쓰지 않고 그대로 유지합니다.

    }



    private void Start()

    {

        EnsureKoreanFont();



        if (guideText != null)

        {

            if (fontAsset != null) guideText.font = fontAsset;

            guideText.text = guideDefaultText;

        }



        if (FindFirstObjectByType<HRenewStageHUD>() == null)
            CreateSettingsGearButton();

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



        if (dungeonStoneTexture == null)

        {

            dungeonStoneTexture = Resources.Load<Sprite>("T_DungeonStone");

        }

        if (torchGlowSprite == null)

        {

            torchGlowSprite = Resources.Load<Sprite>("T_TorchGlow");

        }

        if (cardTemplateSprite == null)

        {

            cardTemplateSprite = Resources.Load<Sprite>("UI/frame_dungeon_card");

        }

    }



    private void Update()
    {
        if (!_isInitialized) return;

        HandleKeyboardInputs();
        UpdateCooldowns();
    }



    private void HandleKeyboardInputs()
    {
        // [리뉴얼 튜토리얼] 튜토리얼 창/인트로 컷신 중에는 재시작·설정 단축키를 막는다
        if (HTutorialVideoGuide.IsTutorialActive || HDungeonStoryIntroCutscene.IsPlaying) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame && !UIMng.IsMsgBoxOpen)
            {
                ToggleSettingsMenu();
            }
        }
#if ENABLE_LEGACY_INPUT_MANAGER
        else
        {
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape) && !UIMng.IsMsgBoxOpen)
                {
                    ToggleSettingsMenu();
                }
            }
            catch (System.InvalidOperationException) { }
        }
#endif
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
    /// 이미 능력이 있는 발판 클릭/드롭 시 경고 메시지 일시 출력 (피그마 경고 토스트 우선 활용)
    /// </summary>
    public void ShowWarningNotice(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        if (HStage1InteractiveTutorial.IsActive)
        {
            HStage1InteractiveTutorial.ShowBlockedToast(message);
        }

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

        guideText.text = guideDefaultText;

    }



    /// <summary>

    /// 드래프트된 3장의 카드를 슬롯에 세팅합니다.

    /// </summary>

    public void SetupCards(List<CardData> selectedCards, Action<int, CardData> onUseCallback)

    {

        _onCardUseCallback = onUseCallback;
        _cooldownMultiplier = 1.0f;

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



        ApplyCardStyleIfNeeded();

        ApplyFanLayoutIfNeeded();



        for (int i = 0; i < _slots.Length; i++)

        {

            if (_slots[i].cardData != null)

            {

                UpdateSlotVisual(i);

            }

        }



        SetTutorialSlotDim(false);

        _isInitialized = true;

    }



    /// <summary>

    /// 슬롯 3개를 실제 트레이딩 카드처럼 세로형 프레임(등급 테두리 + 어두운 카드면 + 아이콘/이름/사용 정보 배치)으로

    /// 재구성합니다. 최초 1회만 적용됩니다.

    /// </summary>

    private void ApplyCardStyleIfNeeded()

    {

        if (!styleAsCard || _cardStyleApplied) return;

        if (_slots == null) return;



        for (int i = 0; i < _slots.Length; i++)

        {

            StyleSlotAsCard(_slots[i]);

        }



        _cardStyleApplied = true;

    }



    private void StyleSlotAsCard(CardSlotUI slot)

    {

        if (slot.rootObject == null) return;



        if (slot.frameImage != null && slot.nameText != null && slot.usesText != null)
        {
            if (slot.iconImage == null)
                slot.iconImage = slot.rootObject.transform.Find("Icon")?.GetComponent<Image>();
            if (slot.descText == null)
                slot.descText = slot.rootObject.transform.Find("Desc_TMP")?.GetComponent<TextMeshProUGUI>();
            if (slot.forbiddenIcon == null)
                slot.forbiddenIcon = slot.rootObject.transform.Find("ForbiddenIcon")?.gameObject;
            // 5_Renew 슬롯 구조(R_Medallion)가 있으면 구버전 돌카드/글로우/키 텍스트가 위를 덮지 않도록 비활성화 보장
            if (slot.rootObject.transform.Find("R_Medallion") != null)
            {
                var renewTheme = HRenewUIThemeAssets.Load();
                if (cardTemplateSprite == null && renewTheme != null && renewTheme.panelBase != null)
                {
                    cardTemplateSprite = renewTheme.panelBase;
                }
                if (renewTheme != null && renewTheme.panelBase != null && slot.frameImage.sprite != renewTheme.panelBase)
                {
                    slot.frameImage.sprite = renewTheme.panelBase;
                    slot.frameImage.type = Image.Type.Sliced;
                    slot.frameImage.color = Color.white;
                }
                var legacyFace = slot.rootObject.transform.Find("CardFaceBG");
                if (legacyFace != null) legacyFace.gameObject.SetActive(false);
                var legacyGlow = slot.rootObject.transform.Find("TorchGlow");
                if (legacyGlow != null) legacyGlow.gameObject.SetActive(false);
                var legacyKey = slot.rootObject.transform.Find("Key_TMP");
                if (legacyKey != null) legacyKey.gameObject.SetActive(false);
            }
            if (slot.descText != null)
            {
                slot.descText.margin = new Vector4(-7f, 0f, -7f, 0f);
                slot.descText.enableAutoSizing = true;
                slot.descText.fontSizeMin = Mathf.Min(slot.descText.fontSizeMin, 10f);
            }
            EnsureForbiddenIcon(slot);
            return;
        }



        var rootRect = slot.rootObject.GetComponent<RectTransform>();

        if (rootRect != null)

            rootRect.sizeDelta = cardSize;



        Sprite activeCardSprite = cardTemplateSprite != null ? cardTemplateSprite : dungeonStoneTexture;



        // 1) frameImage = 카드 본체/프레임. 전체를 채움

        if (slot.frameImage != null)

        {

            var frameRect = slot.frameImage.rectTransform;

            frameRect.anchorMin = Vector2.zero;

            frameRect.anchorMax = Vector2.one;

            frameRect.offsetMin = Vector2.zero;

            frameRect.offsetMax = Vector2.zero;

            if (activeCardSprite != null)

            {

                slot.frameImage.sprite = activeCardSprite;

                slot.frameImage.type = Image.Type.Simple;

                slot.frameImage.color = cardTemplateSprite != null ? Color.white : cardFrameColor;

            }

            frameRect.SetAsFirstSibling();

        }



        // 2) 테두리보다 한 겹 안쪽에 어두운 카드면(CardFaceBG)을 삽입

        // (cardTemplateSprite가 있을 경우 자체 디자인이 완성되어 있으므로 비활성화)

        Transform existingFace = slot.rootObject.transform.Find("CardFaceBG");

        if (cardTemplateSprite != null)

        {

            if (existingFace != null) existingFace.gameObject.SetActive(false);

        }

        else

        {

            RectTransform faceRect;

            Image faceImage;

            if (existingFace == null)

            {

                var faceObj = new GameObject("CardFaceBG", typeof(RectTransform), typeof(Image));

                faceObj.transform.SetParent(slot.rootObject.transform, false);

                faceRect = faceObj.GetComponent<RectTransform>();

                faceImage = faceObj.GetComponent<Image>();

            }

            else

            {

                faceRect = existingFace.GetComponent<RectTransform>();

                faceImage = existingFace.GetComponent<Image>();

                existingFace.gameObject.SetActive(true);

            }

            faceImage.color = cardFaceColor;

            if (dungeonStoneTexture != null)

            {

                faceImage.sprite = dungeonStoneTexture;

                faceImage.type = Image.Type.Simple;

            }

            faceRect.anchorMin = Vector2.zero;

            faceRect.anchorMax = Vector2.one;

            faceRect.offsetMin = new Vector2(cardBorderThickness, cardBorderThickness);

            faceRect.offsetMax = new Vector2(-cardBorderThickness, -cardBorderThickness);

            faceRect.SetSiblingIndex(1); // 테두리(0) 바로 위

        }



        // 2.5) 던전 횃불 광원 (cardTemplateSprite가 있을 경우 자체 광원이 있으므로 비활성화)

        Transform existingGlow = slot.rootObject.transform.Find("TorchGlow");

        if (cardTemplateSprite != null)

        {

            if (existingGlow != null) existingGlow.gameObject.SetActive(false);

        }

        else if (torchGlowSprite != null)

        {

            RectTransform glowRect;

            Image glowImage;

            if (existingGlow == null)

            {

                var glowObj = new GameObject("TorchGlow", typeof(RectTransform), typeof(Image));

                glowObj.transform.SetParent(slot.rootObject.transform, false);

                glowRect = glowObj.GetComponent<RectTransform>();

                glowImage = glowObj.GetComponent<Image>();

                glowImage.raycastTarget = false;

            }

            else

            {

                glowRect = existingGlow.GetComponent<RectTransform>();

                glowImage = existingGlow.GetComponent<Image>();

                existingGlow.gameObject.SetActive(true);

            }

            glowImage.sprite = torchGlowSprite;

            glowImage.color = new Color(1f, 1f, 1f, 0.9f);

            glowRect.anchorMin = new Vector2(0.5f, 1f);

            glowRect.anchorMax = new Vector2(0.5f, 1f);

            glowRect.pivot = new Vector2(0.5f, 1f);

            glowRect.anchoredPosition = new Vector2(0f, cardSize.y * 0.02f);

            glowRect.sizeDelta = new Vector2(cardSize.x * 1.15f, cardSize.y * 0.62f);

            glowRect.SetAsLastSibling();

        }



        // 카드 크기(cardSize)에 비례해서 내부 아이콘/텍스트 배치를 계산

        float iconSize = cardTemplateSprite != null ? cardSize.x * 0.44f : cardSize.x * 0.48f;

        float iconTopOffset = cardSize.y * 0.18f;

        float keyBadgeWidth = cardSize.x * 0.32f;

        float keyBadgeHeight = cardSize.y * 0.13f;

        float nameHeight = cardSize.y * 0.18f;

        float nameBottomOffset = cardSize.y * 0.17f;

        float usesHeight = cardSize.y * 0.13f;

        float usesBottomOffset = cardSize.y * 0.04f;

        float keyFontSize = cardSize.x * 0.13f;

        float nameFontSize = cardSize.x * 0.13f;

        float usesFontSize = cardSize.x * 0.10f;



        // 3) 아이콘 (null이면 자동 탐색 또는 생성)

        if (slot.iconImage == null && slot.rootObject != null)

        {

            Transform existingIcon = slot.rootObject.transform.Find("Icon");

            if (existingIcon != null)

            {

                slot.iconImage = existingIcon.GetComponent<Image>();

            }

            else

            {

                var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));

                iconObj.transform.SetParent(slot.rootObject.transform, false);

                slot.iconImage = iconObj.GetComponent<Image>();

            }

        }



        if (slot.iconImage != null)

        {

            var iconRect = slot.iconImage.rectTransform;

            if (cardTemplateSprite != null)

            {

                iconRect.anchorMin = new Vector2(0.5f, 0.5f);

                iconRect.anchorMax = new Vector2(0.5f, 0.5f);

                iconRect.pivot = new Vector2(0.5f, 0.5f);

                iconRect.anchoredPosition = new Vector2(0f, cardSize.y * 0.16f);

                iconRect.sizeDelta = new Vector2(cardSize.x * 0.56f, cardSize.x * 0.56f);

                slot.iconImage.preserveAspect = true;

                slot.iconImage.raycastTarget = false;

            }

            else

            {

                iconRect.anchorMin = new Vector2(0.5f, 1f);

                iconRect.anchorMax = new Vector2(0.5f, 1f);

                iconRect.pivot = new Vector2(0.5f, 1f);

                iconRect.anchoredPosition = new Vector2(0f, -iconTopOffset);

                iconRect.sizeDelta = new Vector2(iconSize, iconSize);

            }

            iconRect.SetAsLastSibling();

        }



        // 4) 카드 번호 배지([1]/[2]/[3])

        if (slot.keyText != null)

        {

            var keyRect = slot.keyText.rectTransform;

            keyRect.anchorMin = new Vector2(0f, 1f);

            keyRect.anchorMax = new Vector2(0f, 1f);

            keyRect.pivot = new Vector2(0f, 1f);

            keyRect.anchoredPosition = new Vector2(10f, -8f);

            keyRect.sizeDelta = new Vector2(30f, 22f);

            slot.keyText.alignment = TextAlignmentOptions.MidlineLeft;

            slot.keyText.fontSize = 11f;

            keyRect.SetAsLastSibling();

        }



        // 5) 카드 이름: 상단 리본 리본 영역

        if (slot.nameText != null)

        {

            var nameRect = slot.nameText.rectTransform;

            if (cardTemplateSprite != null)

            {

                nameRect.anchorMin = new Vector2(0.12f, 1f);

                nameRect.anchorMax = new Vector2(0.88f, 1f);

                nameRect.pivot = new Vector2(0.5f, 1f);

                nameRect.anchoredPosition = new Vector2(0f, -cardSize.y * 0.075f);

                nameRect.sizeDelta = new Vector2(0f, cardSize.y * 0.11f);

            }

            else

            {

                nameRect.anchorMin = new Vector2(0f, 1f);

                nameRect.anchorMax = new Vector2(1f, 1f);

                nameRect.pivot = new Vector2(0.5f, 1f);

                nameRect.anchoredPosition = new Vector2(0f, -cardSize.y * 0.11f);

                nameRect.sizeDelta = new Vector2(-20f, cardSize.y * 0.16f);

            }

            slot.nameText.alignment = TextAlignmentOptions.Center;

            slot.nameText.enableAutoSizing = true;

            slot.nameText.fontSizeMin = 10f;

            slot.nameText.fontSizeMax = nameFontSize;

            slot.nameText.fontStyle = FontStyles.Bold;

            slot.nameText.color = Color.white;

            nameRect.SetAsLastSibling();

        }



        // 5.5) 카드 효과 설명: 하단 영역

        if (slot.descText == null && slot.rootObject != null)

        {

            Transform existingDesc = slot.rootObject.transform.Find("Desc_TMP");

            if (existingDesc != null)

            {

                slot.descText = existingDesc.GetComponent<TextMeshProUGUI>();

            }

            else

            {

                var descObj = new GameObject("Desc_TMP", typeof(RectTransform), typeof(TextMeshProUGUI));

                descObj.transform.SetParent(slot.rootObject.transform, false);

                slot.descText = descObj.GetComponent<TextMeshProUGUI>();

            }

        }

        if (slot.descText != null)

        {

            if (fontAsset != null) slot.descText.font = fontAsset;

            if (slot.cardData != null) slot.descText.text = slot.cardData.GetDisplayDescription();

            var descRect = slot.descText.rectTransform;

            if (cardTemplateSprite != null)

            {

                descRect.anchorMin = new Vector2(0.12f, 0f);

                descRect.anchorMax = new Vector2(0.88f, 0f);

                descRect.pivot = new Vector2(0.5f, 0f);

                descRect.anchoredPosition = new Vector2(0f, cardSize.y * 0.10f);

                descRect.sizeDelta = new Vector2(0f, cardSize.y * 0.32f);

            }

            else

            {

                descRect.anchorMin = new Vector2(0f, 0f);

                descRect.anchorMax = new Vector2(1f, 1f);

                descRect.pivot = new Vector2(0.5f, 0.5f);

                descRect.offsetMin = new Vector2(14f, cardSize.y * 0.16f);

                descRect.offsetMax = new Vector2(-14f, -cardSize.y * 0.29f);

            }

            slot.descText.alignment = TextAlignmentOptions.Center;

            slot.descText.enableWordWrapping = true;

            slot.descText.enableAutoSizing = true;

            slot.descText.fontSizeMin = 11f;

            slot.descText.fontSizeMax = cardSize.x * 0.088f;

            slot.descText.color = new Color(0.92f, 0.94f, 0.97f, 1f);

            slot.descText.raycastTarget = false;

            descRect.SetAsLastSibling();

        }



        // 6) 사용 정보("1회용" 등): 카드 맨 아래

        if (slot.usesText != null)

        {

            var usesRect = slot.usesText.rectTransform;

            usesRect.anchorMin = new Vector2(0f, 0f);

            usesRect.anchorMax = new Vector2(1f, 0f);

            usesRect.pivot = new Vector2(0.5f, 0f);

            usesRect.anchoredPosition = new Vector2(0f, usesBottomOffset);

            usesRect.sizeDelta = new Vector2(-20f, usesHeight);

            slot.usesText.alignment = TextAlignmentOptions.Center;

            slot.usesText.enableAutoSizing = true;

            slot.usesText.fontSizeMin = 8f;

            slot.usesText.fontSizeMax = usesFontSize;

            slot.usesText.color = new Color(0.72f, 0.77f, 0.85f, 1f);

            usesRect.SetAsLastSibling();

        }



        // 7) 쿨다운 오버레이/텍스트: 카드 전체를 덮도록, 맨 앞으로

        if (slot.cooldownOverlay != null)

        {

            var cdRect = slot.cooldownOverlay.rectTransform;

            cdRect.anchorMin = Vector2.zero;

            cdRect.anchorMax = Vector2.one;

            cdRect.offsetMin = Vector2.zero;

            cdRect.offsetMax = Vector2.zero;

            cdRect.SetAsLastSibling();

        }

        if (slot.cooldownText != null)

        {

            slot.cooldownText.rectTransform.SetAsLastSibling();

        }



        // 8) 금지 표시: 드래그 중 이 카드를 놓을 수 없는 발판 위에 있을 때 카드 가운데에 뜨는 빨간 X.
        EnsureForbiddenIcon(slot);

    }

    private void EnsureForbiddenIcon(CardSlotUI slot)
    {
        if (slot == null || slot.rootObject == null) return;

        Transform existingForbidden = slot.rootObject.transform.Find("ForbiddenIcon");
        GameObject forbiddenObj;

        if (existingForbidden == null)
        {
            forbiddenObj = new GameObject("ForbiddenIcon", typeof(RectTransform));
            forbiddenObj.transform.SetParent(slot.rootObject.transform, false);

            var rootRect = slot.rootObject.GetComponent<RectTransform>();
            float width = rootRect != null && rootRect.rect.width > 10f ? rootRect.rect.width : cardSize.x;

            float badgeSize = width * 0.42f;
            var bgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            bgObj.transform.SetParent(forbiddenObj.transform, false);
            var bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0.5f, 0.5f);
            bgRect.anchorMax = new Vector2(0.5f, 0.5f);
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.sizeDelta = new Vector2(badgeSize, badgeSize);
            var bgImg = bgObj.GetComponent<Image>();
            bgImg.color = new Color(0.18f, 0.04f, 0.05f, 0.78f);
            bgImg.raycastTarget = false;

            float barLength = width * 0.34f;
            float barThickness = Mathf.Max(6f, width * 0.055f);
            Color barColor = new Color(0.95f, 0.24f, 0.24f, 0.98f);

            CreateForbiddenBar(forbiddenObj.transform, barLength, barThickness, 45f, barColor);
            CreateForbiddenBar(forbiddenObj.transform, barLength, barThickness, -45f, barColor);

            forbiddenObj.SetActive(false);
        }
        else
        {
            forbiddenObj = existingForbidden.gameObject;
        }

        var forbiddenRect = forbiddenObj.GetComponent<RectTransform>();
        forbiddenRect.anchorMin = new Vector2(0.5f, 0.5f);
        forbiddenRect.anchorMax = new Vector2(0.5f, 0.5f);
        forbiddenRect.pivot = new Vector2(0.5f, 0.5f);
        forbiddenRect.anchoredPosition = Vector2.zero;
        forbiddenRect.SetAsLastSibling();
        slot.forbiddenIcon = forbiddenObj;
    }



    private void CreateForbiddenBar(Transform parent, float length, float thickness, float rotationZ, Color color)

    {

        var barObj = new GameObject("Bar", typeof(RectTransform), typeof(Image));

        barObj.transform.SetParent(parent, false);



        var rect = barObj.GetComponent<RectTransform>();

        rect.anchorMin = new Vector2(0.5f, 0.5f);

        rect.anchorMax = new Vector2(0.5f, 0.5f);

        rect.pivot = new Vector2(0.5f, 0.5f);

        rect.sizeDelta = new Vector2(length, thickness);

        rect.localRotation = Quaternion.Euler(0f, 0f, rotationZ);



        var img = barObj.GetComponent<Image>();

        img.color = color;

        img.raycastTarget = false;

    }



    /// <summary>

    /// 슬롯 3개를 손에 쥔 카드처럼 부채꼴로 겹쳐 배치합니다. 최초 1회만 적용되며(누적 회전/이동 방지).

    /// 원래 씬에서 슬롯들이 어디에 얼마나 넓게 배치돼 있었는지와 완전히 무관하게 모이도록,

    /// 화면(캔버스) 정중앙 하단에 전용 컨테이너를 새로 만들어 슬롯들을 그 아래로 옮깁니다.

    /// </summary>

    /// <summary>

    /// 슬롯 3개를 손에 쥔 카드처럼 부채꼴로 겹쳐 배치합니다.

    /// 컨테이너 생성 및 부모 이전은 최초 1회만 하고, 실제 위치/회전 계산(RecomputeFanHomeTransforms)은

    /// 카드를 새로 세팅할 때마다 항상 다시 계산합니다 — 간격/각도 필드를 인스펙터에서 조정한 뒤에도

    /// 예전 값이 캐시된 채 남아 좌우가 고르지 않아 보이는 일이 없도록 하기 위함입니다.

    /// </summary>

    private void ApplyFanLayoutIfNeeded()

    {

        if (!useFanLayout) return;

        if (_slots == null || _slots.Length == 0) return;



        var firstRoot = _slots[0].rootObject;

        if (firstRoot == null) return;



        if (firstRoot.transform.parent != null && firstRoot.transform.parent.name == "CardHandContainer")
        {
            _cardHandContainer = firstRoot.transform.parent as RectTransform;
            if (!_fanLayoutApplied)
            {
                for (int i = 0; i < _slots.Length; i++)
                {
                    var rootObj = _slots[i].rootObject;
                    if (rootObj == null) continue;
                    var rect = rootObj.GetComponent<RectTransform>();
                    if (rect == null) continue;
                    rect.anchorMin = new Vector2(0.5f, 0f);
                    rect.anchorMax = new Vector2(0.5f, 0f);
                    rect.pivot = new Vector2(0.5f, 0f);
                }
                _fanLayoutApplied = true;
            }
            _cardHandContainer.anchoredPosition = new Vector2(0f, cardHandBottomMargin);
            RecomputeFanHomeTransforms();
            return;
        }



        if (!_fanLayoutApplied)

        {

            // 원래 부모의 자동 정렬 LayoutGroup은 더 이상 이 슬롯들을 관리하지 않으므로 비활성화

            var parentLayout = firstRoot.transform.parent != null

                ? firstRoot.transform.parent.GetComponent<LayoutGroup>()

                : null;

            if (parentLayout != null) parentLayout.enabled = false;



            Transform canvasTrans = GetSafeUIParent();

            var containerObj = new GameObject("CardHandContainer", typeof(RectTransform));

            containerObj.transform.SetParent(canvasTrans, false);

            var containerRect = containerObj.GetComponent<RectTransform>();

            containerRect.anchorMin = new Vector2(0.5f, 0f);

            containerRect.anchorMax = new Vector2(0.5f, 0f);

            containerRect.pivot = new Vector2(0.5f, 0f);

            containerRect.sizeDelta = Vector2.zero;

            _cardHandContainer = containerRect;



            for (int i = 0; i < _slots.Length; i++)

            {

                var rootObj = _slots[i].rootObject;

                if (rootObj == null) continue;



                var rect = rootObj.GetComponent<RectTransform>();

                if (rect == null) continue;



                // 원래 씬 배치가 얼마나 넓었든 무관하게, 컨테이너 아래로 옮기고 앵커를 통일

                rect.SetParent(containerRect, false);

                rect.anchorMin = new Vector2(0.5f, 0f);

                rect.anchorMax = new Vector2(0.5f, 0f);

                rect.pivot = new Vector2(0.5f, 0f);

            }



            _fanLayoutApplied = true;

        }



        _cardHandContainer.anchoredPosition = new Vector2(0f, cardHandBottomMargin);

        RecomputeFanHomeTransforms();

    }



    /// <summary>

    /// 슬롯 각각의 "제자리" 위치/회전을 현재 필드 값(fanRotationDegrees/fanOverlapX/fanArcDropY) 기준으로

    /// 다시 계산합니다. 정중앙(가운데 카드) 기준 완전히 좌우 대칭 공식이라 항상 균등한 간격/각도를 보장합니다.

    /// 지금 드래그 중인 카드는 건드리지 않고(드래그가 끝날 때 새 홈 값으로 복귀), 나머지는 즉시 반영합니다.

    /// </summary>

    private void RecomputeFanHomeTransforms()

    {

        int count = _slots.Length;

        if (count == 0) return;



        _slotHomeAnchoredPos = new Vector2[count];

        _slotHomeRotationZ = new float[count];



        float center = (count - 1) * 0.5f;



        for (int i = 0; i < count; i++)

        {

            float offsetFromCenter = i - center; // 3장 기준: -1, 0, 1 — 가운데를 축으로 정확히 좌우 대칭



            // Unity UI의 양(+) Z 회전은 반시계 방향이므로 부호를 반전해 왼쪽 슬롯이 왼쪽으로 눕도록 함

            float rotationZ = -offsetFromCenter * fanRotationDegrees;

            float dropY = -Mathf.Abs(offsetFromCenter) * fanArcDropY; // 중앙이 가장 위로 뜸

            if (Mathf.Approximately(offsetFromCenter, 0f))

                dropY -= centerCardExtraDropY; // 가운데(2번) 카드만 추가로 살짝 더 내림

            float shiftX = offsetFromCenter * fanOverlapX;



            _slotHomeAnchoredPos[i] = new Vector2(shiftX, dropY);

            _slotHomeRotationZ[i] = rotationZ;



            if (i == _draggingSlotIndex) continue; // 드래그 중인 카드는 놔두고, 드래그 종료 시 새 값으로 복귀



            var rootObj = _slots[i].rootObject;

            if (rootObj == null) continue;

            var rect = rootObj.GetComponent<RectTransform>();

            if (rect == null) continue;



            rect.DOKill();

            rect.anchoredPosition = _slotHomeAnchoredPos[i];

            rect.localRotation = Quaternion.Euler(0f, 0f, rotationZ);

        }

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

    public bool IsDraggingCard => _draggingSlotIndex >= 0;
    public int DraggingSlotIndex => _draggingSlotIndex;

    public RectTransform GetSlotRect(int slotIndex)
    {
        if (_slots == null || slotIndex < 0 || slotIndex >= _slots.Length) return null;
        var root = _slots[slotIndex].rootObject;
        return root != null ? root.GetComponent<RectTransform>() : null;
    }

    /// <summary>
    /// 호버·드래그 상태와 무관하게 슬롯의 원래 손패 기준 스크린 중심 좌표·크기·회전 각도를 반환합니다.
    /// </summary>
    public bool TryGetSlotHomeRectInfo(int slotIndex, out Vector2 centerScreenPos, out Vector2 slotSize, out float localRotationZ)
    {
        centerScreenPos = Vector2.zero;
        slotSize = cardSize;
        localRotationZ = 0f;
        if (_slots == null || slotIndex < 0 || slotIndex >= _slots.Length) return false;
        var root = _slots[slotIndex].rootObject;
        if (root == null || !root.activeInHierarchy) return false;

        var rect = root.GetComponent<RectTransform>();
        if (rect == null) return false;

        slotSize = rect.rect.size;
        if (slotSize.x < 10f || slotSize.y < 10f)
            slotSize = cardSize;

        if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>();
        Camera uiCam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? _parentCanvas.worldCamera
            : null;

        if (_cardHandContainer != null && _slotHomeAnchoredPos != null && slotIndex < _slotHomeAnchoredPos.Length)
        {
            Vector2 homePos = _slotHomeAnchoredPos[slotIndex];
            localRotationZ = _slotHomeRotationZ != null && slotIndex < _slotHomeRotationZ.Length
                ? _slotHomeRotationZ[slotIndex]
                : 0f;

            Vector2 localPivotOffset = new Vector2((0.5f - rect.pivot.x) * slotSize.x, (0.5f - rect.pivot.y) * slotSize.y);
            Vector2 rotatedOffset = Quaternion.Euler(0f, 0f, localRotationZ) * localPivotOffset;
            Vector3 worldCenter = _cardHandContainer.TransformPoint(homePos + rotatedOffset);
            centerScreenPos = RectTransformUtility.WorldToScreenPoint(uiCam, worldCenter);
            return true;
        }

        localRotationZ = rect.localEulerAngles.z;
        Vector3 fallbackWorldCenter = rect.TransformPoint(rect.rect.center);
        centerScreenPos = RectTransformUtility.WorldToScreenPoint(uiCam, fallbackWorldCenter);
        return true;
    }

    public int FindSlotIndexByEffect(E_CardEffect effect)
    {
        if (_slots == null) return -1;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].cardData != null && _slots[i].cardData.effectType == effect)
                return i;
        }
        return -1;
    }

    /// <summary>지정 특성의 미사용 카드가 슬롯에 남아 있는지 반환합니다.</summary>
    public bool HasRemainingCard(E_CardEffect effect)
    {
        if (_slots == null) return false;
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].cardData != null &&
                _slots[i].cardData.effectType == effect &&
                _slots[i].remainingUses > 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>현재 드래그 중인 카드 데이터를 반환합니다. 드래그 중이 아니면 null입니다.</summary>
    public CardData DraggingCardData
    {
        get
        {
            if (_slots == null || _draggingSlotIndex < 0 || _draggingSlotIndex >= _slots.Length)
                return null;
            var slot = _slots[_draggingSlotIndex];
            return slot.remainingUses > 0 ? slot.cardData : null;
        }
    }

    public void SetTutorialSlotDim(bool hasRestriction, int allowedSlotIndex = -1)
    {
        if (_slots == null) return;
        for (int i = 0; i < _slots.Length; i++)
        {
            var rootObj = _slots[i].rootObject;
            if (rootObj == null) continue;
            var cg = rootObj.GetComponent<CanvasGroup>();
            if (cg == null) cg = rootObj.AddComponent<CanvasGroup>();
            bool shouldDim = hasRestriction && i != allowedSlotIndex;
            cg.alpha = shouldDim ? 0.36f : 1f;
        }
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

        slot.cooldownTimer = slot.cardData.cooldown * _cooldownMultiplier;



        UpdateSlotVisual(slotIndex);

        CheckAllCardsExhausted();



        _onCardUseCallback?.Invoke(slotIndex, slot.cardData);

    }



    // [드래그 앤 드롭 이벤트 연동] ========================================



    /// <summary>

    /// 카드를 누르고 움직이기 시작하면 카드 실물이 마우스를 따라오도록, 캔버스 최상단으로 임시로 옮깁니다.

    /// (부채꼴 컨테이너 안에서는 형제 순서/앵커가 다른 카드와 얽혀 있어 자유롭게 못 움직이므로 잠시 분리)

    /// </summary>

    public void OnBeginDragCard(int slotIndex, Vector2 screenPos)

    {

        var card = GetCardData(slotIndex);

        if (card == null) return;

        if (slotIndex < 0 || slotIndex >= _slots.Length) return;



        var slot = _slots[slotIndex];

        if (slot.rootObject == null) return;



        var rect = slot.rootObject.GetComponent<RectTransform>();

        if (rect == null) return;



        rect.DOKill();



        _draggingSlotIndex = slotIndex;

        _dragStartParent = rect.parent;



        Transform dragLayer = _parentCanvas != null ? _parentCanvas.transform : transform;

        rect.SetParent(dragLayer, true);

        rect.SetAsLastSibling();

        rect.localRotation = Quaternion.identity; // 드래그 중에는 부채꼴 기울기 없이 똑바로 들고 있는 느낌으로

        rect.localScale = Vector3.one * dragScale; // 드래그 중에는 살짝 작게 줄여서 시야 확보



        UpdateDraggedCardPosition(rect, screenPos);

        if (HStage1InteractiveTutorial.IsActive && slot.rootObject != null)
        {
            if (_tutorialDragCanvas != null && _tutorialDragCanvas.gameObject != slot.rootObject)
            {
                _tutorialDragCanvas.overrideSorting = false;
                Destroy(_tutorialDragCanvas);
                _tutorialDragCanvas = null;
            }
            _tutorialDragCanvas = slot.rootObject.GetComponent<Canvas>();
            if (_tutorialDragCanvas == null)
                _tutorialDragCanvas = slot.rootObject.AddComponent<Canvas>();
            _tutorialDragCanvas.overrideSorting = true;
            _tutorialDragCanvas.sortingOrder = 65;
        }

    }



    public void OnDragCard(int slotIndex, Vector2 screenPos)

    {

        if (slotIndex != _draggingSlotIndex) return;

        if (slotIndex < 0 || slotIndex >= _slots.Length) return;



        var slot = _slots[slotIndex];

        if (slot.rootObject == null) return;



        var rect = slot.rootObject.GetComponent<RectTransform>();

        if (rect == null) return;



        UpdateDraggedCardPosition(rect, screenPos);

    }



    /// <summary>

    /// 드래그가 끝나면 카드를 원래 손패 컨테이너로 되돌립니다.

    /// 성공(능력 부여됨)했다면 이미 UpdateSlotVisual()이 슬롯을 숨긴 상태라 애니메이션 없이 즉시 원위치로만

    /// 되돌려 둡니다 — 애니메이션을 생략한다고 값 복원까지 생략하면, 다음 드래프트에서 같은 슬롯 오브젝트가

    /// 재사용될 때 드래그하다 마지막으로 있던 엉뚱한 위치/회전/크기 그대로 나타나는 버그가 생기기 때문입니다.

    /// 실패했다면 원래 자리로 DOTween으로 튕기듯 복귀시킵니다.

    /// </summary>

    public void OnEndDragCard(int slotIndex, bool success)

    {

        SetDragGhostHoverState(false);

        SetForbiddenIndicator(slotIndex, false);

        _draggingSlotIndex = -1;

        if (_tutorialDragCanvas != null)
        {
            _tutorialDragCanvas.overrideSorting = false;
            Destroy(_tutorialDragCanvas);
            _tutorialDragCanvas = null;
        }



        if (slotIndex < 0 || slotIndex >= _slots.Length) return;

        var slot = _slots[slotIndex];

        if (slot.rootObject == null) return;



        var rect = slot.rootObject.GetComponent<RectTransform>();

        if (rect == null) return;



        Transform returnParent = _dragStartParent != null ? _dragStartParent : (Transform)_cardHandContainer;

        if (returnParent != null)

        {

            rect.SetParent(returnParent, true);

        }

        rect.SetSiblingIndex(slotIndex);



        Vector2 homePos = GetSlotHomeAnchoredPos(slotIndex, rect);

        float homeRotationZ = GetSlotHomeRotationZ(slotIndex, rect);



        rect.DOKill();



        if (success)

        {

            rect.anchoredPosition = homePos;

            rect.localRotation = Quaternion.Euler(0f, 0f, homeRotationZ);

            rect.localScale = Vector3.one;

            return;

        }



        rect.DOAnchorPos(homePos, 0.28f).SetEase(Ease.OutBack);

        rect.DOLocalRotate(new Vector3(0f, 0f, homeRotationZ), 0.28f).SetEase(Ease.OutBack);

        rect.DOScale(1f, 0.28f).SetEase(Ease.OutBack);

    }



    /// <summary>

    /// 마우스를 카드 위로 올리면(드래그 중이 아닐 때) 살짝 커지고 위로 떠오르며 "선택됨" 느낌을 줍니다.

    /// </summary>

    public void OnCardHoverEnterVisual(int slotIndex)

    {

        if (slotIndex < 0 || slotIndex >= _slots.Length) return;

        if (slotIndex == _draggingSlotIndex) return; // 드래그 중인 카드는 드래그 연출이 우선

        if (!CanUseSlot(slotIndex)) return; // 쿨다운 등으로 사용 불가능한 카드는 반응하지 않음

        if (!HStage1InteractiveTutorial.CanDragCardSlot(slotIndex, out _)) return;



        var slot = _slots[slotIndex];

        if (slot.rootObject == null) return;



        var rect = slot.rootObject.GetComponent<RectTransform>();

        if (rect == null) return;



        Vector2 homePos = GetSlotHomeAnchoredPos(slotIndex, rect);



        rect.DOKill();

        rect.SetAsLastSibling(); // 겹쳐 있는 옆 카드에 가리지 않도록 맨 앞으로

        rect.DOAnchorPos(homePos + new Vector2(0f, hoverLiftY), 0.15f).SetEase(Ease.OutBack);

        rect.DOScale(hoverScale, 0.15f).SetEase(Ease.OutBack);

    }



    /// <summary>마우스가 카드에서 벗어나면 원래 자리/크기로 되돌립니다.</summary>

    public void OnCardHoverExitVisual(int slotIndex)

    {

        if (slotIndex < 0 || slotIndex >= _slots.Length) return;

        if (slotIndex == _draggingSlotIndex) return;



        var slot = _slots[slotIndex];

        if (slot.rootObject == null) return;



        var rect = slot.rootObject.GetComponent<RectTransform>();

        if (rect == null) return;



        Vector2 homePos = GetSlotHomeAnchoredPos(slotIndex, rect);



        rect.DOKill();

        rect.SetSiblingIndex(slotIndex);

        rect.DOAnchorPos(homePos, 0.15f).SetEase(Ease.OutBack);

        rect.DOScale(1f, 0.15f).SetEase(Ease.OutBack);

    }



    private Vector2 GetSlotHomeAnchoredPos(int slotIndex, RectTransform fallbackRect)

    {

        if (_slotHomeAnchoredPos != null && slotIndex >= 0 && slotIndex < _slotHomeAnchoredPos.Length)

            return _slotHomeAnchoredPos[slotIndex];

        return fallbackRect.anchoredPosition;

    }



    private float GetSlotHomeRotationZ(int slotIndex, RectTransform fallbackRect)

    {

        if (_slotHomeRotationZ != null && slotIndex >= 0 && slotIndex < _slotHomeRotationZ.Length)

            return _slotHomeRotationZ[slotIndex];

        return fallbackRect.localEulerAngles.z;

    }



    /// <summary>

    /// 발판 위에 마우스가 올라갔을 때 드래그 중인 카드를 반투명하게 낮춰 블록과 화살표의 시야를 확보합니다.

    /// </summary>

    public void SetDragGhostHoverState(bool isHovering)

    {

        if (_draggingSlotIndex < 0 || _draggingSlotIndex >= _slots.Length) return;



        var slot = _slots[_draggingSlotIndex];

        if (slot.rootObject == null) return;



        var cg = slot.rootObject.GetComponent<CanvasGroup>();

        if (cg == null) cg = slot.rootObject.AddComponent<CanvasGroup>();

        cg.alpha = isHovering ? 0.35f : 1f;

    }



    /// <summary>

    /// 드래그 중인 카드를 놓을 수 없는 발판 위에 있을 때 카드 가운데에 빨간 금지 표시(X)를 띄웁니다.

    /// (이미 능력이 있는 발판이거나, 카드 종류가 그 발판과 맞지 않는 경우 — PuzzleInteractableObject.CanAcceptCard 참고)

    /// </summary>

    public void SetForbiddenIndicator(int slotIndex, bool show)
    {
        if (slotIndex < 0 || slotIndex >= _slots.Length) return;
        if (show && _slots[slotIndex].forbiddenIcon == null)
            EnsureForbiddenIcon(_slots[slotIndex]);
        var icon = _slots[slotIndex].forbiddenIcon;
        if (icon != null)
        {
            icon.SetActive(show);
            if (show) icon.transform.SetAsLastSibling();
        }
    }



    private void UpdateDraggedCardPosition(RectTransform cardRect, Vector2 screenPos)

    {

        if (_parentCanvas == null) return;



        // 카드의 피벗은 하단 중앙(부채꼴 회전 기준)이라, 피벗이 아니라 "카드 가운데"가 커서를 따라가도록

        // 실제 화면에 보이는 절반 높이(드래그 축소 배율 반영)만큼 보정해서 내려줌

        float halfHeightLocal = cardSize.y * 0.5f * dragScale;



        if (_parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)

        {

            float halfHeightPixels = halfHeightLocal * _parentCanvas.scaleFactor;

            cardRect.position = screenPos - new Vector2(0f, halfHeightPixels);

        }

        else

        {

            RectTransformUtility.ScreenPointToLocalPointInRectangle(

                _parentCanvas.transform as RectTransform,

                screenPos,

                _parentCanvas.worldCamera,

                out Vector2 localPoint

            );

            cardRect.anchoredPosition = localPoint - new Vector2(0f, halfHeightLocal);

        }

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

            if (slot.descText != null) slot.descText.font = fontAsset;

            if (slot.usesText != null) slot.usesText.font = fontAsset;

            if (slot.keyText != null) slot.keyText.font = fontAsset;

            if (slot.cooldownText != null) slot.cooldownText.font = fontAsset;

        }



        if (slot.nameText != null)

            slot.nameText.text = slot.cardData.GetDisplayName();



        if (slot.descText != null)

            slot.descText.text = slot.cardData.GetDisplayDescription();



        if (slot.usesText != null)

        {

            slot.usesText.text = "1회용";

        }



        if (slot.frameImage != null)

        {

            slot.frameImage.color = cardTemplateSprite != null ? Color.white : cardFrameColor;

        }



        // 아이콘 컴포넌트 자동 확보

        if (slot.iconImage == null && slot.rootObject != null)

        {

            Transform existingIcon = slot.rootObject.transform.Find("Icon");

            if (existingIcon != null)

            {

                slot.iconImage = existingIcon.GetComponent<Image>();

            }

            else

            {

                var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));

                iconObj.transform.SetParent(slot.rootObject.transform, false);

                slot.iconImage = iconObj.GetComponent<Image>();

                var iconRect = slot.iconImage.rectTransform;

                iconRect.anchorMin = new Vector2(0.5f, 0.5f);

                iconRect.anchorMax = new Vector2(0.5f, 0.5f);

                iconRect.pivot = new Vector2(0.5f, 0.5f);

                iconRect.anchoredPosition = new Vector2(0f, cardSize.y * 0.16f);

                iconRect.sizeDelta = new Vector2(cardSize.x * 0.56f, cardSize.x * 0.56f);

                slot.iconImage.preserveAspect = true;

                slot.iconImage.raycastTarget = false;

            }

        }



        // 아이콘 스프라이트 자동 로드

        if (slot.cardData.icon == null && !string.IsNullOrEmpty(slot.cardData.cardId))

        {

            slot.cardData.icon = CardData.LoadCardIcon(slot.cardData.cardId);

        }

        if (slot.cardData.icon == null && !string.IsNullOrEmpty(slot.cardData.cardName))

        {

            slot.cardData.icon = CardData.LoadCardIcon(slot.cardData.cardName);

        }



        if (slot.iconImage != null)

        {

            if (slot.cardData.icon != null)

            {

                slot.iconImage.sprite = slot.cardData.icon;

                slot.iconImage.color = Color.white;

                slot.iconImage.preserveAspect = true;

                slot.iconImage.enabled = true;

            }

            else

            {

                slot.iconImage.enabled = false;

            }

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

            guideText.text = "<color=#A0AEC0>모든 카드 능력을 사용했습니다.</color>";

        }

    }



    /// <summary>

    /// 모든 카드 슬롯의 사용 횟수와 쿨다운을 완전히 복구하고 UI를 다시 보이게 합니다.

    /// </summary>

    public void ResetAllCardUses()

    {
        _cooldownMultiplier = 1.0f;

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



        if (guideText != null)

            guideText.text = guideDefaultText;

    }

    /// <summary>
    /// 성소 크리스탈 강화 단계에 따라 카드 재사용 쿨타임 배율을 설정합니다.
    /// </summary>
    public void SetCooldownMultiplier(float mult)
    {
        _cooldownMultiplier = Mathf.Clamp(mult, 0.25f, 1.0f);
    }

    /// <summary>
    /// 체크포인트 돌파 또는 크리스탈 3단계 각성 시 쿨타임을 즉시 초기화하고, 소모된 카드 1장을 보너스 재충전합니다.
    /// </summary>
    public void ResetAllCooldowns()
    {
        if (_slots == null) return;

        for (int i = 0; i < _slots.Length; i++)
        {
            var slot = _slots[i];
            if (slot == null || slot.cardData == null) continue;

            slot.cooldownTimer = 0f;
            UpdateSlotVisual(i);
        }
    }



    /// <summary>

    /// 카드 재선택 드래프트 팝업 오픈 시 기존 슬롯들을 숨깁니다.

    /// </summary>

    public void ClearAndHideSlots()

    {

        // 카드를 드래그하던 도중(예: 마우스를 든 채로 R키 재시작) 호출된 경우,

        // 카드가 CardHandContainer 밖(캔버스 최상단)에 낀 채로 숨겨지지 않도록 드래그를 먼저 안전하게 종료

        if (_draggingSlotIndex >= 0)

        {

            OnEndDragCard(_draggingSlotIndex, success: false);

        }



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

    private Transform GetSafeUIParent()
    {
        if (_parentCanvas == null)
            _parentCanvas = GetComponentInParent<Canvas>();
        Transform canvasTrans = _parentCanvas != null ? _parentCanvas.transform : transform;
        if (_parentCanvas != null)
        {
            var safeArea = _parentCanvas.transform.Find("UIRoot/SafeAreaPanel") ?? _parentCanvas.transform.Find("SafeAreaPanel");
            if (safeArea != null)
            {
                var saComp = safeArea.GetComponent<Crystal.SafeArea>();
                if (saComp == null) saComp = safeArea.gameObject.AddComponent<Crystal.SafeArea>();
                saComp.enabled = true;
                // 카드 핸드 / 톱니바퀴 / 재도전 버튼은 항상 떠 있는 고정 UI → FixedField
                var fixedField = UIMng.GetField(E_UIField.Fixed);
                return fixedField != null ? fixedField : safeArea;
            }
        }
        return canvasTrans;
    }

private void OnDestroy()
    {
        if (I == this) I = null;
        StopAllCoroutines();
        if (_pooledProjectileOrb != null)
        {
            Destroy(_pooledProjectileOrb);
            _pooledProjectileOrb = null;
        }
        if (_tutorialDragCanvas != null)
        {
            _tutorialDragCanvas.overrideSorting = false;
            Destroy(_tutorialDragCanvas);
            _tutorialDragCanvas = null;
        }
    }

    /// <summary>
    /// 화면 우상단에 톱니바퀴 모양의 설정/메뉴 아이콘 버튼을 생성하고 분리된 이전 버튼들을 통합/정리합니다.
    /// </summary>
    public void CreateSettingsGearButton()
    {
        Transform canvasTrans = GetSafeUIParent();
        if (canvasTrans == null) return;

        // 기존 분리형 버튼 그룹(재시작 / 타이틀 나가기)이 있다면 정리하여 통합
        var oldGroup = canvasTrans.Find("RetryButtonGroup");
        if (oldGroup != null) Destroy(oldGroup.gameObject);

        var existingBtn = canvasTrans.Find("Btn_SettingsGear");
        if (existingBtn != null)
        {
            // FixedField에 배치된 프리팹(HUD_SettingsGear)이면 클릭 이벤트만 연결하고 재도전 버튼은 숨김
            WireSettingsGearButton(existingBtn.GetComponent<Button>());
            var oldRetryBtn = canvasTrans.Find("Btn_RetryStage");
            if (oldRetryBtn != null) oldRetryBtn.gameObject.SetActive(false);
            EnsureSettingsMenuModal();
            return;
        }

        GameObject btnObj = new GameObject("Btn_SettingsGear", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(canvasTrans, false);

        var rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-24f, -20f);
        rect.sizeDelta = new Vector2(76f, 76f);

        var img = btnObj.GetComponent<Image>();
        var btn = btnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(img, HDungeonUITheme.ButtonStyle.Icon, 1.4f);
        btn.onClick.AddListener(() =>
        {
            if (HDungeonSettingsModal.IsOpen || HRenewSettingsModal.IsOpen)
            {
                HSoundMng.PlayButtonClick();
            }
            ToggleSettingsMenu();
        });

        // 톱니바퀴 아이콘 스프라이트 적용
        Sprite gearSprite = Resources.Load<Sprite>("UI/icon_gear_settings");
        if (gearSprite != null)
        {
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(btnObj.transform, false);

            var iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(44f, 44f);

            var iconImg = iconObj.GetComponent<Image>();
            iconImg.sprite = gearSprite;
            iconImg.color = HDungeonUITheme.Gold;
            iconImg.raycastTarget = false;
        }
        else
        {
            // 폴백: 톱니바퀴 텍스트 심볼
            GameObject textObj = new GameObject("IconText", typeof(RectTransform));
            textObj.transform.SetParent(btnObj.transform, false);
            var textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            var tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = "⚙";
            tmp.fontSize = 30f;
            tmp.color = HDungeonUITheme.Gold;
            if (fontAsset != null) tmp.font = fontAsset;
        }

        var existingRetryBtn = canvasTrans.Find("Btn_RetryStage");
        if (existingRetryBtn != null)
        {
            existingRetryBtn.gameObject.SetActive(false);
        }

        // 인게임 메뉴 모달 선행 준비
        EnsureSettingsMenuModal();
    }

    private void WireSettingsGearButton(Button button)
    {
        if (button == null) return;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            if (HDungeonSettingsModal.IsOpen || HRenewSettingsModal.IsOpen)
            {
                HSoundMng.PlayButtonClick();
            }
            ToggleSettingsMenu();
        });
    }

    private void WireRetryStageButton(Transform retry)
    {
        if (retry == null) return;
        var button = retry.GetComponent<Button>();
        if (button == null) return;
        var dButton = retry.GetComponent<HDungeonUIButton>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            System.Action restart = () =>
            {
                if (GameScene.I != null) GameScene.I.RestartStage(keepCards: true);
            };
            if (dButton != null) dButton.AnimateClick(() => restart());
            else restart();
        });
    }

    /// <summary>
    /// 정갈하고 심플한 인게임 일시정지/설정 메뉴 모달을 준비합니다.
    /// </summary>
    public void EnsureSettingsMenuModal()
    {
        Transform canvasTrans = GetSafeUIParent();
        if (canvasTrans == null) return;

        if (_settingsMenuRoot != null) return;
        var existingModal = canvasTrans.Find("SettingsMenuModal");
        if (existingModal != null)
        {
            _settingsMenuRoot = existingModal.gameObject;
            return;
        }

        // 전체 화면 딤(Dim) 배경 (후방 입력 차단, 배경 클릭으로 닫히지 않음)
        // 톱니바퀴(고정 UI)에서 여는 세부 UI → NormalField 0
        var menuField = UIMng.GetField(E_UIField.Normal0);
        _settingsMenuRoot = new GameObject("SettingsMenuModal", typeof(RectTransform), typeof(Image));
        _settingsMenuRoot.transform.SetParent(menuField != null ? menuField : canvasTrans, false);

        var modalRect = _settingsMenuRoot.GetComponent<RectTransform>();
        modalRect.anchorMin = Vector2.zero;
        modalRect.anchorMax = Vector2.one;
        modalRect.offsetMin = Vector2.zero;
        modalRect.offsetMax = Vector2.zero;

        var modalBg = _settingsMenuRoot.GetComponent<Image>();
        HDungeonUITheme.StyleDim(modalBg);
        modalBg.raycastTarget = true;
        if (menuField != null && _settingsMenuRoot.GetComponent<HRenewFullScreenRect>() == null)
        {
            _settingsMenuRoot.AddComponent<HRenewFullScreenRect>();
        }

        // 중앙 메뉴 윈도우 패널
        GameObject windowObj = new GameObject("MenuWindow", typeof(RectTransform), typeof(Image));
        windowObj.transform.SetParent(_settingsMenuRoot.transform, false);

        var windowRect = windowObj.GetComponent<RectTransform>();
        windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.anchoredPosition = Vector2.zero;
        windowRect.sizeDelta = new Vector2(460f, 380f);

        var windowImg = windowObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(windowImg, 1.4f);
        windowImg.raycastTarget = true;

        // 상단 청동 헤더 띠 (닫기 X 버튼과 겹치지 않도록 우측 여백 분리)
        GameObject headerBand = new GameObject("HeaderBand", typeof(RectTransform), typeof(Image));
        headerBand.transform.SetParent(windowObj.transform, false);
        var headerRect = headerBand.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.offsetMin = new Vector2(24f, -72f);
        headerRect.offsetMax = new Vector2(-78f, -16f);
        var headerImg = headerBand.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(headerImg);
        headerImg.raycastTarget = false;

        // 모달 타이틀 (HeaderBand 중앙 정렬)
        GameObject titleObj = new GameObject("TitleText", typeof(RectTransform));
        titleObj.transform.SetParent(headerBand.transform, false);
        var titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = Vector2.zero;
        titleRect.anchorMax = Vector2.one;
        titleRect.offsetMin = new Vector2(24f, 0f);
        titleRect.offsetMax = new Vector2(-24f, 0f);

        var titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.text = "<b>메뉴</b>";
        titleTmp.fontSize = 23f;
        titleTmp.characterSpacing = 4f;
        titleTmp.color = HDungeonUITheme.Gold;
        if (fontAsset != null) titleTmp.font = fontAsset;

        // 닫기 X 버튼
        GameObject closeBtnObj = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button));
        closeBtnObj.transform.SetParent(windowObj.transform, false);
        var closeRect = closeBtnObj.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-22f, -18f);
        closeRect.sizeDelta = new Vector2(52f, 52f);

        var closeImg = closeBtnObj.GetComponent<Image>();
        HDungeonUITheme.StyleButton(closeImg, HDungeonUITheme.ButtonStyle.Icon, 2f);

        var closeBtn = closeBtnObj.GetComponent<Button>();
        closeBtn.onClick.AddListener(() => { HSoundMng.PlayButtonClick(); CloseSettingsMenu(); });

        GameObject closeTextObj = new GameObject("Text", typeof(RectTransform));
        closeTextObj.transform.SetParent(closeBtnObj.transform, false);
        var closeTextRect = closeTextObj.GetComponent<RectTransform>();
        closeTextRect.anchorMin = Vector2.zero;
        closeTextRect.anchorMax = Vector2.one;
        closeTextRect.offsetMin = Vector2.zero;
        closeTextRect.offsetMax = Vector2.zero;

        var closeTmp = closeTextObj.AddComponent<TextMeshProUGUI>();
        closeTmp.alignment = TextAlignmentOptions.Center;
        closeTmp.text = "<b>X</b>";
        closeTmp.fontSize = 22f;
        closeTmp.color = HDungeonUITheme.Gold;
        closeTmp.raycastTarget = false;
        if (fontAsset != null) closeTmp.font = fontAsset;

        // 3개 메뉴 버튼 컨테이너 (수직 정렬)
        GameObject btnGroupObj = new GameObject("ButtonGroup", typeof(RectTransform));
        btnGroupObj.transform.SetParent(windowObj.transform, false);
        var btnGroupRect = btnGroupObj.GetComponent<RectTransform>();
        btnGroupRect.anchorMin = new Vector2(0.5f, 0.5f);
        btnGroupRect.anchorMax = new Vector2(0.5f, 0.5f);
        btnGroupRect.pivot = new Vector2(0.5f, 0.5f);
        btnGroupRect.anchoredPosition = new Vector2(0f, -34f);
        btnGroupRect.sizeDelta = new Vector2(360f, 140f);

        var vLayout = btnGroupObj.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing = 12f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = true;
        vLayout.childControlHeight = true;
        vLayout.childForceExpandWidth = true;
        vLayout.childForceExpandHeight = false;

        // 1. 계속하기
        CreateMenuActionButton(btnGroupObj.transform, "Btn_Resume", "<b><color=#FFF4D0>계속하기</color></b>",
            HDungeonUITheme.ButtonStyle.Primary, () =>
            {
                CloseSettingsMenu();
            });

        // 3. 타이틀로 (ESC)
        CreateMenuActionButton(btnGroupObj.transform, "Btn_ToTitle", "<b><color=#E8705A>타이틀로</color> <color=#A8977E>(ESC)</color></b>",
            HDungeonUITheme.ButtonStyle.Danger, () =>
            {
                // 진행 중 기록이 사라지므로 메시지 박스로 확인
                System.Action exit = () =>
                {
                    CloseSettingsMenu();
                    ExitToTitle();
                };
                if (!UIMng.ShowConfirm("타이틀로 나갈까요?\n\n이번 도전의 시간과 추락 기록은 저장되지 않습니다.", exit, confirmLabel: "나가기"))
                    exit();
            });

        _settingsMenuRoot.SetActive(false);
    }

    private void CreateMenuActionButton(Transform parent, string name, string text, HDungeonUITheme.ButtonStyle style, Action onClick)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent, false);

        var layoutElement = btnObj.GetComponent<LayoutElement>();
        layoutElement.preferredHeight = 56f;
        layoutElement.flexibleWidth = 1f;

        var img = btnObj.GetComponent<Image>();
        var btn = btnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(img, style, 1.4f);
        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            onClick?.Invoke();
        });

        GameObject textObj = new GameObject("Text", typeof(RectTransform));
        textObj.transform.SetParent(btnObj.transform, false);
        var textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        var tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.text = text;
        tmp.fontSize = 18.5f;
        tmp.color = Color.white;
        if (fontAsset != null) tmp.font = fontAsset;
    }

    public void ToggleSettingsMenu()
    {
        if (Time.frameCount == _lastMenuToggleFrame) return;
        _lastMenuToggleFrame = Time.frameCount;

        if (HDungeonSettingsModal.IsOpen || HRenewSettingsModal.IsOpen)
        {
            CloseSettingsMenu();
        }
        else
        {
            OpenSettingsMenu();
        }
    }

    public void OpenSettingsMenu()
    {
        // [리뉴얼 UI] 씬에 PF_R_SettingsModal(HRenewSettingsModal)이 있으면 그 창을 열고, 없으면 기존 창을 엽니다
        bool isRenewOpened = HRenewSettingsModal.Open(
            onResume: () => CloseSettingsMenu(),
            onRestart: null,
            onExitToTitle: () =>
            {
                CloseSettingsMenu();
                ExitToTitle();
            });
        if (isRenewOpened) return;

        HDungeonSettingsModal.Open(
            isGameScene: true,
            onResume: () => CloseSettingsMenu(),
            onRestart: null,
            onExitToTitle: () =>
            {
                CloseSettingsMenu();
                ExitToTitle();
            }
        );
    }

    public void CloseSettingsMenu()
    {
        // [리뉴얼 UI] 리뉴얼 창이 열려 있으면 그 창을, 아니면 기존 창을 닫습니다
        if (HRenewSettingsModal.IsOpen)
        {
            HRenewSettingsModal.Close();
            return;
        }
        HDungeonSettingsModal.Close();
    }

    public void ExitToTitle()
    {
        if (GameScene.I != null)
        {
            GameScene.I.GotoLobbySceneBtn();
        }
        else
        {
            HSceneLoadingOverlay.LoadScene("3_LobbyScene");
        }
    }

    /// <summary>
    /// 원터치 퀵캐스트용 활성 카드 슬롯을 선택합니다.
    /// </summary>
    public void SelectSlot(int index)
    {
        if (index < 0 || index >= _slots.Length) return;
        _selectedSlotIndex = index;

        for (int i = 0; i < _slots.Length; i++)
        {
            if (i == _selectedSlotIndex)
            {
                OnCardHoverEnterVisual(i);
            }
            else
            {
                OnCardHoverExitVisual(i);
            }
        }
    }

    /// <summary>
    /// 플레이어 전방 시야 및 마우스 커서를 실시간 추적하여 최적의 스마트 타겟 발판을 감지하고 하이라이트합니다.
    /// </summary>
    private void UpdateSmartTargeting()
    {
        if (_settingsMenuRoot != null && _settingsMenuRoot.activeSelf)
        {
            ClearSmartTarget();
            return;
        }

        CardData card = GetCardData(_selectedSlotIndex);
        if (card == null || !CanUseSlot(_selectedSlotIndex))
        {
            // 다른 사용 가능한 슬롯 자동 탐색
            for (int i = 0; i < _slots.Length; i++)
            {
                if (CanUseSlot(i))
                {
                    card = GetCardData(i);
                    break;
                }
            }
        }

        if (card == null)
        {
            ClearSmartTarget();
            return;
        }

        // [유저 요청]: 어디에 설치할지 자동 표시/자동 타겟팅 하이라이트 완전 제거
        ClearSmartTarget();
    }

    private void ClearSmartTarget()
    {
        if (_currentSmartTarget != null)
        {
            _currentSmartTarget.OnCardHoverExit();
            _currentSmartTarget = null;
        }
    }

    /// <summary>
    /// 마우스 커서 위치 또는 플레이어가 달리고 바라보는 시야 전방에서 가장 적합한 발판을 정밀 산출합니다.
    /// </summary>
    public PuzzleInteractableObject FindBestSmartTarget(CardData card)
    {
        Camera cam = Camera.main;
        if (cam == null && HQuarterViewCamera.I != null) cam = HQuarterViewCamera.I.GetComponent<Camera>();
        if (cam == null) return null;

        var player = HPlatformerPlayer.I;
        Vector3 playerPos = player != null ? player.transform.position : cam.transform.position;
        Vector3 viewForward = cam.transform.forward;

        if (player != null && player.HorizontalVelocity.sqrMagnitude > 1.0f)
        {
            viewForward = (cam.transform.forward * 0.7f + player.HorizontalVelocity.normalized * 0.3f).normalized;
        }

        // 1. 마우스 커서 아래에 발판이 있다면 최우선 선택
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mousePos = mouse.position.ReadValue();
            if (mousePos.x >= 0 && mousePos.x <= Screen.width && mousePos.y >= 0 && mousePos.y <= Screen.height)
            {
                Ray mouseRay = cam.ScreenPointToRay(mousePos);
                if (Physics.Raycast(mouseRay, out RaycastHit hit, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var p = CardDragDropSlot.ResolvePuzzleObject(hit.collider);
                    if (p != null && (card != null
                            ? p.CanAcceptCard(card)
                            : (!p.HasTrait && !p.IsAbilityRestricted && !(p is HMovingBlock) && !(p is HSinkingBlock))))
                    {
                        return p;
                    }
                }
            }
        }

        // 2. 마우스 아래에 없다면 플레이어 전방 시야의 발판 중 최적 후보 탐색
        PuzzleInteractableObject bestTarget = null;
        float bestScore = float.MinValue;

        var all = PuzzleInteractableObject.AllPlatforms;
        for (int i = 0; i < all.Count; i++)
        {
            var p = all[i];
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            if (card != null ? !p.CanAcceptCard(card) : (p.HasTrait || p.IsAbilityRestricted || p is HMovingBlock || p is HSinkingBlock)) continue;

            Vector3 toTarget = p.transform.position - playerPos;
            float dist = toTarget.magnitude;
            if (dist < 1.2f || dist > smartTargetMaxDistance) continue; // 발밑 바로 아래나 너무 먼 곳 제외

            Vector3 dir = toTarget / dist;
            float dot = Vector3.Dot(viewForward, dir);
            if (dot < 0.25f) continue; // 뒤나 옆에 있는 발판 제외

            // 전방 각도가 일치할수록 높고, 도약 적정 거리(5~12m)에 있을 때 최고 가중치
            float distScore = 1.0f - Mathf.Abs(dist - 8.0f) / 18.0f;
            float score = (dot * 2.5f) + distScore;

            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = p;
            }
        }

        return bestTarget;
    }

    /// <summary>
    /// 현재 선택된 카드를 전방 스마트 타겟 발판에 즉시 투척하여 적용합니다. (달리기를 멈출 필요 없음!)
    /// </summary>
    public void ExecuteSmartQuickCast()
    {
        if (!enableSmartQuickCast) return;
        if (HDungeonStoryIntroCutscene.IsPlaying) return;
        if (_settingsMenuRoot != null && _settingsMenuRoot.activeSelf) return;

        int targetSlot = _selectedSlotIndex;
        if (!CanUseSlot(targetSlot))
        {
            targetSlot = -1;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (CanUseSlot(i))
                {
                    targetSlot = i;
                    SelectSlot(i);
                    break;
                }
            }
        }

        if (targetSlot < 0 || !CanUseSlot(targetSlot))
        {
            ShowWarningNotice("사용 가능한 카드가 없습니다!");
            return;
        }

        CardData card = GetCardData(targetSlot);
        if (card == null) return;

        PuzzleInteractableObject target = _currentSmartTarget;
        if (target == null || !target.CanAcceptCard(card))
        {
            target = FindBestSmartTarget(card);
        }

        if (target == null)
        {
            ShowWarningNotice("전방에 적용할 수 있는 발판이 없습니다!");
            return;
        }

        bool applied = target.ApplyCardTrait(card);
        if (applied)
        {
            ConsumeCardUse(targetSlot);
            ClearSmartTarget();

            HSoundMng.PlayButtonClick();

            Vector3 startPos = HPlatformerPlayer.I != null ? HPlatformerPlayer.I.transform.position + Vector3.up * 1.0f : Camera.main.transform.position;
            SpawnCardProjectileVisual(startPos, target.transform.position + Vector3.up * 0.5f, new Color(0.2f, 0.85f, 0.35f, 1f));

            ShowWarningNotice($"<b><color=#FFB35C>[원터치 투척!]</color></b> {card.GetDisplayName()} 적용!");

            if (HPlatformerPlayer.I != null)
            {
                HPlatformerPlayer.I.TriggerFloatingBonusText($"<b>{card.GetDisplayName()} 투척!</b>");
            }
        }
    }

    private GameObject _pooledProjectileOrb;
    private MaterialPropertyBlock _projectilePropBlock;
    private static Material _sharedProjectileMat;

    private static Material GetSharedProjectileMaterial()
    {
        if (_sharedProjectileMat != null) return _sharedProjectileMat;
        var shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Sprites/Default");
        if (shader != null)
        {
            _sharedProjectileMat = new Material(shader);
        }
        else
        {
            var resMat = Resources.Load<Material>("Materials/M_TrapFireAdditive");
            _sharedProjectileMat = resMat != null ? new Material(resMat) : new Material(Shader.Find("UI/Default"));
        }
        return _sharedProjectileMat;
    }

    private void SpawnCardProjectileVisual(Vector3 fromPos, Vector3 toPos, Color color)
    {
        StartCoroutine(CardProjectileRoutine(fromPos, toPos, color));
    }

    private System.Collections.IEnumerator CardProjectileRoutine(Vector3 fromPos, Vector3 toPos, Color color)
    {
        if (_pooledProjectileOrb == null)
        {
            _pooledProjectileOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _pooledProjectileOrb.name = "CardThrowProjectile";
            _pooledProjectileOrb.transform.localScale = Vector3.one * 0.45f;
            var col = _pooledProjectileOrb.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var r = _pooledProjectileOrb.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = GetSharedProjectileMaterial();
            DontDestroyOnLoad(_pooledProjectileOrb);
        }

        var orb = _pooledProjectileOrb;
        orb.transform.position = fromPos;
        orb.SetActive(true);

        if (_projectilePropBlock == null) _projectilePropBlock = new MaterialPropertyBlock();
        _projectilePropBlock.SetColor("_Color", color);
        _projectilePropBlock.SetColor("_BaseColor", color);
        var rend = orb.GetComponent<Renderer>();
        if (rend != null) rend.SetPropertyBlock(_projectilePropBlock);

        float duration = 0.12f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float arc = Mathf.Sin(t * Mathf.PI) * 0.8f;
            if (orb != null)
            {
                orb.transform.position = Vector3.Lerp(fromPos, toPos, t) + Vector3.up * arc;
            }
            yield return null;
        }

        if (orb != null) orb.SetActive(false);
    }
}