using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>메시지 + 확인 버튼 1개 팝업. UI_PopupMessage.prefab에 붙는다.</summary>
public class UIPopupMessage : UIPopupBase
{
    [SerializeField] private TextMeshProUGUI _messageText;
    [SerializeField] private TextLocalizer _messageLocalized;

    [SerializeField] private Button _confirmButton;
    [SerializeField] private TextMeshProUGUI _confirmLabelText;
    [SerializeField] private TextLocalizer _confirmLabelLocalized;

    public override Type RequestType => typeof(PopupMessageRequest);

    protected override void Apply(UIPopupRequest request)
    {
        var r = (PopupMessageRequest)request;

        SetLocalizedText(_messageText, _messageLocalized, r.messageKey, r.message);

        string confirmPlain = !string.IsNullOrEmpty(r.confirmLabel) ? r.confirmLabel : "확인";
        SetLocalizedText(_confirmLabelText, _confirmLabelLocalized, r.confirmLabelKey, confirmPlain);

        _confirmButton.onClick.RemoveAllListeners();
        _confirmButton.onClick.AddListener(() =>
        {
            r.onConfirm?.Invoke();
            RequestClose();
        });
    }
}
