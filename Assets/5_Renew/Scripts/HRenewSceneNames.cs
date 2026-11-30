/// <summary>
/// 리뉴얼 씬 이름 모음. 로비에서 게임 씬으로 들어갈 때와 씬별 처리(BGM 등)에서 씁니다.
/// 게임 씬을 바꾸려면 GameScene 값만 바꾸면 됩니다.
/// </summary>
public static class HRenewSceneNames
{
    /// <summary>로비에서 들어가는 게임 씬 (리뉴얼).</summary>
    public const string GameScene = "4_GameScene";

    /// <summary>제2챕터(신비의 고대숲) 게임 씬.</summary>
    public const string ForestGameScene = "4_ForestGameScene";

    /// <summary>기존 게임 씬.</summary>
    public const string LegacyGameScene = "4_GameScene";

    public static string GetGameSceneName(int chapter)
    {
        return chapter == 2 ? ForestGameScene : GameScene;
    }

    /// <summary>게임 플레이 씬(1장/2장/기존)인지.</summary>
    public static bool IsGameScene(string sceneName)
    {
        return sceneName == GameScene || sceneName == LegacyGameScene || sceneName == ForestGameScene;
    }
}
