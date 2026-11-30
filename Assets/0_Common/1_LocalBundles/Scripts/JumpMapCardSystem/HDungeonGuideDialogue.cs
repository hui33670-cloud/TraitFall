using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// 테일즈런너 / 비주얼 노벨 스타일의 캐릭터 마스코트 가이드 및 튜토리얼 팝업 시스템입니다.
/// 유저의 2개 레퍼런스 이미지(오퍼레이터 대화창 & 키 조합 튜토리얼 창) 양식을 완벽하게 지원합니다.
/// </summary>
public class HDungeonGuideDialogue : MonoBehaviour
{
    private static HDungeonGuideDialogue _instance;
    public static HDungeonGuideDialogue Instance
    {
        get
        {
            if (_instance == null)
            {
                var existing = FindFirstObjectByType<HDungeonGuideDialogue>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    var go = new GameObject("[HDungeonGuideDialogue]");
                    _instance = go.AddComponent<HDungeonGuideDialogue>();
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }

    [Header("[폰트]")]
    public TMP_FontAsset fontAsset;

    private Canvas _canvas;
    private GraphicRaycaster _raycaster;

    // 1. 전체화면 튜토리얼 팝업 (레퍼런스 2: 테일즈런너 스타일 조작 가이드)
    private GameObject _tutorialModalRoot;
    private CanvasGroup _tutorialModalGroup;
    private RectTransform _tutorialBoxRect;
    private Image _tutorialCharImage;
    private TextMeshProUGUI _tutorialDialogueText;
    private TextMeshProUGUI _tutorialPageText;
    private TextMeshProUGUI _nextBtnText;
    private int _currentTutorialPage = 0;
    private Action _onTutorialCompleteCallback;

    // 2. 인게임 하단 반응형 대화창 (레퍼런스 1: 오퍼레이터 대화창 스타일)
    private GameObject _inGameDialogueRoot;
    private CanvasGroup _inGameDialogueGroup;
    private Image _inGameCharImage;
    private TextMeshProUGUI _inGameSpeakerText;
    private TextMeshProUGUI _inGameMessageText;
    private Coroutine _inGameDialogueRoutine;

    private Sprite _spriteGuide;
    private Sprite _spriteSurprised;

    private struct TutorialStep
    {
        public string speakerName;
        public string title;
        public string dialogue;
        public bool isSurprised;
    }

    private static readonly TutorialStep[] TutorialPages = new TutorialStep[]
    {
        new TutorialStep
        {
            speakerName = "수습 기사 토마스",
            title = "[ 지휘관 조작 가이드 1/3: 이동 & 점프 ]",
            dialogue = "제 목소리가 들리십니까, {PLAYER} 님. 전 수습 기사 토마스입니다.\n" +
                       "마법서의 링크로 {PLAYER} 님이 저를 지휘해 주셔야만 이 던전을 헤쳐 나갈 수 있습니다.\n\n" +
                       "화면 <color=#FFE880><b>[좌측 가상 조이스틱]</b></color>으로 이동시키고, " +
                       "<color=#FFE880><b>[우측 JUMP 버튼]</b></color>으로 발판을 가볍게 뛰어넘게 해주십시오.\n" +
                       "발판 모서리에 닿았을 때 점프 버튼을 한 번 더 누르면 <color=#FFB35C><b>[오르기]</b></color>로 벽을 짚고 올라설 수 있습니다.",
            isSurprised = false
        },
        new TutorialStep
        {
            speakerName = "수습 기사 토마스",
            title = "[ 지휘관 조작 가이드 2/3: 카드 터치 배치 ]",
            dialogue = "그리고 {PLAYER} 님의 핵심 전력, 바로 <color=#FFB35C><b>'특성 카드 드래그 앤 드롭'</b></color>입니다.\n" +
                       "화면 아래 슬롯의 카드를 원하는 발판 위로 끌어다 놓아주십시오.\n" +
                       "노란색 <color=#FFEE00><b>[배치 가능]</b></color> 화살표가 뜰 때 손을 떼면 발판에 마법 특성이 깃듭니다.\n\n" +
                       "<color=#4ADE80><b>점프 카드</b></color>로 저를 높은 곳까지 올려주시고, " +
                       "<color=#38BDF8><b>감속 카드</b></color>로 빠르게 움직이는 발판을 진정시켜 길을 열어주실 수 있습니다.",
            isSurprised = false
        },
        new TutorialStep
        {
            speakerName = "수습 기사 토마스",
            title = "[ 지휘관 조작 가이드 3/3: 던전 생존 수칙 ]",
            dialogue = "{PLAYER} 님, 주의하실 점이 있습니다. <color=#E8705A><b>용암과 불 발판, 가시 함정</b></color>에는 카드를 배치할 수 없습니다.\n" +
                       "설령 함정에 쓰러지더라도 가장 최근에 점화한 체크포인트에서 다시 일어서겠습니다.\n\n" +
                       "사다리는 가까이 다가가 위쪽으로 이동하면 바로 타고 오를 수 있습니다.\n" +
                       "자, {PLAYER} 님과 함께라면 저 황금빛 골 지점까지 반드시 올라갈 수 있습니다.",
            isSurprised = true
        }
    };

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);

        EnsureSpritesAndFont();
        BuildCanvasAndUI();
    }

    private void OnEnable()
    {
        HPlatformerPlayer.OnRespawned += HandlePlayerRespawned;
        CardDragDropSlot.OnCardApplied += HandleCardApplied;
    }

    private void OnDisable()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
        CardDragDropSlot.OnCardApplied -= HandleCardApplied;
    }

    private RectTransform _tutorialCharRect;

    private void OnDestroy()
    {
        HPlatformerPlayer.OnRespawned -= HandlePlayerRespawned;
        CardDragDropSlot.OnCardApplied -= HandleCardApplied;
        StopAllCoroutines();
        if (_tutorialCharRect != null) _tutorialCharRect.DOKill();
        if (_tutorialModalGroup != null) _tutorialModalGroup.DOKill();
        if (_tutorialBoxRect != null) _tutorialBoxRect.DOKill();
        if (_inGameDialogueGroup != null) _inGameDialogueGroup.DOKill();
        if (_inGameDialogueRoot != null) _inGameDialogueRoot.transform.DOKill();
        if (_instance == this) _instance = null;
    }

    private const int CardReactionInterval = 3;
    private const int RespawnReactionInterval = 3;
    private const float MinReactionVoiceCooldown = 9f;

    private static int _cardAppliedCount;
    private static int _respawnCount;
    private static float _lastReactionVoiceTime = -999f;
    private static int _cardLineCursor;
    private static int _deathLineCursor;

    private static readonly (string text, string voice)[] CardAppliedHumorLines =
    {
        ("좋습니다, {PLAYER} 님. 열어주신 길로 바로 나아가겠습니다.", "Vo_Guide_Card0"),
        ("{PLAYER} 님의 마법이군요. 믿고 힘껏 뛰어오르겠습니다.", "Vo_Guide_Card1"),
        ("든든한 배치입니다, {PLAYER} 님. 이 발판을 딛고 올라가 보겠습니다.", "Vo_Guide_Card2")
    };

    private static readonly (string text, string voice)[] LavaHumorLines =
    {
        ("앗, 용암의 열기가 매섭습니다... {PLAYER} 님, 발판을 이어 조심히 건너가겠습니다.", "Vo_Guide_Lava0"),
        ("휴, 불길이 생각보다 뜨겁군요... {PLAYER} 님, 안전한 길을 열어주십시오.", "Vo_Guide_Lava1")
    };

    private static readonly (string text, string voice)[] MonsterHumorLines =
    {
        ("윽, 마물에게 빈틈을 보이고 말았습니다... 움직임을 잘 살피며 다시 노려보겠습니다.", "Vo_Guide_Monster0"),
        ("마물의 공격이 꽤 날카롭군요. 타이밍을 맞춰 침착하게 넘어가겠습니다.", "Vo_Guide_Monster1")
    };

    private static readonly (string text, string voice)[] SpikeHumorLines =
    {
        ("아야... 바닥에 날카로운 가시가 숨어 있었습니다. 다음엔 타이밍을 맞춰 뛰어넘겠습니다.", "Vo_Guide_Spike0"),
        ("윽, 가시 함정에 스쳤습니다... 발끝을 더 주의하며 나아가겠습니다.", "Vo_Guide_Spike1")
    };

    private static readonly (string text, string voice)[] FallHumorLines =
    {
        ("휴, 아찔한 추락이었습니다... {PLAYER} 님, 다행히 괜찮으니 다시 올라가 보겠습니다.", "Vo_Guide_Fall0"),
        ("발을 헛디디고 말았군요... 숨을 고르고 다시 도전하겠습니다.", "Vo_Guide_Fall1"),
        ("아직 포기하기엔 이릅니다. {PLAYER} 님과 함께라면 끝까지 오를 수 있습니다.", "Vo_Guide_Fall2")
    };

    private void HandlePlayerRespawned()
    {
        if (HRenewGuideDialogue.I != null) return;
        if (_tutorialModalRoot != null && _tutorialModalRoot.activeSelf) return;

        _respawnCount++;
        if (_respawnCount % RespawnReactionInterval != 0) return;
        if (Time.unscaledTime - _lastReactionVoiceTime < MinReactionVoiceCooldown || HSoundMng.IsVoicePlaying()) return;

        (string text, string voice)[] lines;
        switch (HPlatformerPlayer.LastDeathCause)
        {
            case HPlatformerPlayer.EDeathCause.Lava:
            case HPlatformerPlayer.EDeathCause.Fire: lines = LavaHumorLines; break;
            case HPlatformerPlayer.EDeathCause.Monster: lines = MonsterHumorLines; break;
            case HPlatformerPlayer.EDeathCause.Spike: lines = SpikeHumorLines; break;
            default: lines = FallHumorLines; break;
        }
        _lastReactionVoiceTime = Time.unscaledTime;
        var chosen = lines[(_deathLineCursor++ & 0x7fffffff) % lines.Length];
        DisplayInGameMessage(chosen.text, 3.4f, true, "수습 기사 토마스", chosen.voice);
    }

    private void HandleCardApplied(CardData card, PuzzleInteractableObject target)
    {
        if (HRenewGuideDialogue.I != null) return;
        if (_tutorialModalRoot != null && _tutorialModalRoot.activeSelf) return;

        _cardAppliedCount++;
        if (_cardAppliedCount % CardReactionInterval != 0) return;
        if (Time.unscaledTime - _lastReactionVoiceTime < MinReactionVoiceCooldown || HSoundMng.IsVoicePlaying()) return;

        _lastReactionVoiceTime = Time.unscaledTime;
        var chosen = CardAppliedHumorLines[(_cardLineCursor++ & 0x7fffffff) % CardAppliedHumorLines.Length];
        DisplayInGameMessage(chosen.text, 3.0f, false, "수습 기사 토마스", chosen.voice);
    }


    private void Update()
    {
        // 튜토리얼 모달이 열려 있을 때 단축키 지원 (Enter/Space = 다음, Escape = 건너뛰기)
        if (_tutorialModalRoot != null && _tutorialModalRoot.activeSelf)
        {
            bool enterPressed = false;
            bool escPressed = false;

#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                    enterPressed = true;
                if (kb.escapeKey.wasPressedThisFrame)
                    escPressed = true;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!enterPressed && !escPressed)
            {
                try
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) enterPressed = true;
                    if (Input.GetKeyDown(KeyCode.Escape)) escPressed = true;
                }
                catch (InvalidOperationException) { }
            }
#endif

            if (enterPressed)
            {
                OnNextTutorialPage();
            }
            else if (escPressed)
            {
                OnSkipTutorial();
            }
        }
    }

    public void EnsureSpritesAndFont()
    {
        if (fontAsset == null || fontAsset.name.Contains("Maplestory"))
        {
            fontAsset = Resources.Load<TMP_FontAsset>("Fonts/Malgun_Clean_SDF");
            if (fontAsset == null)
            {
                fontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/Maplestory Bold SDF");
            }
        }

        if (_spriteGuide == null)
            _spriteGuide = Resources.Load<Sprite>("UI/Character_Portrait_Guide");
        if (_spriteSurprised == null)
            _spriteSurprised = Resources.Load<Sprite>("UI/Character_Portrait_Surprised");
    }

    private void BuildCanvasAndUI()
    {
        // 1. Root Canvas
        _canvas = gameObject.GetComponent<Canvas>();
        if (_canvas == null) _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 9998;

        var scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _raycaster = gameObject.GetComponent<GraphicRaycaster>();
        if (_raycaster == null) _raycaster = gameObject.AddComponent<GraphicRaycaster>();

        BuildTutorialModalUI();
        BuildInGameDialogueUI();
    }

    // =========================================================================
    // 1. 테일즈런너 스타일 튜토리얼 팝업 (레퍼런스 이미지 2 기반)
    // =========================================================================
    private void BuildTutorialModalUI()
    {
        _tutorialModalRoot = new GameObject("TutorialModalRoot", typeof(RectTransform));
        _tutorialModalRoot.transform.SetParent(transform, false);
        var rootRect = _tutorialModalRoot.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        _tutorialModalGroup = _tutorialModalRoot.AddComponent<CanvasGroup>();
        _tutorialModalGroup.alpha = 0f;
        _tutorialModalGroup.blocksRaycasts = false;
        _tutorialModalRoot.SetActive(false);

        // 어두운 반투명 딤 배경 (전체 화면 — 노치 영역까지 커버)
        GameObject dimObj = new GameObject("ModalDim", typeof(RectTransform), typeof(Image));
        dimObj.transform.SetParent(_tutorialModalRoot.transform, false);
        var dimRect = dimObj.GetComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        var dimImg = dimObj.GetComponent<Image>();
        HDungeonUITheme.StyleDim(dimImg);

        // 노치 침범 방지용 SafeArea 컨테이너
        GameObject safeObj = new GameObject("SafeAreaPanel", typeof(RectTransform), typeof(Crystal.SafeArea));
        safeObj.transform.SetParent(_tutorialModalRoot.transform, false);
        var safeRect = safeObj.GetComponent<RectTransform>();
        safeRect.anchorMin = Vector2.zero;
        safeRect.anchorMax = Vector2.one;
        safeRect.offsetMin = Vector2.zero;
        safeRect.offsetMax = Vector2.zero;

        // 중앙 모달 윈도우 (폭 1000px, 높이 560px)
        GameObject boxObj = new GameObject("TutorialWindow", typeof(RectTransform), typeof(Image));
        boxObj.transform.SetParent(safeObj.transform, false);
        _tutorialBoxRect = boxObj.GetComponent<RectTransform>();
        _tutorialBoxRect.anchorMin = new Vector2(0.5f, 0.5f);
        _tutorialBoxRect.anchorMax = new Vector2(0.5f, 0.5f);
        _tutorialBoxRect.pivot = new Vector2(0.5f, 0.5f);
        _tutorialBoxRect.anchoredPosition = Vector2.zero;
        _tutorialBoxRect.sizeDelta = new Vector2(1160f, 620f);

        var boxImg = boxObj.GetComponent<Image>();
        HDungeonUITheme.StylePanel(boxImg, 1f);

        // 윈도우 상단 골드 타이틀 리본 바 (우측 닫기 X 버튼과 겹치지 않도록 우측 여백 분리)
        GameObject headerObj = new GameObject("HeaderBanner", typeof(RectTransform), typeof(Image));
        headerObj.transform.SetParent(boxObj.transform, false);
        var hRect = headerObj.GetComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.offsetMin = new Vector2(36f, -80f);
        hRect.offsetMax = new Vector2(-96f, -20f);

        var hImg = headerObj.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(hImg);

        // 헤더 텍스트
        GameObject hTxtObj = new GameObject("HeaderText", typeof(RectTransform), typeof(TextMeshProUGUI));
        hTxtObj.transform.SetParent(headerObj.transform, false);
        var htRect = hTxtObj.GetComponent<RectTransform>();
        htRect.anchorMin = Vector2.zero;
        htRect.anchorMax = Vector2.one;
        htRect.offsetMin = Vector2.zero;
        htRect.offsetMax = Vector2.zero;

        _tutorialPageText = hTxtObj.GetComponent<TextMeshProUGUI>();
        _tutorialPageText.text = "<b><color=#FFF4D0> 던전 조작 가이드 & 튜토리얼 </color></b>";
        _tutorialPageText.fontSize = 29f;
        _tutorialPageText.characterSpacing = 4f;
        _tutorialPageText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) _tutorialPageText.font = fontAsset;

        // 닫기 X 버튼 (HeaderBanner 우측에 독립 배치)
        GameObject closeBtnObj = new GameObject("Btn_Close", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        closeBtnObj.transform.SetParent(boxObj.transform, false);
        var cRect = closeBtnObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(1f, 1f);
        cRect.anchorMax = new Vector2(1f, 1f);
        cRect.pivot = new Vector2(1f, 1f);
        cRect.anchoredPosition = new Vector2(-32f, -24f);
        cRect.sizeDelta = new Vector2(56f, 56f);

        var cImg = closeBtnObj.GetComponent<Image>();
        cImg.raycastTarget = true;

        var cBtn = closeBtnObj.GetComponent<Button>();
        HDungeonUITheme.StyleButton(cImg, HDungeonUITheme.ButtonStyle.Icon, 1.8f);

        var dCloseBtn = closeBtnObj.GetComponent<HDungeonUIButton>();
        cBtn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            if (dCloseBtn != null)
            {
                dCloseBtn.AnimateClick(() => OnSkipTutorial());
            }
            else
            {
                OnSkipTutorial();
            }
        });

        GameObject xText = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
        xText.transform.SetParent(closeBtnObj.transform, false);
        var xRect = xText.GetComponent<RectTransform>();
        xRect.anchorMin = Vector2.zero;
        xRect.anchorMax = Vector2.one;
        xRect.offsetMin = Vector2.zero;
        xRect.offsetMax = Vector2.zero;
        var xTmp = xText.GetComponent<TextMeshProUGUI>();
        xTmp.text = "<b>X</b>";
        xTmp.fontSize = 26f;
        xTmp.alignment = TextAlignmentOptions.Center;
        xTmp.color = HDungeonUITheme.Gold;
        xTmp.raycastTarget = false;
        if (fontAsset != null) xTmp.font = fontAsset;

        // 좌측: 캐릭터 일러스트 영역 (폭 260px)
        GameObject charArea = new GameObject("CharacterArea", typeof(RectTransform));
        charArea.transform.SetParent(boxObj.transform, false);
        var caRect = charArea.GetComponent<RectTransform>();
        caRect.anchorMin = new Vector2(0f, 0.5f);
        caRect.anchorMax = new Vector2(0f, 0.5f);
        caRect.pivot = new Vector2(0f, 0.5f);
        caRect.anchoredPosition = new Vector2(36f, -10f);
        caRect.sizeDelta = new Vector2(280f, 420f);

        // 캐릭터 둥근 배경
        GameObject charBg = new GameObject("CharBg", typeof(RectTransform), typeof(Image));
        charBg.transform.SetParent(charArea.transform, false);
        var cbgRect = charBg.GetComponent<RectTransform>();
        cbgRect.anchorMin = new Vector2(0.5f, 0.58f);
        cbgRect.anchorMax = new Vector2(0.5f, 0.58f);
        cbgRect.pivot = new Vector2(0.5f, 0.5f);
        cbgRect.anchoredPosition = Vector2.zero;
        cbgRect.sizeDelta = new Vector2(240f, 240f);
        var cbgImg = charBg.GetComponent<Image>();
        HDungeonUITheme.StylePanel(cbgImg, 1.6f);

        // 캐릭터 이미지
        GameObject charImgObj = new GameObject("CharImage", typeof(RectTransform), typeof(Image));
        charImgObj.transform.SetParent(charArea.transform, false);
        var ciRect = charImgObj.GetComponent<RectTransform>();
        ciRect.anchorMin = new Vector2(0.5f, 0.58f);
        ciRect.anchorMax = new Vector2(0.5f, 0.58f);
        ciRect.pivot = new Vector2(0.5f, 0.5f);
        ciRect.anchoredPosition = new Vector2(0f, 10f);
        ciRect.sizeDelta = new Vector2(270f, 270f);

        _tutorialCharImage = charImgObj.GetComponent<Image>();
        if (_spriteGuide != null) _tutorialCharImage.sprite = _spriteGuide;
        _tutorialCharImage.preserveAspect = true;

        // 은은한 호흡/부유 애니메이션
        _tutorialCharRect = ciRect;
        ciRect.DOKill();
        ciRect.DOLocalMoveY(18f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);

        // 캐릭터 명찰 배지
        GameObject nameBadge = new GameObject("NameBadge", typeof(RectTransform), typeof(Image));
        nameBadge.transform.SetParent(charArea.transform, false);
        var nbRect = nameBadge.GetComponent<RectTransform>();
        nbRect.anchorMin = new Vector2(0.5f, 0f);
        nbRect.anchorMax = new Vector2(0.5f, 0f);
        nbRect.pivot = new Vector2(0.5f, 0f);
        nbRect.anchoredPosition = new Vector2(0f, 16f);
        nbRect.sizeDelta = new Vector2(230f, 50f);
        var nbImg = nameBadge.GetComponent<Image>();
        HDungeonUITheme.StyleHeader(nbImg, 1.2f);

        GameObject nbTextObj = new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI));
        nbTextObj.transform.SetParent(nameBadge.transform, false);
        var nbtRect = nbTextObj.GetComponent<RectTransform>();
        nbtRect.anchorMin = Vector2.zero;
        nbtRect.anchorMax = Vector2.one;
        nbtRect.offsetMin = Vector2.zero;
        nbtRect.offsetMax = Vector2.zero;

        var nbText = nbTextObj.GetComponent<TextMeshProUGUI>();
        nbText.text = $"<b><color={HDungeonUITheme.GoldHex}>수습 기사 토마스</color></b>";
        nbText.fontSize = 19f;
        nbText.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) nbText.font = fontAsset;

        // 우측: 조작키 가이드 뱃지 + 설명 대화창 (폭 660px)
        GameObject rightArea = new GameObject("RightArea", typeof(RectTransform));
        rightArea.transform.SetParent(boxObj.transform, false);
        var raRect = rightArea.GetComponent<RectTransform>();
        raRect.anchorMin = new Vector2(1f, 0.5f);
        raRect.anchorMax = new Vector2(1f, 0.5f);
        raRect.pivot = new Vector2(1f, 0.5f);
        raRect.anchoredPosition = new Vector2(-36f, -10f);
        raRect.sizeDelta = new Vector2(780f, 420f);

        // 조작키 비주얼 배지 바 (테일즈런너 키 조작 가이드 스타일!)
        GameObject keyContainer = new GameObject("KeyContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        keyContainer.transform.SetParent(rightArea.transform, false);
        var kcRect = keyContainer.GetComponent<RectTransform>();
        kcRect.anchorMin = new Vector2(0.5f, 1f);
        kcRect.anchorMax = new Vector2(0.5f, 1f);
        kcRect.pivot = new Vector2(0.5f, 1f);
        kcRect.anchoredPosition = new Vector2(0f, 0f);
        kcRect.sizeDelta = new Vector2(780f, 58f);

        var hlg = keyContainer.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        CreateKeyBadge(keyContainer.transform, "조이스틱", "이동");
        CreateKeyBadge(keyContainer.transform, "JUMP", "점프/오르기");
        CreateKeyBadge(keyContainer.transform, "터치 드래그", "카드 배치");

        // 설명 텍스트 박스 (대화 풍선 스타일)
        GameObject dialogueBox = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image));
        dialogueBox.transform.SetParent(rightArea.transform, false);
        var dbRect = dialogueBox.GetComponent<RectTransform>();
        dbRect.anchorMin = new Vector2(0.5f, 0.5f);
        dbRect.anchorMax = new Vector2(0.5f, 0.5f);
        dbRect.pivot = new Vector2(0.5f, 0.5f);
        dbRect.anchoredPosition = new Vector2(0f, -10f);
        dbRect.sizeDelta = new Vector2(780f, 240f);

        var dbImg = dialogueBox.GetComponent<Image>();
        HDungeonUITheme.StyleInset(dbImg);
        dialogueBox.AddComponent<Outline>().effectColor = HDungeonUITheme.Bronze;

        GameObject dtObj = new GameObject("DialogueText", typeof(RectTransform), typeof(TextMeshProUGUI));
        dtObj.transform.SetParent(dialogueBox.transform, false);
        var dtRect = dtObj.GetComponent<RectTransform>();
        dtRect.anchorMin = Vector2.zero;
        dtRect.anchorMax = Vector2.one;
        dtRect.offsetMin = new Vector2(24f, 16f);
        dtRect.offsetMax = new Vector2(-24f, -16f);

        _tutorialDialogueText = dtObj.GetComponent<TextMeshProUGUI>();
        _tutorialDialogueText.fontSize = 23f;
        _tutorialDialogueText.lineSpacing = 4f;
        _tutorialDialogueText.enableWordWrapping = true;
        _tutorialDialogueText.overflowMode = TextOverflowModes.Ellipsis;
        _tutorialDialogueText.alignment = TextAlignmentOptions.TopLeft;
        _tutorialDialogueText.color = HDungeonUITheme.TextBody;
        if (fontAsset != null) _tutorialDialogueText.font = fontAsset;

        // 하단 버튼 컨테이너 (건너뛰기 / 다음)
        GameObject btnContainer = new GameObject("BtnContainer", typeof(RectTransform));
        btnContainer.transform.SetParent(rightArea.transform, false);
        var bcRect = btnContainer.GetComponent<RectTransform>();
        bcRect.anchorMin = new Vector2(0.5f, 0f);
        bcRect.anchorMax = new Vector2(0.5f, 0f);
        bcRect.pivot = new Vector2(0.5f, 0f);
        bcRect.anchoredPosition = new Vector2(0f, 4f);
        bcRect.sizeDelta = new Vector2(780f, 62f);

        // 건너뛰기 버튼 (좌측 정렬)
        CreateActionButton(btnContainer.transform, new Vector2(-190f, 0f), new Vector2(230f, 58f),
            "<b><color=#EADBC0>건너뛰기 (Skip)</color></b>", () => OnSkipTutorial(), isPrimary: false);

        // 다음 / 완료 버튼 (우측 정렬) - 고대비 골드 CTA 버튼 (16.6:1 명암비로 선명하게 표시)
        var nextBtnObj = CreateActionButton(btnContainer.transform, new Vector2(190f, 0f), new Vector2(280f, 62f),
            "<b><color=#FFF4D0>다음  ></color></b>", () => OnNextTutorialPage(), isPrimary: true);
        _nextBtnText = nextBtnObj.GetComponentInChildren<TextMeshProUGUI>();
    }

    private void CreateKeyBadge(Transform parent, string keyName, string labelName)
    {
        GameObject badge = new GameObject($"Badge_{keyName}", typeof(RectTransform), typeof(Image));
        badge.transform.SetParent(parent, false);
        var bRect = badge.GetComponent<RectTransform>();
        bRect.sizeDelta = new Vector2(175f, 52f);
        var bImg = badge.GetComponent<Image>();
        HDungeonUITheme.StylePanel(bImg, 3f);

        GameObject txt = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txt.transform.SetParent(badge.transform, false);
        var tRect = txt.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        var tm = txt.GetComponent<TextMeshProUGUI>();
        tm.text = $"<color=#FCD34D><b>[{keyName}]</b></color> <size=85%><color=#EADBC0>{labelName}</color></size>";
        tm.fontSize = 16f;
        tm.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) tm.font = fontAsset;
    }

    private GameObject CreateActionButton(Transform parent, Vector2 pos, Vector2 size, string text, Action onClick, bool isPrimary = false)
    {
        GameObject btnObj = new GameObject(isPrimary ? "Btn_Action_Primary" : "Btn_Action", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HDungeonUIButton));
        btnObj.transform.SetParent(parent, false);
        var bRect = btnObj.GetComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0.5f);
        bRect.anchorMax = new Vector2(0.5f, 0.5f);
        bRect.pivot = new Vector2(0.5f, 0.5f);
        bRect.anchoredPosition = pos;
        bRect.sizeDelta = size;

        var bImg = btnObj.GetComponent<Image>();
        var dBtn = btnObj.GetComponent<HDungeonUIButton>();
        var btn = btnObj.GetComponent<Button>();

        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        HDungeonUITheme.StyleButton(bImg, isPrimary ? HDungeonUITheme.ButtonStyle.Primary : HDungeonUITheme.ButtonStyle.Secondary, 1.2f);

        btn.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            dBtn.AnimateClick(() => onClick?.Invoke());
        });

        GameObject tObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tObj.transform.SetParent(btnObj.transform, false);
        var tRect = tObj.GetComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        var t = tObj.GetComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = isPrimary ? 22f : 18f;
        t.alignment = TextAlignmentOptions.Center;
        if (fontAsset != null) t.font = fontAsset;

        return btnObj;
    }

    // =========================================================================
    // 2. 인게임 하단 반응형 대화창 (레퍼런스 이미지 1: 오퍼레이터 대화창 스타일)
    // =========================================================================
    private void BuildInGameDialogueUI()
    {
        // 노치/상단바에 가리지 않도록 SafeArea 컨테이너 내부에 인게임 대화창 배치
        GameObject inGameSafeObj = new GameObject("InGameSafeArea", typeof(RectTransform), typeof(Crystal.SafeArea));
        inGameSafeObj.transform.SetParent(transform, false);
        var igSafeRect = inGameSafeObj.GetComponent<RectTransform>();
        igSafeRect.anchorMin = Vector2.zero;
        igSafeRect.anchorMax = Vector2.one;
        igSafeRect.offsetMin = Vector2.zero;
        igSafeRect.offsetMax = Vector2.zero;

        _inGameDialogueRoot = new GameObject("InGameDialogueRoot", typeof(RectTransform));
        _inGameDialogueRoot.transform.SetParent(inGameSafeObj.transform, false);
        var rRect = _inGameDialogueRoot.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.5f, 1f);
        rRect.anchorMax = new Vector2(0.5f, 1f);
        rRect.pivot = new Vector2(0.5f, 1f);
        rRect.anchoredPosition = new Vector2(-50f, -20f);
        rRect.sizeDelta = new Vector2(580f, 96f);

        _inGameDialogueGroup = _inGameDialogueRoot.AddComponent<CanvasGroup>();
        _inGameDialogueGroup.alpha = 0f;
        _inGameDialogueGroup.blocksRaycasts = false;
        _inGameDialogueRoot.SetActive(false);

        // 배경 박스
        GameObject box = new GameObject("Box", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(_inGameDialogueRoot.transform, false);
        var bRect = box.GetComponent<RectTransform>();
        bRect.anchorMin = Vector2.zero;
        bRect.anchorMax = Vector2.one;
        bRect.offsetMin = Vector2.zero;
        bRect.offsetMax = Vector2.zero;
        var bImg = box.GetComponent<Image>();
        HDungeonUITheme.StylePanel(bImg, 2.2f);

        // 캐릭터 썸네일 (좌측 120px)
        GameObject charObj = new GameObject("CharThumb", typeof(RectTransform), typeof(Image));
        charObj.transform.SetParent(_inGameDialogueRoot.transform, false);
        var cRect = charObj.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0f, 0.5f);
        cRect.anchorMax = new Vector2(0f, 0.5f);
        cRect.pivot = new Vector2(0f, 0.5f);
        cRect.anchoredPosition = new Vector2(18f, 0f);
        cRect.sizeDelta = new Vector2(94f, 94f);

        _inGameCharImage = charObj.GetComponent<Image>();
        if (_spriteGuide != null) _inGameCharImage.sprite = _spriteGuide;
        _inGameCharImage.preserveAspect = true;

        // 화자 명찰
        GameObject spkObj = new GameObject("SpeakerTag", typeof(RectTransform), typeof(TextMeshProUGUI));
        spkObj.transform.SetParent(_inGameDialogueRoot.transform, false);
        var sRect = spkObj.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 1f);
        sRect.anchorMax = new Vector2(0f, 1f);
        sRect.pivot = new Vector2(0f, 1f);
        sRect.anchoredPosition = new Vector2(124f, -12f);
        sRect.sizeDelta = new Vector2(440f, 26f);

        _inGameSpeakerText = spkObj.GetComponent<TextMeshProUGUI>();
        _inGameSpeakerText.text = "<b><color=#F59E0B>[ 수습 기사 토마스 ]</color></b>";
        _inGameSpeakerText.fontSize = 20f;
        _inGameSpeakerText.alignment = TextAlignmentOptions.TopLeft;
        if (fontAsset != null) _inGameSpeakerText.font = fontAsset;

        // 대화 본문
        GameObject msgObj = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
        msgObj.transform.SetParent(_inGameDialogueRoot.transform, false);
        var mRect = msgObj.GetComponent<RectTransform>();
        mRect.anchorMin = new Vector2(0f, 0f);
        mRect.anchorMax = new Vector2(1f, 1f);
        mRect.offsetMin = new Vector2(124f, 10f);
        mRect.offsetMax = new Vector2(-20f, -42f);

        _inGameMessageText = msgObj.GetComponent<TextMeshProUGUI>();
        _inGameMessageText.text = "발판에 카드를 올려놓으면 특성이 부여돼!";
        _inGameMessageText.fontSize = 21f;
        _inGameMessageText.alignment = TextAlignmentOptions.TopLeft;
        _inGameMessageText.color = HDungeonUITheme.TextBody;
        if (fontAsset != null) _inGameMessageText.font = fontAsset;
    }

    // =========================================================================
    // 공개 API: 튜토리얼 팝업 열기 / 진행 / 건너뛰기
    // =========================================================================

    public static void ShowTutorialPopup(Action onComplete = null)
    {
        HTutorialVideoGuide.ShowTutorial(onComplete);
    }

    public void OpenTutorial(Action onComplete = null)
    {
        EnsureSpritesAndFont();
        if (_tutorialModalRoot == null)
        {
            BuildCanvasAndUI();
        }
        HTutorialVideoGuide.ShowTutorial(onComplete);
        return;
        _onTutorialCompleteCallback = onComplete;
        _currentTutorialPage = 0;

        _tutorialModalRoot.SetActive(true);
        _tutorialModalGroup.blocksRaycasts = true;
        _tutorialBoxRect.localScale = Vector3.one * 0.85f;

        if (HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
        {
            var menu = HDungeonStageSelectHUD.Instance.titlePanel.transform.Find("MenuContainer");
            if (menu != null) menu.gameObject.SetActive(false);
        }

        // 부드러운 팝업 등장 애니메이션
        _tutorialModalGroup.DOKill();
        _tutorialModalGroup.DOFade(1f, 0.25f).SetUpdate(true);
        _tutorialBoxRect.DOKill();
        _tutorialBoxRect.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);

        UpdateTutorialPageUI();
    }

    private void UpdateTutorialPageUI()
    {
        if (_currentTutorialPage < 0 || _currentTutorialPage >= TutorialPages.Length) return;

        var step = TutorialPages[_currentTutorialPage];
        if (_tutorialPageText != null)
            _tutorialPageText.text = $"<b><color=#FFF4D0>{step.title}</color></b>";

        if (_tutorialDialogueText != null)
            _tutorialDialogueText.text = FormatPlayerName(step.dialogue);

        if (_tutorialCharImage != null)
        {
            _tutorialCharImage.sprite = step.isSurprised && _spriteSurprised != null ? _spriteSurprised : _spriteGuide;
        }

        if (_nextBtnText != null)
        {
            if (_currentTutorialPage >= TutorialPages.Length - 1)
                _nextBtnText.text = "<b><color=#FFF4D0>던전 출발!  ></color></b>";
            else
                _nextBtnText.text = "<b><color=#FFF4D0>다음  ></color></b>";
        }
    }

    private void OnNextTutorialPage()
    {
        _currentTutorialPage++;
        if (_currentTutorialPage >= TutorialPages.Length)
        {
            // 튜토리얼 정상 완료!
            CompleteTutorial();
        }
        else
        {
            // 다음 페이지로 텍스트 갱신 + 살짝 튀는 펀치 애니메이션
            _tutorialBoxRect.DOPunchScale(Vector3.one * 0.025f, 0.15f, 1, 0.5f).SetUpdate(true);
            UpdateTutorialPageUI();
        }
    }

    private void OnSkipTutorial()
    {
        CompleteTutorial();
    }

    private void CompleteTutorial()
    {
        // 튜토리얼 완료 플래그 저장
        PlayerPrefs.SetInt("TutorialCompleted", 1);
        PlayerPrefs.Save();

        // 팝업 닫기 애니메이션
        _tutorialBoxRect.DOKill();
        _tutorialBoxRect.DOScale(0.9f, 0.2f).SetEase(Ease.InBack).SetUpdate(true);
        _tutorialModalGroup.DOKill();
        _tutorialModalGroup.DOFade(0f, 0.2f).SetUpdate(true).OnComplete(() =>
        {
            _tutorialModalRoot.SetActive(false);
            _tutorialModalGroup.blocksRaycasts = false;
            if (HDungeonStageSelectHUD.Instance != null && HDungeonStageSelectHUD.Instance.titlePanel != null)
            {
                var menu = HDungeonStageSelectHUD.Instance.titlePanel.transform.Find("MenuContainer");
                if (menu != null) menu.gameObject.SetActive(true);
            }
            _onTutorialCompleteCallback?.Invoke();
        });
    }

    // =========================================================================
    // 공개 API: 인게임 하단 반응형 대화 메시지 (유머 & 해설)
    // =========================================================================

    public static void ShowInGameDialogue(string message, float duration = 3.5f, bool isSurprised = false, string speaker = "수습 기사 토마스", string voiceClip = null)
    {
        if (HRenewGuideDialogue.I != null)
        {
            HRenewGuideDialogue.Show(message, duration, isSurprised, speaker, voiceClip);
            return;
        }
        Instance.DisplayInGameMessage(message, duration, isSurprised, speaker, voiceClip);
    }

    public void DisplayInGameMessage(string message, float duration = 3.5f, bool isSurprised = false, string speaker = "수습 기사 토마스", string voiceClip = null)
    {
        if (HRenewGuideDialogue.I != null)
        {
            HRenewGuideDialogue.Show(message, duration, isSurprised, speaker, voiceClip);
            return;
        }

        EnsureSpritesAndFont();

        string resolvedVoice = !string.IsNullOrEmpty(voiceClip) ? voiceClip : HRenewGuideDialogue.ResolveVoiceClip(message);
        if (!string.IsNullOrEmpty(resolvedVoice))
        {
            HSoundMng.PlayVoice(resolvedVoice);
        }

        // 등록된 플레이어 닉네임 자동 치환
        message = FormatPlayerName(message);

        if (_inGameDialogueRoutine != null)
        {
            StopCoroutine(_inGameDialogueRoutine);
        }

        _inGameDialogueRoutine = StartCoroutine(InGameDialogueRoutine(message, duration, isSurprised, speaker));
    }

    public static string FormatPlayerName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        string name = HClearRecordBoard.NickName;
        return raw.Replace("{PLAYER}", $"<color=#FBBF24>{name}</color>")
                  .Replace("{PLAYER_NAME}", $"<color=#FBBF24>{name}</color>")
                  .Replace("{NAME}", $"<color=#FBBF24>{name}</color>");
    }

    private IEnumerator InGameDialogueRoutine(string message, float duration, bool isSurprised, string speaker)
    {
        _inGameDialogueRoot.SetActive(true);
        _inGameSpeakerText.text = $"<b><color=#F59E0B>[ {speaker} ]</color></b>";
        _inGameMessageText.text = message;
        if (_inGameCharImage != null)
            _inGameCharImage.sprite = isSurprised && _spriteSurprised != null ? _spriteSurprised : _spriteGuide;

        // 상단에서 부드럽게 슬라이드 다운 페이드인
        var rect = _inGameDialogueRoot.GetComponent<RectTransform>();
        rect.DOKill();
        _inGameDialogueGroup.DOKill();
        rect.anchoredPosition = new Vector2(-50f, 110f);
        rect.DOAnchorPosY(-20f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
        _inGameDialogueGroup.DOFade(1f, 0.25f).SetUpdate(true);

        yield return new WaitForSecondsRealtime(duration);

        // 상단으로 슬라이드 업 페이드아웃
        rect.DOAnchorPosY(110f, 0.2f).SetEase(Ease.InQuad).SetUpdate(true);
        yield return _inGameDialogueGroup.DOFade(0f, 0.2f).SetUpdate(true).WaitForCompletion();

        _inGameDialogueRoot.SetActive(false);
        _inGameDialogueRoutine = null;
    }
}
