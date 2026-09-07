using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public class CreateScriptWindow : EditorWindow
{
    static readonly Regex ValidClassNameRegex = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$");

    string _className = "";
    ScriptTemplateType _templateType;

    public static void Open(ScriptTemplateType templateType)
    {
        var window = GetWindow<CreateScriptWindow>(true, "새 스크립트 생성", true);
        window.minSize = new Vector2(360f, 140f);
        window._templateType = templateType;
        window._className = "";
        window.ShowUtility();
    }

    [MenuItem("BasicSample/새 스크립트 (MonoBehaviour)...", false, 1)]
    static void OpenMonoBehaviourMenu()
    {
        Open(ScriptTemplateType.MonoBehaviour);
    }

    [MenuItem("BasicSample/새 스크립트 (MonoBehaviour)...", true)]
    static bool ValidateOpenMonoBehaviourMenu()
    {
        return HasValidSelection();
    }

    [MenuItem("BasicSample/새 스크립트 (Singleton)...", false, 2)]
    static void OpenSingletonMenu()
    {
        Open(ScriptTemplateType.Singleton);
    }

    [MenuItem("BasicSample/새 스크립트 (Singleton)...", true)]
    static bool ValidateOpenSingletonMenu()
    {
        return HasValidSelection();
    }

    static bool HasValidSelection()
    {
        return Selection.activeObject != null
            && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(Selection.activeObject));
    }

    void OnGUI()
    {
        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("템플릿", _templateType == ScriptTemplateType.Singleton
            ? "Singleton"
            : "MonoBehaviour");
        EditorGUILayout.LabelField("저장 폴더", GetTargetFolder());

        EditorGUILayout.Space(8f);
        GUI.SetNextControlName("ClassNameField");
        _className = EditorGUILayout.TextField("클래스 이름", _className);

        EditorGUILayout.Space(12f);

        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("취소", GUILayout.Width(80f)))
            Close();

        if (GUILayout.Button("생성", GUILayout.Width(80f)))
            TryCreateScript();

        EditorGUILayout.EndHorizontal();

        if (Event.current.type == EventType.KeyDown
            && Event.current.keyCode == KeyCode.Return
            && GUI.GetNameOfFocusedControl() == "ClassNameField")
        {
            TryCreateScript();
            Event.current.Use();
        }
    }

    void OnEnable()
    {
        EditorApplication.delayCall += FocusClassNameField;
    }

    void FocusClassNameField()
    {
        if (this == null)
            return;

        Focus();
        EditorGUI.FocusTextInControl("ClassNameField");
    }

    void TryCreateScript()
    {
        var className = _className?.Trim();
        if (!ValidateClassName(className, out var errorMessage))
        {
            EditorUtility.DisplayDialog("스크립트 생성", errorMessage, "확인");
            return;
        }

        var folder = GetTargetFolder();
        var filePath = $"{folder}/{className}.cs";

        if (File.Exists(filePath))
        {
            EditorUtility.DisplayDialog("스크립트 생성",
                $"이미 같은 이름의 파일이 있습니다.\n{filePath}", "확인");
            return;
        }

        if (char.IsLower(className[0]))
        {
            if (!EditorUtility.DisplayDialog("스크립트 생성",
                    "클래스 이름은 PascalCase(첫 글자 대문자)를 권장합니다.\n그래도 생성할까요?",
                    "생성", "취소"))
                return;
        }

        var content = CreateScriptTemplates.Get(_templateType, className);
        File.WriteAllText(filePath, content);
        AssetDatabase.Refresh();

        var script = AssetDatabase.LoadAssetAtPath<MonoScript>(filePath);
        if (script != null)
        {
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = script;
            EditorGUIUtility.PingObject(script);
        }

        Close();
    }

    static bool ValidateClassName(string className, out string errorMessage)
    {
        if (string.IsNullOrEmpty(className))
        {
            errorMessage = "클래스 이름을 입력하세요.";
            return false;
        }

        if (!ValidClassNameRegex.IsMatch(className))
        {
            errorMessage = "올바른 C# 클래스 이름이 아닙니다.\n(영문, 숫자, _ 만 사용, 숫자로 시작 불가)";
            return false;
        }

        errorMessage = null;
        return true;
    }

    static string GetTargetFolder()
    {
        var path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrEmpty(path))
            return "Assets";

        return AssetDatabase.IsValidFolder(path)
            ? path
            : Path.GetDirectoryName(path)?.Replace('\\', '/');
    }
}
