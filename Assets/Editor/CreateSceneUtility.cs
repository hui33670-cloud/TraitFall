using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CreateSceneUtility
{
    static readonly Regex SceneNameRegex = new Regex(@"^[A-Za-z0-9_]+$");
    static readonly Regex ValidClassNameRegex = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$");

    const string TemplateScenePath = "Assets/Scenes/2_LoginScene.unity";
    const string TemplateScriptPath = "Assets/0_Common/1_LocalBundles/Scripts/2_LoginScene/LoginScene.cs";
    const string LoginSceneScriptGuid = "6b631bc30c292c7468433ec11dbccac1";
    const string ScriptsRoot = "Assets/0_Common/1_LocalBundles/Scripts";
    const string ScenesRoot = "Assets/Scenes";
    const string SourceClassName = "LoginScene";

    public static string GetSceneAssetPath(string sceneName) => $"{ScenesRoot}/{sceneName}.unity";

    public static string GetScriptFolderPath(string sceneName) => $"{ScriptsRoot}/{sceneName}";

    /// <summary>
    /// 씬 이름에서 숫자·_ 를 제거해 C# 클래스명 생성 (5_TestScene → TestScene)
    /// </summary>
    public static string GetClassName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
            return string.Empty;

        var builder = new StringBuilder(sceneName.Length);
        foreach (var c in sceneName)
        {
            if (char.IsLetter(c))
                builder.Append(c);
        }

        return builder.ToString();
    }

    public static string GetScriptAssetPath(string sceneName)
    {
        return $"{GetScriptFolderPath(sceneName)}/{GetClassName(sceneName)}.cs";
    }

    public static bool IsValidSceneName(string sceneName, out string errorMessage)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            errorMessage = "씬 이름을 입력하세요.";
            return false;
        }

        if (!SceneNameRegex.IsMatch(sceneName))
        {
            errorMessage = "씬 이름은 영문, 숫자, _ 만 사용할 수 있습니다.\n예: ShopScene, 5_TestScene";
            return false;
        }

        var className = GetClassName(sceneName);
        if (string.IsNullOrEmpty(className) || !ValidClassNameRegex.IsMatch(className))
        {
            errorMessage = "스크립트용 클래스 이름을 만들 수 없습니다.\n씬 이름에 영문을 포함해 주세요. (숫자·_ 는 클래스명에서 제거됩니다)";
            return false;
        }

        errorMessage = null;
        return true;
    }

    public static bool Exists(string sceneName)
    {
        return Directory.Exists(GetScriptFolderPath(sceneName))
            || File.Exists(GetSceneAssetPath(sceneName));
    }

    public static bool TryCreate(string sceneName, out string errorMessage)
    {
        errorMessage = null;

        if (!IsValidSceneName(sceneName, out errorMessage))
            return false;

        var className = GetClassName(sceneName);

        if (Exists(sceneName))
        {
            errorMessage = $"이미 존재합니다.\n씬: {GetSceneAssetPath(sceneName)}\n폴더: {GetScriptFolderPath(sceneName)}";
            return false;
        }

        if (!File.Exists(TemplateScenePath))
        {
            errorMessage = $"템플릿 씬을 찾을 수 없습니다.\n{TemplateScenePath}";
            return false;
        }

        if (!File.Exists(TemplateScriptPath))
        {
            errorMessage = $"템플릿 스크립트를 찾을 수 없습니다.\n{TemplateScriptPath}";
            return false;
        }

        var scriptFolder = GetScriptFolderPath(sceneName);
        var scriptPath = GetScriptAssetPath(sceneName);
        var scenePath = GetSceneAssetPath(sceneName);

        Directory.CreateDirectory(scriptFolder);
        File.WriteAllText(scriptPath, BuildSceneScript(className), Encoding.UTF8);

        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(scriptPath, ImportAssetOptions.ForceUpdate);

        var newScriptGuid = AssetDatabase.AssetPathToGUID(scriptPath);
        if (string.IsNullOrEmpty(newScriptGuid))
        {
            errorMessage = "스크립트 GUID를 가져오지 못했습니다. Unity에서 다시 시도하세요.";
            return false;
        }

        var sceneYaml = File.ReadAllText(TemplateScenePath, Encoding.UTF8);
        sceneYaml = sceneYaml.Replace(SourceClassName, className);
        sceneYaml = sceneYaml.Replace(LoginSceneScriptGuid, newScriptGuid);
        sceneYaml = RemoveLocalDbTestComponent(sceneYaml);
        File.WriteAllText(scenePath, sceneYaml, Encoding.UTF8);

        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceUpdate);

        EditorSceneManager.OpenScene(scenePath);

        var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
        var scriptAsset = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);

        EditorUtility.FocusProjectWindow();
        if (sceneAsset != null)
        {
            Selection.activeObject = sceneAsset;
            EditorGUIUtility.PingObject(sceneAsset);
        }
        else if (scriptAsset != null)
        {
            Selection.activeObject = scriptAsset;
            EditorGUIUtility.PingObject(scriptAsset);
        }

        return true;
    }

    static string BuildSceneScript(string className)
    {
        var template = File.ReadAllText(TemplateScriptPath, Encoding.UTF8).Replace("\r\n", "\n");
        var script = template.Replace(SourceClassName, className);

        script = ReplaceBlock(script,
            "    private void Awake()\n    {\n        GotoLogoScene();\n    }",
            "    private void Awake()\n    {\n    }");

        script = ReplaceBlock(script,
            "    /// <summary>\n    /// 로고씬으로 이동합니다.\n    /// </summary>\n    private void GotoLogoScene()\n    {\n        if (GameObject.Find(\"HGameInstance\") == null)\n            UnityEngine.SceneManagement.SceneManager.LoadScene(\"1_LogoScene\");\n    }\n",
            "");

        script = ReplaceBlock(script,
            "    /// <summary>\n    /// HPanel_Group 중앙 메인 버튼\n    /// </summary>\n    public void OnMainBtn()\n    {\n        HSoundMng.I.Play(SoundClipNames.EatBullet);\n        UnityEngine.SceneManagement.SceneManager.LoadScene(\"3_LobbyScene\");\n    }\n",
            "");

        return script.Replace("\n", "\r\n");
    }

    static string ReplaceBlock(string source, string oldBlock, string newBlock)
    {
        if (source.Contains(oldBlock))
            return source.Replace(oldBlock, newBlock);

        return source;
    }

    /// <summary>
    /// 템플릿(2_LoginScene)의 LocalDbTest는 유지하고, 복제된 새 씬에서만 컴포넌트를 제거합니다.
    /// </summary>
    static string RemoveLocalDbTestComponent(string sceneYaml)
    {
        var blockPattern = new Regex(
            @"--- !u!114 &(?<id>\d+)\r?\nMonoBehaviour:\r?\n(?:  .*\r?\n)*?  m_EditorClassIdentifier: Assembly-CSharp::LocalDbTest\r?\n",
            RegexOptions.Multiline);

        var match = blockPattern.Match(sceneYaml);
        if (!match.Success)
            return sceneYaml;

        var fileId = match.Groups["id"].Value;
        sceneYaml = sceneYaml.Remove(match.Index, match.Length);
        return Regex.Replace(sceneYaml, $@"\r?\n  - component: \{{fileID: {fileId}\}}", "");
    }
}
