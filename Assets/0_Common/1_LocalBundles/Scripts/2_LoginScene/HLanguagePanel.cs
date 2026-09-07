using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// 언어 선택 패널. 드롭다운 옵션은 각 언어의 자체 이름(한국어/English)으로 고정 표기하고,
/// 선택 시 LocalizationSettings.SelectedLocale을 전환합니다.
/// </summary>
public class HLanguagePanel : MonoBehaviour
{
    static readonly string[] LocaleCodes = { "ko-KR", "en" };
    static readonly string[] DisplayNames = { "한국어", "English" };

    public TMP_Dropdown languageDropdown;

    void Start()
    {
        languageDropdown.ClearOptions();
        var options = new List<TMP_Dropdown.OptionData>();
        foreach (var name in DisplayNames)
            options.Add(new TMP_Dropdown.OptionData(name));
        languageDropdown.AddOptions(options);

        var currentCode = LocalizationSettings.SelectedLocale != null
            ? LocalizationSettings.SelectedLocale.Identifier.Code
            : LocaleCodes[0];
        int currentIndex = Array.IndexOf(LocaleCodes, currentCode);
        languageDropdown.SetValueWithoutNotify(currentIndex >= 0 ? currentIndex : 0);

        languageDropdown.onValueChanged.AddListener(OnValueChanged);
    }

    void OnValueChanged(int index)
    {
        if (index < 0 || index >= LocaleCodes.Length)
            return;

        Locale target = null;
        foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
        {
            if (locale.Identifier.Code == LocaleCodes[index])
                target = locale;
        }

        if (target != null)
            LocalizationSettings.SelectedLocale = target;
    }
}
