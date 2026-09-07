using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

public class GoogleSheetKeyValueItem : UIBehaviour
{
    [SerializeField] private TMP_Text _keyText;
    [SerializeField] private TMP_Text _valueText;

    public void SetData(string key, string value)
    {
        _keyText.text = key;
        _valueText.text = int.TryParse(value, out int intValue) ? intValue.ToString("N0") : value;
    }
}