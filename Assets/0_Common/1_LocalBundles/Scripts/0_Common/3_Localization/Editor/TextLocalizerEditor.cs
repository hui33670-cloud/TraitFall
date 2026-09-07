using System.Collections.Generic;
using kgsh.localization;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

/// <summary>
/// TextLocalizer 커스텀 인스펙터. 에디트 모드 미리보기 언어를
/// 프로젝트에 등록된 로케일 "코드" 드롭다운으로 선택하게 한다(직접 문자열 입력 방지).
/// </summary>
[CustomEditor(typeof(TextLocalizer))]
public class TextLocalizerEditor : Editor
{
    const string PreviewCodeField = "_editorPreviewLocaleCode";
    const string ProjectLocaleLabel = "(Project Locale)";

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        var iterator = serializedObject.GetIterator();
        iterator.NextVisible(true); // m_Script

        while (iterator.NextVisible(false))
        {
            if (iterator.name == PreviewCodeField)
                DrawLocaleCodeDropdown(iterator);
            else
                EditorGUILayout.PropertyField(iterator, true);
        }

        serializedObject.ApplyModifiedProperties();
    }

    static void DrawLocaleCodeDropdown(SerializedProperty codeProperty)
    {
        var codes = new List<string> { string.Empty };
        var labels = new List<string> { ProjectLocaleLabel };

        foreach (var locale in LocalizationEditorSettings.GetLocales())
        {
            codes.Add(locale.Identifier.Code);
            labels.Add($"{locale.LocaleName}  ({locale.Identifier.Code})");
        }

        int current = codes.IndexOf(codeProperty.stringValue);
        if (current < 0)
        {
            // 목록에 없는 코드(에셋 삭제 등) — 값을 보존한 채 임시 항목으로 노출
            codes.Add(codeProperty.stringValue);
            labels.Add($"{codeProperty.stringValue}  (없음)");
            current = codes.Count - 1;
        }

        int next = EditorGUILayout.Popup(
            new GUIContent("Editor Preview Locale", "에디트 모드(Play 전) 미리보기 언어. Play 중에는 무시됨."),
            current, labels.ToArray());

        if (next != current)
            codeProperty.stringValue = codes[next];
    }
}
