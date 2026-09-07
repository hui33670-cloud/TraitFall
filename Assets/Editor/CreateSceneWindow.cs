using UnityEditor;
using UnityEngine;

public class CreateSceneWindow : EditorWindow
{
    string _sceneName = "";

    [MenuItem("BasicSample/새 씬 생성...", false, 10)]
    static void OpenMenu()
    {
        var window = GetWindow<CreateSceneWindow>(true, "새 씬 생성", true);
        window.minSize = new Vector2(420f, 180f);
        window._sceneName = "";
        window.ShowUtility();
    }

    void OnGUI()
    {
        var previewName = string.IsNullOrEmpty(_sceneName) ? "{씬이름}" : _sceneName.Trim();
        var className = string.IsNullOrEmpty(_sceneName)
            ? "{클래스이름}"
            : CreateSceneUtility.GetClassName(_sceneName.Trim());

        EditorGUILayout.Space(8f);
        EditorGUILayout.LabelField("템플릿", "2_LoginScene (중앙 버튼 1개 UI)");
        EditorGUILayout.LabelField("씬 파일", CreateSceneUtility.GetSceneAssetPath(previewName));
        EditorGUILayout.LabelField("스크립트", $"{CreateSceneUtility.GetScriptFolderPath(previewName)}/{className}.cs");
        EditorGUILayout.LabelField("클래스 이름", className);

        EditorGUILayout.Space(8f);
        GUI.SetNextControlName("SceneNameField");
        _sceneName = EditorGUILayout.TextField("씬 이름", _sceneName);
        EditorGUILayout.HelpBox("씬 파일명은 입력 그대로, 스크립트 클래스명은 숫자·_ 제거\n예: 5_TestScene → 5_TestScene.unity + TestScene.cs", MessageType.Info);

        EditorGUILayout.Space(12f);

        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button("취소", GUILayout.Width(80f)))
            Close();

        if (GUILayout.Button("생성", GUILayout.Width(80f)))
            TryCreateScene();

        EditorGUILayout.EndHorizontal();

        if (Event.current.type == EventType.KeyDown
            && Event.current.keyCode == KeyCode.Return
            && GUI.GetNameOfFocusedControl() == "SceneNameField")
        {
            TryCreateScene();
            Event.current.Use();
        }
    }

    void OnEnable()
    {
        EditorApplication.delayCall += FocusSceneNameField;
    }

    void FocusSceneNameField()
    {
        if (this == null)
            return;

        Focus();
        EditorGUI.FocusTextInControl("SceneNameField");
    }

    void TryCreateScene()
    {
        var sceneName = _sceneName?.Trim();
        if (!CreateSceneUtility.IsValidSceneName(sceneName, out var errorMessage))
        {
            EditorUtility.DisplayDialog("씬 생성", errorMessage, "확인");
            return;
        }

        if (CreateSceneUtility.Exists(sceneName))
        {
            EditorUtility.DisplayDialog("씬 생성",
                $"이미 존재합니다.\n씬: {CreateSceneUtility.GetSceneAssetPath(sceneName)}\n폴더: {CreateSceneUtility.GetScriptFolderPath(sceneName)}",
                "확인");
            return;
        }

        var className = CreateSceneUtility.GetClassName(sceneName);
        if (char.IsLower(className[0]))
        {
            if (!EditorUtility.DisplayDialog("씬 생성",
                    "클래스 이름은 PascalCase(첫 글자 대문자)를 권장합니다.\n그래도 생성할까요?",
                    "생성", "취소"))
                return;
        }

        if (!CreateSceneUtility.TryCreate(sceneName, out errorMessage))
        {
            EditorUtility.DisplayDialog("씬 생성", errorMessage ?? "씬 생성에 실패했습니다.", "확인");
            return;
        }

        Close();
    }
}
