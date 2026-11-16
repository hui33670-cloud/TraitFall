using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 리뉴얼 HUD의 스테이지 퀘스트(별 3개 목표) 패널.
/// ★1 골인 지점 도달 / ★2 추락 N회 이하 / ★3 기준 시간 안에 클리어.
/// 리본 헤더를 누르면 본문이 펼쳐지고 접힙니다. 스테이지 시작 시 잠깐 펼쳐 목표를 보여준 뒤 접습니다.
/// 별 상태는 스프라이트/색으로, 상태 문구는 TMP 색으로 표시합니다(리치텍스트 미사용).
/// HRenewStageHUD가 Begin / Refresh를 호출합니다.
/// </summary>
public class HRenewQuestPanel : MonoBehaviour
{
    private const int GoalCount = 3;
    private const float AutoPeekDelay = 2.3f;
    private const float AutoCollapseDelay = 4.5f;
    private const float ExpandDuration = 0.34f;
    private const float CollapseDuration = 0.24f;
    private const int WarningRemainSeconds = 10;

    [Header("헤더")]
    [SerializeField] private Button _headerButton;
    [SerializeField] private RectTransform _arrowRect;
    [Tooltip("헤더의 별 요약 3개(아직 지킬 수 있는 별)")]
    [SerializeField] private Image[] _headerStarImages = new Image[GoalCount];

    [Header("본문")]
    [SerializeField] private RectTransform _bodyRect;
    [SerializeField] private CanvasGroup _bodyCanvasGroup;
    [SerializeField] private float _bodyHeight = 160f;
    [SerializeField] private Image[] _rowStarImages = new Image[GoalCount];
    [SerializeField] private TextMeshProUGUI[] _rowLabelTexts = new TextMeshProUGUI[GoalCount];
    [SerializeField] private TextMeshProUGUI[] _rowStateTexts = new TextMeshProUGUI[GoalCount];
    [SerializeField] private TextMeshProUGUI _recordText;

    [Header("별 스프라이트 / 색")]
    [SerializeField] private Sprite _starGoldSprite;
    [SerializeField] private Sprite _starSilverSprite;
    [SerializeField] private Color _starLostColor = new Color(0.62f, 0.32f, 0.32f, 1f);
    [SerializeField] private Color _starNoneColor = new Color(0.55f, 0.52f, 0.58f, 0.7f);

    [Header("상태 문구 색")]
    [SerializeField] private Color _progressColor = new Color32(214, 203, 184, 255);
    [SerializeField] private Color _okColor = new Color32(134, 239, 172, 255);
    [SerializeField] private Color _warningColor = new Color32(252, 211, 77, 255);
    [SerializeField] private Color _failColor = new Color32(248, 113, 113, 255);
    [SerializeField] private Color _recordColor = new Color32(196, 182, 160, 255);

    [Header("퀘스트 문구 색")]
    [SerializeField] private Color _labelColor = new Color32(253, 240, 214, 255);
    [Tooltip("실패한 퀘스트 문구 색 (취소선과 함께 표시)")]
    [SerializeField] private Color _failedLabelColor = new Color32(128, 118, 132, 255);

    private readonly char[] _remainBuffer = new char[16];
    private readonly char[] _deathBuffer = new char[16];
    private WaitForSeconds _autoPeekWait;
    private WaitForSeconds _autoCollapseWait;
    private Coroutine _autoPeekRoutine;

    private int _stageNumber;
    private float _parTime;
    private int _maxDeaths;
    private bool _isExpanded;
    private bool _isUserToggled;

    private int _shownDeaths = -1;
    private int _shownRemainSeconds = int.MinValue;
    private int _shownHeaderMask = -1;

    private void Awake()
    {
        _autoPeekWait = new WaitForSeconds(AutoPeekDelay);
        _autoCollapseWait = new WaitForSeconds(AutoCollapseDelay);
        if (_headerButton != null) _headerButton.onClick.AddListener(OnClickHeader);
        SetExpanded(false, false);
    }

    private void OnDestroy()
    {
        if (_headerButton != null) _headerButton.onClick.RemoveListener(OnClickHeader);
        if (_bodyRect != null) _bodyRect.DOKill();
        if (_bodyCanvasGroup != null) _bodyCanvasGroup.DOKill();
        if (_arrowRect != null) _arrowRect.DOKill();
    }

    /// <summary>새 스테이지(또는 재시작) 시작 시 목표를 설정하고 잠깐 펼쳐 보여줍니다.</summary>
    public void Begin(int stageNumber, float parTime, int maxDeaths)
    {
        _stageNumber = stageNumber;
        _parTime = parTime;
        _maxDeaths = Mathf.Max(0, maxDeaths);
        _shownDeaths = -1;
        _shownRemainSeconds = int.MinValue;
        _shownHeaderMask = -1;

        gameObject.SetActive(true);
        SetRowLabels();
        RefreshRecordLine();
        SetExpanded(false, false);

        if (_autoPeekRoutine != null) StopCoroutine(_autoPeekRoutine);
        _autoPeekRoutine = StartCoroutine(AutoPeekRoutine());
    }

    /// <summary>매 프레임 호출. 값이 바뀐 항목만 갱신합니다.</summary>
    public void Refresh(float elapsedTime, int deathCount)
    {
        bool isDeathOk = deathCount <= _maxDeaths;
        bool hasTimeGoal = _parTime > 0f;
        int remainSeconds = hasTimeGoal ? Mathf.CeilToInt(_parTime - elapsedTime) : 0;
        bool isTimeOk = hasTimeGoal && remainSeconds >= 0;

        if (deathCount != _shownDeaths)
        {
            _shownDeaths = deathCount;
            SetStar(_rowStarImages[1], isDeathOk ? StarState.Gold : StarState.Lost);
            SetLabelFailed(1, !isDeathOk);
            var state = _rowStateTexts[1];
            if (state != null)
            {
                if (isDeathOk)
                {
                    int length = WriteDeathProgress(_deathBuffer, deathCount, _maxDeaths);
                    state.SetCharArray(_deathBuffer, 0, length);
                    state.color = _okColor;
                }
                else
                {
                    state.text = "실패";
                    state.color = _failColor;
                }
            }
        }

        if (hasTimeGoal && remainSeconds != _shownRemainSeconds)
        {
            _shownRemainSeconds = remainSeconds;
            SetStar(_rowStarImages[2], isTimeOk ? StarState.Gold : StarState.Lost);
            SetLabelFailed(2, !isTimeOk);
            var state = _rowStateTexts[2];
            if (state != null)
            {
                if (isTimeOk)
                {
                    int length = WriteRemain(_remainBuffer, remainSeconds);
                    state.SetCharArray(_remainBuffer, 0, length);
                    state.color = remainSeconds > WarningRemainSeconds ? _okColor : _warningColor;
                }
                else
                {
                    state.text = "시간 초과";
                    state.color = _failColor;
                }
            }
        }

        // 헤더 요약: 퀘스트 순서와 관계없이 아직 지킬 수 있는 별을 왼쪽부터 채우고, 잃은 별은 오른쪽부터 꺼짐
        int goldCount = 1 + (isDeathOk ? 1 : 0) + (isTimeOk ? 1 : 0);
        int possibleCount = hasTimeGoal ? GoalCount : GoalCount - 1;
        int headerMask = goldCount * 10 + possibleCount;
        if (headerMask != _shownHeaderMask)
        {
            _shownHeaderMask = headerMask;
            for (int i = 0; i < _headerStarImages.Length; i++)
            {
                StarState state = i < goldCount ? StarState.Gold : (i < possibleCount ? StarState.Lost : StarState.None);
                SetStar(_headerStarImages[i], state);
            }
        }
    }

    private void SetRowLabels()
    {
        for (int i = 0; i < GoalCount; i++) SetLabelFailed(i, false);

        SetStar(_rowStarImages[0], StarState.Gold);
        SetLabel(0, "골인 지점 도달");
        SetState(0, "진행 중", _progressColor);

        SetLabel(1, _maxDeaths == 0 ? "한 번도 떨어지지 않기" : "추락 " + _maxDeaths + "회 이하");

        if (_parTime > 0f)
        {
            SetLabel(2, FormatTime(Mathf.CeilToInt(_parTime)) + " 안에 클리어");
        }
        else
        {
            SetLabel(2, "시간 목표 없음");
            SetState(2, string.Empty, _progressColor);
            SetStar(_rowStarImages[2], StarState.None);
        }
    }

    private void RefreshRecordLine()
    {
        if (_recordText == null) return;
        _recordText.color = _recordColor;

        var record = HStageRecordStore.Get(_stageNumber);
        if (record == null || record.clearCount <= 0)
        {
            _recordText.text = "첫 도전 — 별 3개를 노려보세요!";
            return;
        }

        int stars = HStageRecordStore.CountStars(record.starMask);
        string starText = new string('★', stars) + new string('☆', GoalCount - stars);
        _recordText.text = record.bestTime > 0f
            ? "최고 기록 " + starText + " " + FormatTime(Mathf.FloorToInt(record.bestTime))
            : "최고 기록 " + starText;
    }

    private void OnClickHeader()
    {
        _isUserToggled = true;
        HSoundMng.PlayButtonClick();
        SetExpanded(!_isExpanded, true);
    }

    private IEnumerator AutoPeekRoutine()
    {
        _isUserToggled = false;
        yield return _autoPeekWait;
        if (!_isUserToggled) SetExpanded(true, true);
        yield return _autoCollapseWait;
        if (!_isUserToggled) SetExpanded(false, true);
        _autoPeekRoutine = null;
    }

    private void SetExpanded(bool isExpanded, bool isAnimated)
    {
        _isExpanded = isExpanded;
        if (_bodyRect == null || _bodyCanvasGroup == null) return;

        float targetHeight = isExpanded ? _bodyHeight : 0f;
        float targetAlpha = isExpanded ? 1f : 0f;
        float targetRotation = isExpanded ? 180f : 0f;

        _bodyRect.DOKill();
        _bodyCanvasGroup.DOKill();
        if (_arrowRect != null) _arrowRect.DOKill();
        _bodyCanvasGroup.blocksRaycasts = false;

        if (!isAnimated)
        {
            _bodyRect.sizeDelta = new Vector2(_bodyRect.sizeDelta.x, targetHeight);
            _bodyCanvasGroup.alpha = targetAlpha;
            if (_arrowRect != null) _arrowRect.localRotation = Quaternion.Euler(0f, 0f, targetRotation);
            return;
        }

        float duration = isExpanded ? ExpandDuration : CollapseDuration;
        _bodyRect.DOSizeDelta(new Vector2(_bodyRect.sizeDelta.x, targetHeight), duration)
            .SetEase(isExpanded ? Ease.OutBack : Ease.InQuad);
        _bodyCanvasGroup.DOFade(targetAlpha, isExpanded ? 0.22f : 0.18f).SetDelay(isExpanded ? 0.04f : 0f);
        if (_arrowRect != null)
            _arrowRect.DOLocalRotate(new Vector3(0f, 0f, targetRotation), 0.25f).SetEase(Ease.OutQuad);
    }

    private enum StarState { Gold, Lost, None }

    private void SetStar(Image starImage, StarState state)
    {
        if (starImage == null) return;
        switch (state)
        {
            case StarState.Gold:
                starImage.sprite = _starGoldSprite;
                starImage.color = Color.white;
                break;
            case StarState.Lost:
                starImage.sprite = _starSilverSprite;
                starImage.color = _starLostColor;
                break;
            default:
                starImage.sprite = _starSilverSprite;
                starImage.color = _starNoneColor;
                break;
        }
    }

    private void SetLabel(int index, string label)
    {
        if (_rowLabelTexts[index] != null) _rowLabelTexts[index].text = label;
    }

    /// <summary>실패한 퀘스트 문구는 회색 + 취소선으로 표시합니다(리치텍스트 대신 fontStyle 사용).</summary>
    private void SetLabelFailed(int index, bool isFailed)
    {
        var text = _rowLabelTexts[index];
        if (text == null) return;
        text.color = isFailed ? _failedLabelColor : _labelColor;
        if (isFailed) text.fontStyle |= FontStyles.Strikethrough;
        else text.fontStyle &= ~FontStyles.Strikethrough;
    }

    private void SetState(int index, string state, Color color)
    {
        var text = _rowStateTexts[index];
        if (text == null) return;
        text.text = state;
        text.color = color;
    }

    private static string FormatTime(int totalSeconds)
    {
        totalSeconds = Mathf.Max(0, totalSeconds);
        return (totalSeconds / 60) + ":" + (totalSeconds % 60).ToString("00");
    }

    /// <summary>"남은 m:ss"</summary>
    private static int WriteRemain(char[] buffer, int remainSeconds)
    {
        buffer[0] = '남';
        buffer[1] = '은';
        buffer[2] = ' ';
        int minutes = remainSeconds / 60;
        int seconds = remainSeconds % 60;
        int index = 3;
        if (minutes >= 10) buffer[index++] = (char)('0' + minutes / 10 % 10);
        buffer[index++] = (char)('0' + minutes % 10);
        buffer[index++] = ':';
        buffer[index++] = (char)('0' + seconds / 10);
        buffer[index++] = (char)('0' + seconds % 10);
        return index;
    }

    /// <summary>"d/max"</summary>
    private static int WriteDeathProgress(char[] buffer, int deaths, int maxDeaths)
    {
        int index = WriteInt(buffer, 0, deaths);
        buffer[index++] = '/';
        return WriteInt(buffer, index, maxDeaths);
    }

    private static int WriteInt(char[] buffer, int index, int value)
    {
        if (value < 0) value = 0;
        if (value >= 100) buffer[index++] = (char)('0' + value / 100 % 10);
        if (value >= 10) buffer[index++] = (char)('0' + value / 10 % 10);
        buffer[index++] = (char)('0' + value % 10);
        return index;
    }
}
