using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// 타이틀 + 별 획득 순차 연출(DOTween) + 요약 + 액션 버튼들. UI_PopupResult.prefab에 붙는다.
/// </summary>
public class UIPopupResult : UIPopupBase
{
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;
    [SerializeField] private TextMeshProUGUI _summaryText;
    [SerializeField] private TextLocalizer _summaryLocalized;
    [SerializeField] private UIPopupButtonBar _buttonBar;

    private RectTransform _starsContainer;
    private readonly List<TextMeshProUGUI> _starTexts = new List<TextMeshProUGUI>();
    private readonly List<TextMeshProUGUI> _subLabelTexts = new List<TextMeshProUGUI>();
    private readonly List<RectTransform> _starRoots = new List<RectTransform>();
    private Sequence _starSequence;
    private Vector2 _defaultSummaryOffsetMax;
    private bool _hasDefaultSummaryOffset;

    public override Type RequestType => typeof(PopupResultRequest);

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupResultRequest)request;
        ApplyResultCore(r, _titleText, _titleLocalized, _summaryText, _summaryLocalized, _buttonBar);

        if (_summaryText != null && !_hasDefaultSummaryOffset)
        {
            _defaultSummaryOffsetMax = _summaryText.rectTransform.offsetMax;
            _hasDefaultSummaryOffset = true;
        }

        if (r.showStarsAnimation)
        {
            EnsureStarsUI();
            if (_starsContainer != null) _starsContainer.gameObject.SetActive(true);
            if (_summaryText != null)
            {
                // 별 컨테이너가 상단에 들어가므로 요약 텍스트 시작 위치를 아래로 살짝 내림
                _summaryText.rectTransform.offsetMax = new Vector2(_defaultSummaryOffsetMax.x, -145f);
            }
            PlayStarsSequence(r.starMask, r.newStarMask);
        }
        else
        {
            if (_starsContainer != null) _starsContainer.gameObject.SetActive(false);
            if (_summaryText != null && _hasDefaultSummaryOffset)
            {
                _summaryText.rectTransform.offsetMax = _defaultSummaryOffsetMax;
            }
        }
    }

    private void EnsureStarsUI()
    {
        if (_starsContainer != null) return;
        if (_titleText == null) return;

        Transform parent = _titleText.transform.parent; // Panel
        if (parent == null) parent = transform;

        var containerGO = new GameObject("StarsContainer", typeof(RectTransform));
        _starsContainer = containerGO.GetComponent<RectTransform>();
        _starsContainer.SetParent(parent, false);
        _starsContainer.anchorMin = new Vector2(0.5f, 1f);
        _starsContainer.anchorMax = new Vector2(0.5f, 1f);
        _starsContainer.pivot = new Vector2(0.5f, 0.5f);
        _starsContainer.anchoredPosition = new Vector2(0f, -92f);
        _starsContainer.sizeDelta = new Vector2(360f, 60f);

        // Title 텍스트 뒤, Summary 앞에 위치하도록 Sibling 순서 조정
        int titleIndex = _titleText.transform.GetSiblingIndex();
        _starsContainer.SetSiblingIndex(titleIndex + 1);

        string[] subLabels = new string[] { "던전 돌파", "낙하 2회 이하", "기준 시간 내" };
        float[] xPositions = new float[] { -95f, 0f, 95f };

        for (int i = 0; i < 3; i++)
        {
            var slotGO = new GameObject($"StarSlot_{i + 1}", typeof(RectTransform));
            var slotRect = slotGO.GetComponent<RectTransform>();
            slotRect.SetParent(_starsContainer, false);
            slotRect.anchorMin = new Vector2(0.5f, 0.5f);
            slotRect.anchorMax = new Vector2(0.5f, 0.5f);
            slotRect.pivot = new Vector2(0.5f, 0.5f);
            slotRect.anchoredPosition = new Vector2(xPositions[i], 0f);
            slotRect.sizeDelta = new Vector2(90f, 56f);
            _starRoots.Add(slotRect);

            // 1. 별 텍스트 (★ / ☆)
            var starGO = new GameObject("StarText", typeof(RectTransform));
            var starRect = starGO.GetComponent<RectTransform>();
            starRect.SetParent(slotRect, false);
            starRect.anchorMin = new Vector2(0.5f, 1f);
            starRect.anchorMax = new Vector2(0.5f, 1f);
            starRect.pivot = new Vector2(0.5f, 1f);
            starRect.anchoredPosition = new Vector2(0f, 0f);
            starRect.sizeDelta = new Vector2(80f, 38f);

            var starTMP = starGO.AddComponent<TextMeshProUGUI>();
            if (_titleText.font != null) starTMP.font = _titleText.font;
            starTMP.fontSize = 38f;
            starTMP.alignment = TextAlignmentOptions.Center;
            starTMP.raycastTarget = false;
            starTMP.text = "<color=#4B5563>☆</color>";
            _starTexts.Add(starTMP);

            // 2. 소제목 태그 (돌파 / 낙하 / 시간)
            var subGO = new GameObject("SubLabel", typeof(RectTransform));
            var subRect = subGO.GetComponent<RectTransform>();
            subRect.SetParent(slotRect, false);
            subRect.anchorMin = new Vector2(0.5f, 0f);
            subRect.anchorMax = new Vector2(0.5f, 0.5f);
            subRect.pivot = new Vector2(0.5f, 0f);
            subRect.anchoredPosition = new Vector2(0f, -4f);
            subRect.sizeDelta = new Vector2(90f, 18f);

            var subTMP = subGO.AddComponent<TextMeshProUGUI>();
            if (_titleText.font != null) subTMP.font = _titleText.font;
            subTMP.fontSize = 11.5f;
            subTMP.alignment = TextAlignmentOptions.Center;
            subTMP.raycastTarget = false;
            subTMP.text = $"<color=#A0AAB8>{subLabels[i]}</color>";
            _subLabelTexts.Add(subTMP);
        }
    }

    private void PlayStarsSequence(int starMask, int newStarMask)
    {
        if (_starSequence != null && _starSequence.IsActive())
        {
            _starSequence.Kill();
            _starSequence = null;
        }

        // 초기 상태: 모든 별 슬롯 크기를 0으로 축소
        for (int i = 0; i < _starRoots.Count; i++)
        {
            _starRoots[i].localScale = Vector3.zero;
        }

        _starSequence = DOTween.Sequence();
        _starSequence.SetUpdate(true); // 일시정지/TimeScale 0 상태에서도 부드럽게 재생
        _starSequence.AppendInterval(0.15f); // 팝업 오픈 모달 안착 대기

        int[] bits = new int[] { 1, 2, 4 };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            int bit = bits[i];
            bool isEarned = (starMask & bit) != 0;
            bool isNew = (newStarMask & bit) != 0;
            var root = _starRoots[index];
            var starText = _starTexts[index];
            var subText = _subLabelTexts[index];

            _starSequence.AppendCallback(() =>
            {
                if (isEarned)
                {
                    starText.text = "<color=#FBBF24>★</color>";
                    subText.text = $"<color=#FDE68A>{subText.text.Replace("<color=#A0AAB8>", "").Replace("</color>", "")}</color>";
                    HSoundMng.PlayButtonClick();
                }
                else
                {
                    starText.text = "<color=#4B5563>☆</color>";
                }
            });

            // OutBack 이징으로 통통 튀며 등장
            _starSequence.Append(root.DOScale(Vector3.one, 0.30f).SetEase(Ease.OutBack));

            if (isEarned)
            {
                // 달성한 별은 번쩍이는 펀치 모션 부여
                float punchStrength = isNew ? 0.48f : 0.32f;
                _starSequence.Append(root.DOPunchScale(Vector3.one * punchStrength, 0.24f, 5, 0.5f));
            }

            _starSequence.AppendInterval(0.10f); // 다음 별 등장까지 리드미컬한 간격
        }
    }

    private void OnDisable()
    {
        if (_starSequence != null && _starSequence.IsActive())
        {
            _starSequence.Kill();
            _starSequence = null;
        }
    }

    private void OnDestroy()
    {
        if (_starSequence != null && _starSequence.IsActive())
        {
            _starSequence.Kill();
            _starSequence = null;
        }
    }
}
