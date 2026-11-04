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
/// 층별 클리어 시간 순위표 + 닉네임 관리. 저장은 IClearRecordRepository에 맡기며 기본은 로컬 SQLite입니다.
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
            string nick = string.Empty;
            if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
                nick = HGameInstance.I.playerInfo.nickName;

            if (string.IsNullOrEmpty(nick))
                nick = UnityEngine.PlayerPrefs.GetString("PlayerNickName", string.Empty);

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

    /// <summary>닉네임을 검증해 저장합니다. 이전 닉네임의 기록은 새 닉네임으로 옮깁니다.</summary>
    public static bool TrySetNickName(string raw, out string error)
    {
        string nickName = SanitizeNickName(raw);
        if (nickName.Length < MinNickNameLength)
        {
            error = $"닉네임은 {MinNickNameLength}자 이상 입력해주세요.";
            return false;
        }

        string previous = StoredNickName;

        // PlayerPrefs에 상시 저장 (HGameInstance 부재 시에도 안정적 보존)
        UnityEngine.PlayerPrefs.SetString("PlayerNickName", nickName);
        UnityEngine.PlayerPrefs.Save();

        // HGameInstance가 존재하는 경우 프로필 및 로컬DB 동기화
        try
        {
            if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
            {
                HGameInstance.I.playerInfo.nickName = nickName;
                if (HLocalDBMng.I != null)
                    HLocalDBMng.I.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
            }
        }
        catch (System.Exception ex)
        {
            UnityEngine.Debug.LogWarning($"[HClearRecordBoard] Player profile sync warning: {ex.Message}");
        }

        try
        {
            if (!string.IsNullOrEmpty(previous) && previous != nickName && Repository != null)
                Repository.Rename(previous, nickName);
        }
        catch (System.Exception ex)
        {
            UnityEngine.Debug.LogWarning($"[HClearRecordBoard] Rename in repository warning: {ex.Message}");
        }

        error = null;
        return true;
    }

    /// <summary>클리어 시간을 반영하고 현재 닉네임의 순위와 상위 기록을 돌려줍니다. clearTime이 0 이하이면 반영하지 않습니다.</summary>
    public static HClearRankResult Submit(int stageNumber, float clearTime)
    {
        string nickName = NickName;
        var result = new HClearRankResult { nickName = nickName, top = new List<HClearRecord>() };

        result.isNewPersonalRecord = Repository.SaveIfFaster(stageNumber, nickName, clearTime);
        result.myRecord = Repository.Get(stageNumber, nickName);
        result.rank = Repository.GetRank(stageNumber, nickName);
        result.top = Repository.GetTop(stageNumber, TopCount);
        return result;
    }

    public const int RankingPageTopCount = 100;
    public const int RankingPageAroundRange = 3;

    /// <summary>랭킹 페이지용 층별 순위(상위 10 + 내 주변).</summary>
    public static HRankingSlice<HClearRecord> GetStageRanking(int stageNumber)
    {
        return Repository.GetStageRanking(stageNumber, NickName, RankingPageTopCount, RankingPageAroundRange);
    }

    /// <summary>랭킹 페이지용 종합 순위(상위 10 + 내 주변).</summary>
    public static HRankingSlice<HOverallRecord> GetOverallRanking()
    {
        return Repository.GetOverallRanking(NickName, RankingPageTopCount, RankingPageAroundRange);
    }

    /// <summary>모든 순위 기록을 지웁니다. (던전 진행도 초기화용)</summary>
    public static void Reset()
    {
        Repository.DeleteAll();
        UnityEngine.PlayerPrefs.DeleteKey("PlayerNickName");
        UnityEngine.PlayerPrefs.Save();
        if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
        {
            HGameInstance.I.playerInfo.nickName = string.Empty;
            if (HLocalDBMng.I != null)
                HLocalDBMng.I.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
        }
    }
}
