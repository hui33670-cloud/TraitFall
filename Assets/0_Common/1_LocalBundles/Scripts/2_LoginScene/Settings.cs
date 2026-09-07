using System.Collections;
using UnityEngine;

public class Settings : MonoBehaviour
{
    [SerializeField] private KeyBindingPanel _keyBindingPanel;
    [SerializeField] private HLanguagePanel _languagePanel;

    public void Open()
    {
        gameObject.SetActive(true);
        _keyBindingPanel?.gameObject?.SetActive(true);
        _languagePanel?.gameObject?.SetActive(true);
    }

    public void Close()
    {
        _keyBindingPanel?.Close();
        gameObject.SetActive(false);
    }
}