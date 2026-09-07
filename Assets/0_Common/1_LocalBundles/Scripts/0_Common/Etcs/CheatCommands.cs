using IngameDebugConsole;
using kgsh.debug.log;

namespace kgsh.debug.cheats
{
    /// <summary>
    /// IngameDebugConsole 치트 커맨드 모음. `(백틱) 키로 콘솔을 열고 커맨드를 입력해서 실행한다.
    /// [ConsoleMethod]가 붙은 static 메서드는 IngameDebugConsole이 자동으로 등록한다 — 직접 호출/등록할 필요 없음.
    /// </summary>
    public static class CheatCommands
    {
#if UNITY_EDITOR || DEV
        [ConsoleMethod("/addgold", "골드를 더한다(음수면 차감)")]
        public static void AddGold(int amount)
        {
            HGameInstance.I.playerInfo.gold += amount;
            DebugMng.I.D($"[Cheat] gold += {amount} -> {HGameInstance.I.playerInfo.gold}");
        }
        [ConsoleMethod("/setgold", "골드를 지정한 값으로 설정한다")]
        public static void SetGold(int amount)
        {
            HGameInstance.I.playerInfo.gold = amount;
            DebugMng.I.D($"[Cheat] gold = {amount}");
        }
        [ConsoleMethod("/playerinfo", "현재 플레이어 정보를 출력한다")]
        public static void PrintPlayerInfo()
        {
            var info = HGameInstance.I.playerInfo;
            DebugMng.I.D($"[Cheat] nickName={info.nickName}, gold={info.gold}, charNum={info.charNum}, bulletType={info.bulletType}");
        }
#endif
    }
}
