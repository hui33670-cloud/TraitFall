using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>
/// MsgBox 버튼 하나(Ok/Cancel/Apply/Custom 공용).
/// [리뉴얼] 버튼 배경·크기·글꼴은 프리팹(UI_MsgBoxBtnGroup)에서 정하고,
/// 코드는 동작 종류에 따라 글자 색만 바꿉니다: 확인(황금), 위험(초기화·나가기 등, 주홍), 취소(모래색).
/// </summary>
public class UIMsgBoxBtnGroup : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private TextMeshProUGUI _labelText;
    [SerializeField] private TextLocalizer _labelLocalized;

    [Header("[글자 색]")]
    [SerializeField] private Color _primaryLabelColor = new Color32(255, 200, 110, 255);
    [SerializeField] private Color _dangerLabelColor = new Color32(240, 120, 96, 255);
    [SerializeField] private Color _cancelLabelColor = new Color32(214, 196, 168, 255);

    public void Setup(MsgBoxButtonData data, Action<MsgBoxButtonData> onClick)
    {
        string plainLabel = UIMsgBox.StripRichTextTags(data.label) ?? string.Empty;
        if (!string.IsNullOrEmpty(data.labelKey) && _labelLocalized != null)
        {
            _labelLocalized.SetKey(data.labelKey);
        }
        else if (_labelText != null)
        {
            _labelText.text = plainLabel;
        }

        // 위험 동작(초기화/나가기/삭제/포기) vs 취소 vs 일반 확인
        bool isDanger = plainLabel.Contains("초기화") || plainLabel.Contains("나가기") || plainLabel.Contains("삭제") || plainLabel.Contains("포기");
        bool isCancel = data.type == MsgBoxButtonType.Cancel || plainLabel.Contains("취소") || plainLabel.Contains("머무르기") || plainLabel.Contains("계속");

        if (_labelText != null)
        {
            if (isDanger) _labelText.color = _dangerLabelColor;
            else if (isCancel) _labelText.color = _cancelLabelColor;
            else _labelText.color = _primaryLabelColor;
        }

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() =>
        {
            HSoundMng.PlayButtonClick();
            transform.DOKill();
            transform.DOPunchScale(new Vector3(-0.06f, -0.06f, 0f), 0.15f, 10, 1)
                .SetUpdate(true)
                .OnComplete(() => onClick(data));
        });
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        transform.DOScale(1.04f, 0.12f).SetUpdate(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        transform.DOScale(1.0f, 0.12f).SetUpdate(true);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        transform.DOScale(0.96f, 0.08f).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        transform.DOScale(1.0f, 0.08f).SetUpdate(true);
    }
}
