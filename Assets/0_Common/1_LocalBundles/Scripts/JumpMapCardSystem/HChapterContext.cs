using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 챕터(1장: 마왕의 성탑, 2장: 신비의 고대숲)별 씬 이름·진행도 키·저장 스테이지 번호를 분리 관리하는 공통 컨텍스트.
/// 1장 저장 키/번호(1~5, UnlockedStage 등)는 기존 세이브와의 100% 호환을 위해 그대로 유지하고,
/// 2장은 별도 키와 저장 번호 오프셋(201~205)을 사용해 1장과 완전히 격리됩니다.
/// </summary>
public static class HChapterContext
{
    public const int ChapterDungeon = 1;
    public const int ChapterForest = 2;
    public const int StagesPerChapter = 5;
    public const int ForestStageOffset = 200;

    public const string SelectedChapterKey = "SelectedChapter";
    public const string UnlockedStageDungeonKey = "UnlockedStage";
    public const string UnlockedStageForestKey = "UnlockedStage_Ch2";
    public const string SelectedStageDungeonKey = "SelectedStage";
    public const string SelectedStageForestKey = "SelectedStage_Ch2";
    public const string DungeonEscapedKey = "DemonCastleEscaped";
    public const string ForestClearedKey = "ForestSanctuaryCleared";

    public static bool IsForestScene()
    {
        return SceneManager.GetActiveScene().name == HRenewSceneNames.ForestGameScene;
    }

    public static int GetActiveSceneChapter()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == HRenewSceneNames.ForestGameScene) return ChapterForest;
        if (HRenewSceneNames.IsGameScene(sceneName)) return ChapterDungeon;
        return GetSelectedChapter();
    }

    public static int GetSelectedChapter()
    {
        int ch = PlayerPrefs.GetInt(SelectedChapterKey, ChapterDungeon);
        return ch == ChapterForest ? ChapterForest : ChapterDungeon;
    }

    public static void SetSelectedChapter(int chapter)
    {
        int clamped = chapter == ChapterForest ? ChapterForest : ChapterDungeon;
        PlayerPrefs.SetInt(SelectedChapterKey, clamped);
    }

    public static int GetChapterFromStorageStage(int storageStageNumber)
    {
        return (storageStageNumber >= ForestStageOffset + 1 && storageStageNumber < ForestStageOffset + 100)
            ? ChapterForest
            : ChapterDungeon;
    }

    public static int ToLocalStageNumber(int storageStageNumber)
    {
        if (storageStageNumber >= ForestStageOffset + 1 && storageStageNumber < ForestStageOffset + 100)
            return storageStageNumber - ForestStageOffset;
        return Mathf.Max(1, storageStageNumber);
    }

    public static int ToStorageStageNumber(int chapter, int localStage)
    {
        int clampedLocal = Mathf.Clamp(localStage, 1, StagesPerChapter);
        return chapter == ChapterForest ? ForestStageOffset + clampedLocal : clampedLocal;
    }

    public static void GetStageRange(int chapter, out int minStage, out int stageCount)
    {
        minStage = chapter == ChapterForest ? ForestStageOffset + 1 : 1;
        stageCount = StagesPerChapter;
    }

    public static string GetChapterTitle(int chapter)
    {
        return chapter == ChapterForest ? "신비의 고대숲" : "마왕의 성탑";
    }

    public static int GetUnlockedStage(int chapter)
    {
        string key = chapter == ChapterForest ? UnlockedStageForestKey : UnlockedStageDungeonKey;
        return Mathf.Clamp(PlayerPrefs.GetInt(key, 1), 1, StagesPerChapter);
    }

    public static void SetUnlockedStage(int chapter, int localStage)
    {
        string key = chapter == ChapterForest ? UnlockedStageForestKey : UnlockedStageDungeonKey;
        PlayerPrefs.SetInt(key, Mathf.Clamp(localStage, 1, StagesPerChapter));
    }

    public static int GetSelectedLocalStage(int chapter)
    {
        string key = chapter == ChapterForest ? SelectedStageForestKey : SelectedStageDungeonKey;
        return Mathf.Clamp(PlayerPrefs.GetInt(key, 1), 1, StagesPerChapter);
    }

    public static void SetSelectedLocalStage(int chapter, int localStage)
    {
        string key = chapter == ChapterForest ? SelectedStageForestKey : SelectedStageDungeonKey;
        PlayerPrefs.SetInt(key, Mathf.Clamp(localStage, 1, StagesPerChapter));
    }

    public static bool IsChapterCleared(int chapter)
    {
        string key = chapter == ChapterForest ? ForestClearedKey : DungeonEscapedKey;
        return PlayerPrefs.GetInt(key, 0) == 1;
    }

    public static void SetChapterCleared(int chapter, bool cleared)
    {
        string key = chapter == ChapterForest ? ForestClearedKey : DungeonEscapedKey;
        PlayerPrefs.SetInt(key, cleared ? 1 : 0);
    }

    public static void ResetAllChapters()
    {
        PlayerPrefs.SetInt(SelectedChapterKey, ChapterDungeon);
        PlayerPrefs.SetInt(UnlockedStageDungeonKey, 1);
        PlayerPrefs.SetInt(SelectedStageDungeonKey, 1);
        PlayerPrefs.SetInt(DungeonEscapedKey, 0);
        PlayerPrefs.SetInt(UnlockedStageForestKey, 1);
        PlayerPrefs.SetInt(SelectedStageForestKey, 1);
        PlayerPrefs.SetInt(ForestClearedKey, 0);
    }
}
