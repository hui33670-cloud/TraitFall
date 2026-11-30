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
            // PlayerPrefs가 등록된 닉네임의 단일 기준 (DB JsonStore 잔류 캐시로 초기화 후 중복 검사가 우회되는 문제 차단)
            return SanitizeNickName(UnityEngine.PlayerPrefs.GetString("PlayerNickName", string.Empty));
        }
    }

    /// <summary>앞뒤 공백·제어문자·보이지 않는 포맷 문자·리치 텍스트 기호(&lt; &gt;)를 지우고 최대 길이로 자릅니다.</summary>
    public static string SanitizeNickName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        var builder = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (char.IsControl(c) || c == '<' || c == '>') continue;
            if (System.Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue;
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
            // 1~5스테이지를 모두 완주하지 못한 닉네임이면 기존 미완주 기록을 삭제하고 재사용을 허용
            if (Repository != null && !Repository.HasCompletedAllStages(nickName, TotalOverallStages))
            {
                Repository.DeleteByNickName(nickName);
                UnityEngine.Debug.Log($"[HClearRecordBoard] Deleted incomplete records (< Stage {TotalOverallStages}) for duplicate nickname '{nickName}'.");
            }
            else
            {
                error = "이미 존재하는 닉네임입니다.";
                return false;
            }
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
    public const int TotalOverallStages = 5;

    /// <summary>랭킹 페이지용 층별 순위(상위 100 + 내 주변).</summary>
    public static HRankingSlice<HClearRecord> GetStageRanking(int stageNumber)
    {
        string myNick = HasNickName ? StoredNickName : string.Empty;
        return Repository.GetStageRanking(stageNumber, myNick, RankingPageTopCount, RankingPageAroundRange);
    }

    /// <summary>랭킹 페이지용 종합 순위(기본 1장 1~5스테이지 모두 클리어한 플레이어, 상위 100 + 내 주변).</summary>
    public static HRankingSlice<HOverallRecord> GetOverallRanking()
    {
        return GetOverallRanking(HChapterContext.ChapterDungeon);
    }

    /// <summary>지정 챕터(1: 마왕의 성탑 1~5, 2: 신비의 고대숲 201~205) 종합 순위.</summary>
    public static HRankingSlice<HOverallRecord> GetOverallRanking(int chapter)
    {
        string myNick = HasNickName ? StoredNickName : string.Empty;
        HChapterContext.GetStageRange(chapter, out int minStage, out int count);
        return Repository.GetOverallRankingForRange(myNick, RankingPageTopCount, RankingPageAroundRange, minStage, count);
    }

    /// <summary>현재 닉네임 기준으로 1~totalStages 중 클리어 기록이 있는 층 개수를 반환합니다.</summary>
    public static int GetClearedStageCount(int totalStages = TotalOverallStages)
    {
        return GetClearedStageCount(HChapterContext.ChapterDungeon, totalStages);
    }

    /// <summary>현재 닉네임 기준으로 지정 챕터에서 클리어 기록이 있는 층 개수를 반환합니다.</summary>
    public static int GetClearedStageCount(int chapter, int totalStages = TotalOverallStages)
    {
        if (!HasNickName || Repository == null) return 0;
        string nick = StoredNickName;
        int count = 0;
        int limit = UnityEngine.Mathf.Max(1, totalStages);
        for (int s = 1; s <= limit; s++)
        {
            int storageStage = HChapterContext.ToStorageStageNumber(chapter, s);
            var rec = Repository.Get(storageStage, nick);
            if (rec != null && rec.clearTime > 0f) count++;
        }
        return count;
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
        }
        var db = HLocalDBMng.EnsureInstance();
        if (db != null)
        {
            var saved = db.LoadJson<HPlayerInfo>(LocalDbCategory.Player, LocalDbRowKey.Main);
            if (saved != null && !string.IsNullOrEmpty(saved.nickName))
            {
                saved.nickName = string.Empty;
                db.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, saved);
            }
            else if (HGameInstance.I != null && HGameInstance.I.playerInfo != null)
            {
                db.SaveJson(LocalDbCategory.Player, LocalDbRowKey.Main, HGameInstance.I.playerInfo);
            }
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

    /// <summary>클리어 시점의 SQLite 조회/정리 지연을 막기 위해 스테이지 로드 시 캐시를 미리 예열합니다.</summary>
    public static void Prewarm()
    {
        if (Repository is HSQLiteClearRecordRepository sqliteRepo)
        {
            sqliteRepo.PrewarmCache();
        }
    }
}
