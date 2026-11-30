using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 인게임 안내 대사창 (수습 기사 토마스).
/// PF_R_GuideDialogue 프리팹 루트에 붙이고 UIRoot의 FrontField에 둡니다.
///
/// 기존 HDungeonGuideDialogue(자체 Canvas를 코드로 생성)를 대체하는 새 구현입니다.
/// - 외부 호출: HRenewGuideDialogue.Show(메시지, 표시 시간, 놀람 여부, 화자)
/// - 자체 반응: 추락(리스폰)·카드 적용 시 응원/유머 대사 (기존과 같은 문장)
/// - 메시지 안의 {PLAYER} / {PLAYER_NAME} / {NAME}은 닉네임으로 바꿉니다(리치텍스트 미사용).
/// 모든 표시 요소는 인스펙터에서 연결합니다.
/// </summary>
public class HRenewGuideDialogue : MonoBehaviour
{
    public const string DefaultSpeaker = "수습 기사 토마스";

    private const float SlideOffsetY = 36f;
    private const float FadeInDuration = 0.25f;
    private const float FadeOutDuration = 0.2f;
    private const float RespawnLineDuration = 3.4f;
    private const float CardLineDuration = 3.0f;

    private float _shownPosY = -114f;
    private float _hiddenPosY = -78f;

    private static readonly (string text, string voice)[] CardAppliedLines =
    {
        ("좋습니다, {PLAYER} 님. 열어주신 길로 바로 나아가겠습니다.", "Vo_Guide_Card0"),
        ("{PLAYER} 님의 마법이군요. 믿고 힘껏 뛰어오르겠습니다.", "Vo_Guide_Card1"),
        ("든든한 배치입니다, {PLAYER} 님. 이 발판을 딛고 올라가 보겠습니다.", "Vo_Guide_Card2")
    };

    private static readonly (string text, string voice)[] LavaLines =
    {
        ("앗, 용암의 열기가 매섭습니다... {PLAYER} 님, 발판을 이어 조심히 건너가겠습니다.", "Vo_Guide_Lava0"),
        ("휴, 불길이 생각보다 뜨겁군요... {PLAYER} 님, 안전한 길을 열어주십시오.", "Vo_Guide_Lava1")
    };

    private static readonly (string text, string voice)[] MonsterLines =
    {
        ("윽, 마물에게 빈틈을 보이고 말았습니다... 움직임을 잘 살피며 다시 노려보겠습니다.", "Vo_Guide_Monster0"),
        ("마물의 공격이 꽤 날카롭군요. 타이밍을 맞춰 침착하게 넘어가겠습니다.", "Vo_Guide_Monster1")
    };

    private static readonly (string text, string voice)[] SpikeLines =
    {
        ("아야... 바닥에 날카로운 가시가 숨어 있었습니다. 다음엔 타이밍을 맞춰 뛰어넘겠습니다.", "Vo_Guide_Spike0"),
        ("윽, 가시 함정에 스쳤습니다... 발끝을 더 주의하며 나아가겠습니다.", "Vo_Guide_Spike1")
    };

    private static readonly (string text, string voice)[] FallLines =
    {
        ("휴, 아찔한 추락이었습니다... {PLAYER} 님, 다행히 괜찮으니 다시 올라가 보겠습니다.", "Vo_Guide_Fall0"),
        ("발을 헛디디고 말았군요... 숨을 고르고 다시 도전하겠습니다.", "Vo_Guide_Fall1"),
        ("아직 포기하기엔 이릅니다. {PLAYER} 님과 함께라면 끝까지 오를 수 있습니다.", "Vo_Guide_Fall2")
    };

    public static HRenewGuideDialogue I { get; private set; }

    [Header("표시 요소")]
    [SerializeField] private RectTransform _boxRect;
    [SerializeField] private CanvasGroup _boxCanvasGroup;
    [SerializeField] private Image _portraitImage;
    [SerializeField] private TextMeshProUGUI _speakerText;
    [SerializeField] private TextMeshProUGUI _messageText;

    [Header("초상화")]
    [SerializeField] private Sprite _guidePortraitSprite;
    [SerializeField] private Sprite _surprisedPortraitSprite;

    [Header("자체 반응 대사")]
    [SerializeField] private bool _isReactionEnabled = true;
    [SerializeField] private int _cardReactionInterval = 3;
    [SerializeField] private int _respawnReactionInterval = 3;
    [SerializeField] private float _minReactionVoiceCooldown = 9f;

    private static int _cardAppliedCount;
    private static int _respawnCount;
    private static float _lastReactionVoiceTime = -999f;
    private static int _cardLineCursor;
    private static int _deathLineCursor;

    private Coroutine _showRoutine;

    /// <summary>안내 대사를 띄웁니다. 대사창이 씬에 없으면 아무것도 하지 않습니다.</summary>
    public static void Show(string message, float duration = 3.5f, bool isSurprised = false, string speaker = DefaultSpeaker, string voiceClip = null)
    {
        if (I != null) I.Display(message, duration, isSurprised, speaker, voiceClip);
    }

    /// <summary>{PLAYER} / {PLAYER_NAME} / {NAME}을 현재 닉네임으로 바꿉니다.</summary>
    public static string FormatPlayerName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        string nickName = HClearRecordBoard.NickName;
        string formatted = raw.Replace("{PLAYER_NAME}", nickName).Replace("{PLAYER}", nickName).Replace("{NAME}", nickName);
        return UIMsgBox.StripRichTextTags(formatted);
    }

    private void Awake()
    {
        I = this;
        if (_boxRect != null)
        {
            _shownPosY = _boxRect.anchoredPosition.y;
            _hiddenPosY = _shownPosY + SlideOffsetY;
        }
        HideImmediately();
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

    private void OnDestroy()
    {
        if (I == this) I = null;
        if (_boxRect != null) _boxRect.DOKill();
        if (_boxCanvasGroup != null) _boxCanvasGroup.DOKill();
    }

    public void Display(string message, float duration, bool isSurprised, string speaker, string voiceClip = null)
    {
        if (_showRoutine != null) StopCoroutine(_showRoutine);
        string resolvedVoice = !string.IsNullOrEmpty(voiceClip) ? voiceClip : ResolveVoiceClip(message);
        if (!string.IsNullOrEmpty(resolvedVoice))
        {
            HSoundMng.PlayVoice(resolvedVoice);
        }
        _showRoutine = StartCoroutine(ShowRoutine(FormatPlayerName(message), duration, isSurprised, speaker));
    }

    public static string ResolveVoiceClip(string message)
    {
        if (string.IsNullOrEmpty(message)) return null;
        if (message.Contains("골 돌파") || message.Contains("골 지점 돌파") || message.Contains("골 지점에 도착") || message.Contains("완벽한 승리") || message.Contains("이끌어주신 덕분") || message.Contains("무사히 도착")) return "Vo_Guide_StageClear";
        if (message.Contains("목소리")) return "Vo_Guide_Welcome";
        if (message.Contains("훈련 완료") || message.Contains("기초 훈련") || message.Contains("준비 끝났어요")) return "Vo_Guide_TutFinish";
        if (message.Contains("출격 준비") || message.Contains("준비를 마쳤습니다") || message.Contains("준비 완료") || message.Contains("준비됐어요") || message.Contains("이번 스테이지도")) return "Vo_Guide_StageStart";
        return null;
    }

    private IEnumerator ShowRoutine(string message, float duration, bool isSurprised, string speaker)
    {
        string safeSpeaker = UIMsgBox.StripRichTextTags(string.IsNullOrEmpty(speaker) ? DefaultSpeaker : speaker);
        string safeMessage = UIMsgBox.StripRichTextTags(message);
        if (_speakerText != null) _speakerText.text = safeSpeaker;
        if (_messageText != null) _messageText.text = safeMessage;
        if (_portraitImage != null)
            _portraitImage.sprite = isSurprised && _surprisedPortraitSprite != null ? _surprisedPortraitSprite : _guidePortraitSprite;

        _boxRect.gameObject.SetActive(true);
        _boxRect.DOKill();
        _boxCanvasGroup.DOKill();
        _boxRect.anchoredPosition = new Vector2(_boxRect.anchoredPosition.x, _hiddenPosY);
        _boxRect.DOAnchorPosY(_shownPosY, FadeInDuration).SetEase(Ease.OutBack).SetUpdate(true);
        _boxCanvasGroup.DOFade(1f, FadeInDuration).SetUpdate(true);

        yield return new WaitForSecondsRealtime(duration);

        _boxRect.DOAnchorPosY(_hiddenPosY, FadeOutDuration).SetEase(Ease.InQuad).SetUpdate(true);
        yield return _boxCanvasGroup.DOFade(0f, FadeOutDuration).SetUpdate(true).WaitForCompletion();

        _boxRect.gameObject.SetActive(false);
        _showRoutine = null;
    }

    private void HideImmediately()
    {
        if (_boxCanvasGroup != null)
        {
            _boxCanvasGroup.alpha = 0f;
            _boxCanvasGroup.blocksRaycasts = false;
        }
        if (_boxRect != null) _boxRect.gameObject.SetActive(false);
    }

    private void HandlePlayerRespawned()
    {
        if (!_isReactionEnabled || HTutorialVideoGuide.IsTutorialActive || HStage1InteractiveTutorial.IsActive) return;

        _respawnCount++;
        if (_respawnCount % Mathf.Max(1, _respawnReactionInterval) != 0) return;
        if (Time.unscaledTime - _lastReactionVoiceTime < _minReactionVoiceCooldown || HSoundMng.IsVoicePlaying()) return;

        (string text, string voice)[] lines;
        switch (HPlatformerPlayer.LastDeathCause)
        {
            case HPlatformerPlayer.EDeathCause.Lava:
            case HPlatformerPlayer.EDeathCause.Fire: lines = LavaLines; break;
            case HPlatformerPlayer.EDeathCause.Monster: lines = MonsterLines; break;
            case HPlatformerPlayer.EDeathCause.Spike: lines = SpikeLines; break;
            default: lines = FallLines; break;
        }
        _lastReactionVoiceTime = Time.unscaledTime;
        var chosen = lines[(_deathLineCursor++ & 0x7fffffff) % lines.Length];
        Display(chosen.text, RespawnLineDuration, true, DefaultSpeaker, chosen.voice);
    }

    private void HandleCardApplied(CardData card, PuzzleInteractableObject target)
    {
        if (!_isReactionEnabled || HTutorialVideoGuide.IsTutorialActive || HStage1InteractiveTutorial.IsActive) return;

        _cardAppliedCount++;
        if (_cardAppliedCount % Mathf.Max(1, _cardReactionInterval) != 0) return;
        if (Time.unscaledTime - _lastReactionVoiceTime < _minReactionVoiceCooldown || HSoundMng.IsVoicePlaying()) return;

        _lastReactionVoiceTime = Time.unscaledTime;
        var chosen = CardAppliedLines[(_cardLineCursor++ & 0x7fffffff) % CardAppliedLines.Length];
        Display(chosen.text, CardLineDuration, false, DefaultSpeaker, chosen.voice);
    }
}
