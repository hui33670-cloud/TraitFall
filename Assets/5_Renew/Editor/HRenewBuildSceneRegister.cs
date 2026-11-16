using System.Collections.Generic;
using UnityEditor;

/// <summary>
/// 게임 씬(4_GameScene)이 빌드 목록에 없으면 자동으로 추가하고, 구 5_RenewGameScene 항목이 남아 있으면 정리합니다.
/// </summary>
[InitializeOnLoad]
public static class HRenewBuildSceneRegister
{
    private const string GameScenePath = "Assets/Scenes/" + HRenewSceneNames.GameScene + ".unity";
    private const string LegacyRenewScenePath = "Assets/Scenes/5_RenewGameScene.unity";

    static HRenewBuildSceneRegister()
    {
        // 에셋 임포트가 끝난 뒤 확인하도록 한 프레임 미룹니다.
        EditorApplication.delayCall += RegisterGameScene;
    }

    private static void RegisterGameScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
            return;

        List<EditorBuildSettingsScene> buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;

        for (int i = buildScenes.Count - 1; i >= 0; i--)
        {
            if (buildScenes[i].path == LegacyRenewScenePath && LegacyRenewScenePath != GameScenePath)
            {
                buildScenes.RemoveAt(i);
                changed = true;
            }
        }

        bool hasGameScene = false;
        for (int i = 0; i < buildScenes.Count; i++)
        {
            if (buildScenes[i].path == GameScenePath)
            {
                hasGameScene = true;
                break;
            }
        }

        if (!hasGameScene)
        {
            buildScenes.Add(new EditorBuildSettingsScene(GameScenePath, true));
            changed = true;
        }

        if (changed)
        {
            EditorBuildSettings.scenes = buildScenes.ToArray();
            UnityEngine.Debug.Log("[HRenewBuildSceneRegister] 빌드 목록 정리 완료: " + GameScenePath);
        }
    }
}
