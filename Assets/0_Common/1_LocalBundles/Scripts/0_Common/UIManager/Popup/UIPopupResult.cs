using System;
using TMPro;
using UnityEngine;
using kgsh.localization;

/// <summary>타이틀 + 요약 + 액션 버튼들. UI_PopupResult.prefab에 붙는다.</summary>
public class UIPopupResult : UIPopupBase
{
    [SerializeField] private TextMeshProUGUI _titleText;
    [SerializeField] private TextLocalizer _titleLocalized;
    [SerializeField] private TextMeshProUGUI _summaryText;
    [SerializeField] private TextLocalizer _summaryLocalized;
    [SerializeField] private UIPopupButtonBar _buttonBar;

    public override Type RequestType => typeof(PopupResultRequest);

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupResultRequest)request;
        ApplyResultCore(r, _titleText, _titleLocalized, _summaryText, _summaryLocalized, _buttonBar);
    }
}
