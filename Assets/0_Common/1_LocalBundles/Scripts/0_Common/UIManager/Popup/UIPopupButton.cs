using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using kgsh.localization;

/// <summary>팝업 버튼 하나(결과창·보상창 공용). UI_PopupButton.prefab에 붙는다.</summary>
public class UIPopupButton : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private TextMeshProUGUI _labelText;
    [SerializeField] private TextLocalizer _labelLocalized;

    public void Setup(PopupButton data, Action<PopupButton> onClicked)
    {
        if (!string.IsNullOrEmpty(data.labelKey) && _labelLocalized != null)
        {
            _labelLocalized.SetKey(data.labelKey);
        }
        else if (_labelText != null)
        {
            string label = data.label ?? string.Empty;
            _labelText.text = _labelText.richText ? label : UIMsgBox.StripRichTextTags(label);
        }

        _button.onClick.RemoveAllListeners();
        _button.onClick.AddListener(() => onClicked?.Invoke(data));
    }
}
