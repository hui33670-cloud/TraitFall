using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// 결과창. 타이틀 + 별 획득 순차 연출(DOTween) + 기록 칸 + 목표 줄 + 순위표 + 액션 버튼들. UI_PopupResult.prefab에 붙는다.
///
/// [리뉴얼] 모양은 프리팹에서 정하고(HDungeonUITheme 미사용), 모든 표시 요소는 인스펙터에서 연결한다.
/// 요청에 기록·목표·순위(HasDetails)가 있으면 칸별로 나눠 보여주고, 없으면 요약 문장(_summaryText)만 보여준다.
/// TMP 리치텍스트는 쓰지 않는다.
/// </summary>
public class UIPopupResult : UIPopupBase
{
    private const string AchievedLabel = "달성";
    private const string PreviouslyAchievedLabel = "기존 달성";
    private const string NotAchievedLabel = "실패";
    private const string GapLabel = "···";
    private static readonly int[] StarBits = { 1, 2, 4 };

    [Serializable]
    private class StatCell
    {
        public GameObject root;
        public TextMeshProUGUI labelText;
        public TextMeshProUGUI valueText;
        public GameObject badgeRoot;
        public TextMeshProUGUI badgeText;
    }

    [Serializable]
    private class GoalRow
    {
        public GameObject root;
        public Image starImage;
        public TextMeshProUGUI labelText;
        public TextMeshProUGUI stateText;
        public GameObject newBadgeRoot;
    }

    [Serializable]
    private class RankRow
    {
        public GameObject root;
        public Image highlightImage;
        public TextMeshProUGUI rankText;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI timeText;
    }

    [Header("기본")]
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;
    [SerializeField] private TextMeshProUGUI _summaryText;
    [SerializeField] private TextLocalizer _summaryLocalized;
    [SerializeField] private UIPopupButtonBar _buttonBar;

    [Header("별")]
    [SerializeField] private GameObject _starsRoot;
    [Tooltip("빈 별 자리 (처음부터 보임)")]
    [SerializeField] private Image[] _starImages = new Image[3];
    [Tooltip("획득한 별 (빈 자리 위에 스탬프처럼 찍힘)")]
    [SerializeField] private Image[] _starStampImages = new Image[3];
    [SerializeField] private Sprite _starGoldSprite;
    [SerializeField] private Sprite _starSilverSprite;

    [Header("별 스탬프 연출")]
    [SerializeField] private float _stampStartDelay = 0.2f;
    [SerializeField] private float _stampStartScale = 2.2f;
    [SerializeField] private float _stampDropDuration = 0.12f;
    [Tooltip("별끼리 시작 시간 차이. 앞 별 연출이 끝나길 기다리지 않고 겹쳐서 따다닥 찍힌다")]
    [SerializeField] private float _stampStagger = 0.08f;

    [Header("상세 (기록·목표·순위)")]
    [SerializeField] private GameObject _detailsRoot;
    [SerializeField] private StatCell[] _statCells = new StatCell[3];
    [SerializeField] private GoalRow[] _goalRows = new GoalRow[3];
    [SerializeField] private GameObject _rankingRoot;
    [SerializeField] private TextMeshProUGUI _rankValueText;
    [SerializeField] private GameObject _rankNewBadgeRoot;
    [SerializeField] private RankRow[] _rankRows = new RankRow[7];

    [Header("색")]
    [Tooltip("목표 줄의 못 딴 별 색")]
    [SerializeField] private Color _starOffColor = Color.white;
    [SerializeField] private Color _achievedColor = new Color32(251, 191, 36, 255);
    [SerializeField] private Color _previouslyAchievedColor = new Color32(168, 151, 126, 255);
    [SerializeField] private Color _notAchievedColor = new Color32(232, 112, 90, 255);
    [SerializeField] private Color _goalLabelColor = new Color32(253, 240, 214, 255);
    [SerializeField] private Color _goalLabelOffColor = new Color32(168, 151, 126, 255);
    [SerializeField] private Color _rankColor = new Color32(216, 203, 176, 255);
    [SerializeField] private Color _rankMineColor = new Color32(251, 191, 36, 255);
    [SerializeField] private Color _rankGapColor = new Color32(107, 98, 86, 255);

    private Sequence _starSequence;

    public override Type RequestType => typeof(PopupResultRequest);

    protected override bool UsesLegacyTheme => false;

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupResultRequest)request;
        ApplyResultCore(r, _titleText, _titleLocalized, _summaryText, _summaryLocalized, _buttonBar);

        bool hasDetails = r.HasDetails;
        if (_summaryText != null) _summaryText.gameObject.SetActive(!hasDetails);
        if (_detailsRoot != null) _detailsRoot.SetActive(hasDetails);
        if (hasDetails)
        {
            ApplyStats(r);
            ApplyGoals(r);
            ApplyRanking(r.ranking);
            RebuildDetailsLayout();
        }

        if (_starsRoot != null) _starsRoot.SetActive(r.showStarsAnimation);
        if (r.showStarsAnimation) PlayStarsSequence(r.starMask, r.newStarMask);
        else KillStarSequence();
    }

    // ------------------------------------------------------------------ details

    private void ApplyStats(PopupResultRequest r)
    {
        for (int i = 0; i < _statCells.Length; i++)
        {
            var cell = _statCells[i];
            if (cell == null || cell.root == null) continue;

            bool hasData = i < r.stats.Count && r.stats[i] != null;
            cell.root.SetActive(hasData);
            if (!hasData) continue;

            var stat = r.stats[i];
            if (cell.labelText != null) cell.labelText.text = stat.label ?? string.Empty;
            if (cell.valueText != null) cell.valueText.text = stat.value ?? string.Empty;

            bool hasBadge = !string.IsNullOrEmpty(stat.badge);
            if (cell.badgeRoot != null) cell.badgeRoot.SetActive(hasBadge);
            if (hasBadge && cell.badgeText != null) cell.badgeText.text = stat.badge;
        }
    }

    private void ApplyGoals(PopupResultRequest r)
    {
        for (int i = 0; i < _goalRows.Length; i++)
        {
            var row = _goalRows[i];
            if (row == null || row.root == null) continue;

            bool hasData = i < r.goals.Count && r.goals[i] != null;
            row.root.SetActive(hasData);
            if (!hasData) continue;

            var goal = r.goals[i];
            bool isOwned = goal.state != PopupResultGoalState.NotAchieved;
            bool isFailed = goal.state == PopupResultGoalState.NotAchieved;

            if (row.starImage != null)
            {
                row.starImage.sprite = isOwned ? _starGoldSprite : _starSilverSprite;
                row.starImage.color = isOwned ? Color.white : _starOffColor;
            }
            if (row.labelText != null)
            {
                row.labelText.text = goal.label ?? string.Empty;
                row.labelText.color = isOwned ? _goalLabelColor : _goalLabelOffColor;
                // 실패한 목표는 퀘스트 패널과 같이 취소선으로 확실히 표시
                if (isFailed) row.labelText.fontStyle |= FontStyles.Strikethrough;
                else row.labelText.fontStyle &= ~FontStyles.Strikethrough;
            }
            if (row.stateText != null)
            {
                switch (goal.state)
                {
                    case PopupResultGoalState.Achieved:
                        row.stateText.text = AchievedLabel;
                        row.stateText.color = _achievedColor;
                        break;
                    case PopupResultGoalState.PreviouslyAchieved:
                        row.stateText.text = PreviouslyAchievedLabel;
                        row.stateText.color = _previouslyAchievedColor;
                        break;
                    default:
                        row.stateText.text = NotAchievedLabel;
                        row.stateText.color = _notAchievedColor;
                        break;
                }
            }
            if (row.newBadgeRoot != null) row.newBadgeRoot.SetActive(goal.isNew);
        }
    }

    private void ApplyRanking(PopupResultRanking ranking)
    {
        bool hasRanking = ranking != null && ranking.rank > 0 && ranking.lines.Count > 0;
        if (_rankingRoot != null) _rankingRoot.SetActive(hasRanking);
        if (!hasRanking) return;

        if (_rankValueText != null) _rankValueText.SetText("{0}위", ranking.rank);
        if (_rankNewBadgeRoot != null) _rankNewBadgeRoot.SetActive(ranking.isNewRecord);

        for (int i = 0; i < _rankRows.Length; i++)
        {
            var row = _rankRows[i];
            if (row == null || row.root == null) continue;

            bool hasData = i < ranking.lines.Count && ranking.lines[i] != null;
            row.root.SetActive(hasData);
            if (!hasData) continue;

            var line = ranking.lines[i];
            if (row.highlightImage != null) row.highlightImage.enabled = line.isMine && !line.isGap;

            if (line.isGap)
            {
                SetRankRowTexts(row, string.Empty, GapLabel, string.Empty, _rankGapColor);
                continue;
            }

            Color color = line.isMine ? _rankMineColor : _rankColor;
            if (row.rankText != null)
            {
                row.rankText.SetText("{0}", line.rank);
                row.rankText.color = color;
            }
            SetRankRowTexts(row, null, line.name, line.time, color);
        }
    }

    private static void SetRankRowTexts(RankRow row, string rank, string name, string time, Color color)
    {
        if (row.rankText != null)
        {
            if (rank != null) row.rankText.text = rank;
            row.rankText.color = color;
        }
        if (row.nameText != null)
        {
            row.nameText.text = name ?? string.Empty;
            row.nameText.color = color;
        }
        if (row.timeText != null)
        {
            row.timeText.text = time ?? string.Empty;
            row.timeText.color = color;
        }
    }

    private void RebuildDetailsLayout()
    {
        // 순위표 유무에 따라 LeftColumn·StatsRow 폭이 달라지므로 바깥(Details) → 안쪽(StatsRow) 순으로 즉시 재계산
        if (_detailsRoot != null && _detailsRoot.transform is RectTransform detailsRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(detailsRect);

        if (_statCells != null && _statCells.Length > 0 && _statCells[0]?.root != null &&
            _statCells[0].root.transform.parent is RectTransform statsRowRect)
            LayoutRebuilder.ForceRebuildLayoutImmediate(statsRowRect);
    }

    // ------------------------------------------------------------------ stars

    private void PlayStarsSequence(int starMask, int newStarMask)
    {
        KillStarSequence();

        // 빈 자리는 처음부터 보이고, 획득한 별만 위에서 스탬프처럼 쾅 찍힌다
        int count = Mathf.Min(Mathf.Min(_starImages.Length, _starStampImages.Length), StarBits.Length);
        for (int i = 0; i < count; i++)
        {
            if (_starImages[i] != null)
            {
                _starImages[i].rectTransform.DOKill();
                _starImages[i].rectTransform.localScale = Vector3.one;
            }
            if (_starStampImages[i] != null)
            {
                _starStampImages[i].DOKill();
                _starStampImages[i].rectTransform.DOKill();
                _starStampImages[i].gameObject.SetActive(false);
            }
        }

        _starSequence = DOTween.Sequence();
        _starSequence.SetUpdate(true); // 일시정지/TimeScale 0 상태에서도 재생
        // 별마다 같은 연출을 시작 시간만 _stampStagger씩 늦춰 겹쳐 재생 (Insert = 시퀀스 안 절대 시간)
        int stampOrder = 0;
        for (int i = 0; i < count; i++)
        {
            var stampImage = _starStampImages[i];
            var slotImage = _starImages[i];
            if (stampImage == null || (starMask & StarBits[i]) == 0) continue;

            bool isNew = (newStarMask & StarBits[i]) != 0;
            var stampRect = stampImage.rectTransform;
            float startTime = _stampStartDelay + stampOrder * _stampStagger;
            float hitTime = startTime + _stampDropDuration;
            stampOrder++;

            _starSequence.InsertCallback(startTime, () =>
            {
                stampImage.gameObject.SetActive(true);
                stampRect.localScale = Vector3.one * _stampStartScale;
                stampImage.color = new Color(1f, 1f, 1f, 0f);
            });

            // 크게 떠 있다가 빠르게 내려찍기
            _starSequence.Insert(startTime, stampRect.DOScale(1f, _stampDropDuration).SetEase(Ease.InQuad));
            _starSequence.Insert(startTime, stampImage.DOFade(1f, _stampDropDuration * 0.6f));

            // 찍히는 순간: 소리 + 자리 눌림 + 살짝 튕김
            _starSequence.InsertCallback(hitTime, HSoundMng.PlayButtonClick);
            if (slotImage != null)
                _starSequence.Insert(hitTime, slotImage.rectTransform.DOPunchScale(Vector3.one * -0.12f, 0.14f, 1, 0f));
            _starSequence.Insert(hitTime, stampRect.DOPunchScale(Vector3.one * (isNew ? 0.18f : 0.1f), 0.14f, 1, 0f));
        }
    }

    private void KillStarSequence()
    {
        if (_starSequence != null && _starSequence.IsActive())
            _starSequence.Kill();
        _starSequence = null;
    }

    private void OnDisable()
    {
        KillStarSequence();
    }

    private void OnDestroy()
    {
        KillStarSequence();
    }
}
