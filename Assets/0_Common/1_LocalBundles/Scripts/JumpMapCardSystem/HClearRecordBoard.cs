using System.Collections.Generic;
using System.Text;

/// <summary>이번 클리어를 순위표에 반영한 결과. 클리어 팝업 표시용.</summary>
public struct HClearRankResult
{
    public string nickName;
    public int rank;
    public bool isNewPersonalRecord;
    public HClearRecord myRecord;
    public List<HClearRecord> top;
}

/// <summary>
/// 층별 클리어 시간 순위표 + 닉네임 관리. 저장은 IClearRecordRepository에 맡기며 기본은 로컬 SQLite + PlayerPrefs 이중 백업입니다.
/// </summary>
public static class HClearRecordBoard
{
    public const int MinNickNameLength = 1;
    public const int MaxNickNameLength = 10;
    public const int TopCount = 5;
    public const string DefaultNickName = "무명 기사";

    public static IClearRecordRepository Repository { get; set; } = new HSQLiteClearRecordRepository();

    public static bool HasNickName => !string.IsNullOrEmpty(StoredNickName);

    /// <summary>순위표에 쓰는 이름. 아직 입력 전이면 기본 이름.</summary>
    public static string NickName => HasNickName ? StoredNickName : DefaultNickName;

    private static string StoredNickName
    {
        get
        {
            // PlayerPrefs에 저장된 현재 닉네임을 최우선으로 사용하여 로비/인게임 간 항상 일관성 보장
            string nick = UnityEngine.PlayerPrefs.GetString("PlayerNickName", string.Empty);
            if (string.IsNullOrEmpty(nick) && HGameInstance.I != null && HGameInstance.I.playerInfo != null)
            {
                nick = HGameInstance.I.playerInfo.nickName;
            }
            return nick;
        }
    }

    /// <summary>앞뒤 공백·제어문자·리치 텍스트 기호(&lt; &gt;)를 지우고 최대 길이로 자릅니다.</summary>
    public static string SanitizeNickName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        var builder = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '<' || c == '>') continue;
            builder.Append(c);
        }
        string cleaned = builder.ToString().Trim();
        return cleaned.Length > MaxNickNameLength ? cleaned.Substring(0, MaxNickNameLength).Trim() : cleaned;
    }

    /// <summary>해당 닉네임이 다른 플레이어에 의해 이미 사용 중인지 검사합니다.</summary>
    public static bool IsNickNameTaken(string raw, string ignoreNickName = null)
    {
        string sanitized = SanitizeNickName(raw);
        if (string.IsNullOrEmpty(sanitized)) return false;
        return Repository != null && Repository.IsNickNameTaken(sanitized, ignoreNickName);
    }

    /// <summary>
    /// 현재 플레이어의 닉네임을 검증·저장합니다.
    /// 중복 닉네임을 방지하며, 이름 변경 시 기존 클리어 기록 및 랭킹 데이터도 새 닉네임으로 즉시 연동됩니다.
    /// </summary>
    public static bool TrySetNickName(string raw, out string error)
    {
        string nickName = SanitizeNickName(raw);
        if (nickName.Length < MinNickNameLength)
        {
            error = $"닉네임은 {MinNickNameLength}자 이상 입력해주세요.";
            return false;
        }

        string currentNick = StoredNickName;

        // 중복 닉네임 검사 (현재 본인의 기존 닉네임과는 동일해도 됨)
        if (IsNickNameTaken(nickName, currentNick))
        {
            error = "이미 존재하는 닉네임입니다.";
            return false;
        }

        // 닉네임 변경 시 기존 랭킹 보드 기록을 새 닉네임으로 이전(연동)
        if (!string.IsNullOrEmpty(currentNick) && currentNick != nickName && Repository != null)
        {
            Repository.Rename(currentNick, nickName);
        }

        // PlayerPrefs에 상시 저장
        UnityEngine.PlayerPrefs.SetString("PlayerNickName", nickName);
        UnityEngine.PlayerPrefs.Save();

        // HGameInstance가 존재하는 경우 프로필 및 로컬DB 동기화
        try
        {
            if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
            {
                HGameInstance.I.playerInfo.nickName = nickName;
                var db = HLocalDBMng.EnsureInstance();
                if (db != null)
                    db.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
            }
        }
        catch (System.Exception ex)
        {
            UnityEngine.Debug.LogWarning($"[HClearRecordBoard] Player profile sync warning: {ex.Message}");
        }

        error = null;
        return true;
    }

    /// <summary>클리어 시간을 반영하고 현재 닉네임의 순위와 상위 기록을 돌려줍니다. clearTime이 0 이하이면 반영하지 않습니다.</summary>
    public static HClearRankResult Submit(int stageNumber, float clearTime)
    {
        string nickName = NickName;
        if (clearTime <= 0.01f) clearTime = 0.1f;

        var result = new HClearRankResult { nickName = nickName, top = new List<HClearRecord>() };

        result.isNewPersonalRecord = Repository.SaveIfFaster(stageNumber, nickName, clearTime);
        result.myRecord = Repository.Get(stageNumber, nickName);
        result.rank = Repository.GetRank(stageNumber, nickName);
        result.top = Repository.GetTop(stageNumber, TopCount);
        return result;
    }

    public const int RankingPageTopCount = 100;
    public const int RankingPageAroundRange = 3;

    /// <summary>랭킹 페이지용 층별 순위(상위 100 + 내 주변).</summary>
    public static HRankingSlice<HClearRecord> GetStageRanking(int stageNumber)
    {
        return Repository.GetStageRanking(stageNumber, NickName, RankingPageTopCount, RankingPageAroundRange);
    }

    /// <summary>랭킹 페이지용 종합 순위(상위 100 + 내 주변).</summary>
    public static HRankingSlice<HOverallRecord> GetOverallRanking()
    {
        return Repository.GetOverallRanking(NickName, RankingPageTopCount, RankingPageAroundRange);
    }

    /// <summary>
    /// 게임 진행도 및 현재 닉네임만 초기화합니다.
    /// ★ 명예의 전당(랭킹 기록)은 초기화해도 삭제되지 않고 그대로 영구 보존됩니다!
    /// </summary>
    public static void Reset()
    {
        UnityEngine.PlayerPrefs.DeleteKey("PlayerNickName");
        UnityEngine.PlayerPrefs.Save();
        if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
        {
            HGameInstance.I.playerInfo.nickName = string.Empty;
            var db = HLocalDBMng.EnsureInstance();
            if (db != null)
                db.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
        }
    }

    /// <summary>
    /// 모든 랭킹(순위표) 기록을 완전 삭제 초기화합니다. (치트키 F1 등에서 호출)
    /// </summary>
    public static void ClearAllRankings()
    {
        Repository?.DeleteAll();
        UnityEngine.Debug.Log("[HClearRecordBoard] All ranking records cleared successfully by cheat key.");
    }
}
