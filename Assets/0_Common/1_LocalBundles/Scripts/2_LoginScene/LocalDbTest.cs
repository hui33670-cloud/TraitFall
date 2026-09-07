using UnityEngine;
using UnityEngine.InputSystem;
using kgsh.debug.log;

/// <summary>
/// 로컬 DB(HLocalDBMng) 저장·로드·삭제 테스트용 스크립트.
/// <para>씬 오브젝트에 붙인 뒤 Play 하고 키보드로 확인합니다.</para>
/// <list type="bullet">
/// <item><b>S</b> — 플레이어 데이터 저장 (닉네임·골드 변경 후 SaveJson)</item>
/// <item><b>L</b> — 저장된 플레이어 데이터 불러오기 (LoadJson)</item>
/// <item><b>D</b> — 저장된 플레이어 데이터 삭제 (DeleteJson)</item>
/// </list>
/// <para>DB 파일: Application.persistentDataPath/info.db</para>
/// </summary>
public class LocalDbTest : MonoBehaviour
{
    void Update()
    {
        // S / L / D 키 입력으로 테스트 실행

        if (Keyboard.current.sKey.wasPressedThisFrame) SaveTest();
        if (Keyboard.current.lKey.wasPressedThisFrame) LoadTest();
        if (Keyboard.current.dKey.wasPressedThisFrame) DeleteTest();
    }

    /// <summary>
    /// 현재 playerInfo를 수정한 뒤 JsonStore에 저장합니다.
    /// category=Player, rowKey=main
    /// </summary>
    void SaveTest()
    {
        var info = HGameInstance.I.playerInfo;
        info.nickName = "저장테스트";
        info.gold = 1234;

        HLocalDBMng.I.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, info);
        //Debug.Log("[LocalDbTest] 저장 완료");
        DebugMng.I.D($"[LocalDbTest] 저장 완료");
    }

    /// <summary>
    /// JsonStore에서 플레이어 데이터를 읽어 콘솔에 출력합니다.
    /// 저장된 데이터가 없으면 "데이터 없음" 로그.
    /// </summary>
    void LoadTest()
    {
        var info = HLocalDBMng.I.LoadJson<HPlayerInfo>(
            LocalDbCategory.Player, LocalDbRowKey.Main);

        if (info != null)
            //Debug.Log($"[LocalDbTest] 불러옴 → {info.nickName}, gold={info.gold}");
            DebugMng.I.D($"[LocalDbTest] 불러옴 → {info.nickName}, gold={info.gold}");
        else
            //Debug.Log("[LocalDbTest] 데이터 없음");
            DebugMng.I.D("[LocalDbTest] 데이터 없음");
    }

    /// <summary>
    /// JsonStore에서 플레이어 행을 삭제합니다.
    /// 이후 L 키를 누르면 "데이터 없음"이 나와야 합니다.
    /// </summary>
    void DeleteTest()
    {
        HLocalDBMng.I.DeleteJson(LocalDbCategory.Player, LocalDbRowKey.Main);
        //Debug.Log("[LocalDbTest] 삭제 완료");
        DebugMng.I.D("[LocalDbTest] 삭제 완료");
    }
}
