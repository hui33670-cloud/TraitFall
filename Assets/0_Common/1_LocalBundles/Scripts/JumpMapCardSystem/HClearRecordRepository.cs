using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>층별 순위표의 한 줄. (층, 닉네임)당 최단 클리어 시간 1건만 보관합니다.</summary>
[Serializable]
public class HClearRecord
{
    public int stageNumber;
    public string nickName;
    public float clearTime;
    public string recordedAt;
}

[Serializable]
public class HClearRecordBackupList
{
    public List<HClearRecord> records = new List<HClearRecord>();
}

/// <summary>닉네임별 전체 층 집계. 클리어한 층 수가 많을수록, 같으면 총 시간이 짧을수록 높은 순위입니다.</summary>
public class HOverallRecord
{
    public string nickName { get; set; }
    public int clearedCount { get; set; }
    public float totalTime { get; set; }
}

/// <summary>순위가 매겨진 한 줄. 같은 기록은 같은 순위(1,2,2,4)를 가집니다.</summary>
public class HRanked<T>
{
    public int rank;
    public T item;
}

/// <summary>
/// 순위표 한 화면분: 상위 N명(top)과, 내가 상위 밖일 때 내 앞뒤를 포함한 주변(around). mine은 내 줄(없으면 null).
/// </summary>
public class HRankingSlice<T>
{
    public List<HRanked<T>> top = new List<HRanked<T>>();
    public List<HRanked<T>> around = new List<HRanked<T>>();
    public HRanked<T> mine;
    public int totalCount;
}

/// <summary>
/// 클리어 기록 저장소 인터페이스. 게임 코드는 이 인터페이스(HClearRecordBoard 경유)만 알면 되고,
/// 로컬 SQLite 대신 서버 순위표로 바꿀 때는 구현체만 교체합니다.
/// </summary>
public interface IClearRecordRepository
{
    /// <summary>기존 기록보다 빠를 때(또는 첫 기록일 때)만 저장하고 true를 반환합니다.</summary>
    bool SaveIfFaster(int stageNumber, string nickName, float clearTime);
    HClearRecord Get(int stageNumber, string nickName);
    /// <summary>빠른 순으로 상위 count개.</summary>
    List<HClearRecord> GetTop(int stageNumber, int count);
    /// <summary>해당 닉네임의 순위(1부터). 기록이 없으면 0. 같은 시간은 같은 순위.</summary>
    int GetRank(int stageNumber, string nickName);
    /// <summary>층별 순위 한 화면분. nickName은 mine/around 계산에 쓰입니다.</summary>
    HRankingSlice<HClearRecord> GetStageRanking(int stageNumber, string nickName, int topCount, int aroundRange);
    /// <summary>전체 층 합산 순위 한 화면분.</summary>
    HRankingSlice<HOverallRecord> GetOverallRanking(string nickName, int topCount, int aroundRange);
    /// <summary>지정 스테이지 범위(챕터별 minStage~minStage+stageCount-1) 완주자 종합 순위.</summary>
    HRankingSlice<HOverallRecord> GetOverallRankingForRange(string nickName, int topCount, int aroundRange, int minStage, int stageCount);
    /// <summary>oldNickName의 기록을 newNickName으로 옮깁니다. 둘 다 기록이 있으면 더 빠른 쪽을 남깁니다.</summary>
    void Rename(string oldNickName, string newNickName);
    /// <summary>해당 닉네임이 기존 기록(DB 또는 백업)에 이미 존재하는지 확인합니다. ignoreNickName은 검사에서 제외합니다.</summary>
    bool IsNickNameTaken(string nickName, string ignoreNickName = null);
    /// <summary>1~requiredStages까지 모든 스테이지 클리어 기록이 있는지 확인합니다.</summary>
    bool HasCompletedAllStages(string nickName, int requiredStages);
    /// <summary>해당 닉네임의 모든 클리어 기록(DB 및 백업)을 삭제합니다.</summary>
    void DeleteByNickName(string nickName);
    void DeleteAll();
}

/// <summary>HLocalDBMng(info.db) 안의 ClearRecord 테이블을 쓰는 로컬 구현.</summary>
public class HSQLiteClearRecordRepository : IClearRecordRepository
{
    private const string CreateTableQuery = @"
        CREATE TABLE IF NOT EXISTS ClearRecord (
            stageNumber INTEGER NOT NULL,
            nickName    TEXT    NOT NULL,
            clearTime   REAL    NOT NULL,
            recordedAt  TEXT    NOT NULL,
            PRIMARY KEY (stageNumber, nickName));";

    private const string UpsertQuery = @"
        INSERT INTO ClearRecord (stageNumber, nickName, clearTime, recordedAt)
        VALUES (?, ?, ?, ?)
        ON CONFLICT (stageNumber, nickName) DO UPDATE
            SET clearTime = excluded.clearTime, recordedAt = excluded.recordedAt
            WHERE excluded.clearTime < ClearRecord.clearTime";

    private const string SelectColumns = "SELECT stageNumber, nickName, clearTime, recordedAt FROM ClearRecord";
    private const string BackupPrefsKey = "TraitFall_ClearRecordBackup_v1";

    private bool _isTableReady;
    private bool _hasCleanedDummyRecords;
    private List<HClearRecord> _cachedAllRecords;

    /// <summary>런타임 기록 캐시를 비웁니다. 외부에서 테이블을 직접 수정한 뒤 갱신이 필요할 때 호출합니다.</summary>
    public void InvalidateCache()
    {
        _cachedAllRecords = null;
    }

    /// <summary>스테이지 로드 시점에 테이블 준비·더미 정리·메모리 캐시 적재를 미리 완료해 클리어 프레임 지연을 없앱니다.</summary>
    public void PrewarmCache()
    {
        QueryAllRecords();
    }

    public bool SaveIfFaster(int stageNumber, string nickName, float clearTime)
    {
        if (clearTime <= 0f || string.IsNullOrEmpty(nickName)) return false;
        EnsureTable();

        string recordedAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        var existing = Get(stageNumber, nickName);
        if (existing != null && existing.clearTime > 0f && clearTime >= existing.clearTime)
        {
            return false;
        }

        bool savedInDb = false;
        var db = HLocalDBMng.EnsureInstance();
        if (db != null)
        {
            int affected = db.Execute(
                "INSERT OR REPLACE INTO ClearRecord (stageNumber, nickName, clearTime, recordedAt) VALUES (?, ?, ?, ?)",
                stageNumber, nickName, clearTime, recordedAt);
            savedInDb = affected > 0;
        }

        bool savedInBackup = SaveToPrefsBackupIfFaster(stageNumber, nickName, clearTime, recordedAt);
        bool saved = savedInDb || savedInBackup;
        if (saved && _cachedAllRecords != null)
        {
            UpsertCachedRecord(stageNumber, nickName, clearTime, recordedAt);
        }
        return saved;
    }

    public HClearRecord Get(int stageNumber, string nickName)
    {
        if (_cachedAllRecords != null)
        {
            for (int i = 0; i < _cachedAllRecords.Count; i++)
            {
                var r = _cachedAllRecords[i];
                if (r != null && r.stageNumber == stageNumber && r.nickName == nickName)
                    return r;
            }
            return null;
        }

        if (EnsureTable())
        {
            var rows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE stageNumber = ? AND nickName = ? LIMIT 1", stageNumber, nickName);
            if (rows.Count > 0) return rows[0];
        }

        var backup = LoadPrefsBackup();
        for (int i = 0; i < backup.records.Count; i++)
        {
            var r = backup.records[i];
            if (r.stageNumber == stageNumber && r.nickName == nickName) return r;
        }
        return null;
    }

    public List<HClearRecord> GetTop(int stageNumber, int count)
    {
        var all = QueryStageOrdered(stageNumber);
        if (all.Count > count) all.RemoveRange(count, all.Count - count);
        return all;
    }

    public int GetRank(int stageNumber, string nickName)
    {
        var mine = Get(stageNumber, nickName);
        if (mine == null) return 0;

        var all = QueryStageOrdered(stageNumber);
        int fasterCount = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].clearTime < mine.clearTime) fasterCount++;
        }
        return fasterCount + 1;
    }

    public HRankingSlice<HClearRecord> GetStageRanking(int stageNumber, string nickName, int topCount, int aroundRange)
    {
        var rows = QueryStageOrdered(stageNumber);
        return BuildSlice(rows, (a, b) => Mathf.Approximately(a.clearTime, b.clearTime), row => row.nickName == nickName, topCount, aroundRange);
    }

    public HRankingSlice<HOverallRecord> GetOverallRanking(string nickName, int topCount, int aroundRange)
    {
        return GetOverallRankingForRange(nickName, topCount, aroundRange, 1, HClearRecordBoard.TotalOverallStages);
    }

    public HRankingSlice<HOverallRecord> GetOverallRankingForRange(string nickName, int topCount, int aroundRange, int minStage, int stageCount)
    {
        int clampedCount = Mathf.Clamp(stageCount, 1, 30);
        int fullClearMask = (1 << clampedCount) - 1;
        int maxStage = minStage + clampedCount - 1;

        var allRecords = QueryAllRecords();
        var map = new Dictionary<string, (int mask, HOverallRecord record)>();
        for (int i = 0; i < allRecords.Count; i++)
        {
            var rec = allRecords[i];
            if (string.IsNullOrEmpty(rec.nickName) || rec.clearTime <= 0f) continue;
            if (rec.stageNumber < minStage || rec.stageNumber > maxStage) continue;

            if (!map.TryGetValue(rec.nickName, out var entry))
                entry = (0, new HOverallRecord { nickName = rec.nickName, clearedCount = 0, totalTime = 0f });

            int bit = 1 << (rec.stageNumber - minStage);
            if ((entry.mask & bit) != 0) continue;

            entry.mask |= bit;
            entry.record.clearedCount++;
            entry.record.totalTime += rec.clearTime;
            map[rec.nickName] = entry;
        }

        // 1~5스테이지까지 모두 클리어한 플레이어만 종합 순위에 포함
        var rows = new List<HOverallRecord>();
        foreach (var entry in map.Values)
        {
            if (entry.mask != fullClearMask) continue;
            rows.Add(entry.record);
        }

        rows.Sort((a, b) =>
        {
            int c = a.totalTime.CompareTo(b.totalTime);
            if (c != 0) return c;
            return string.CompareOrdinal(a.nickName, b.nickName);
        });

        return BuildSlice(
            rows,
            (a, b) => Mathf.Approximately(a.totalTime, b.totalTime),
            row => row.nickName == nickName,
            topCount,
            aroundRange);
    }

    /// <summary>정렬된 목록에 순위(동점은 같은 순위)를 매기고 상위/내 주변을 잘라냅니다.</summary>
    private static HRankingSlice<T> BuildSlice<T>(List<T> ordered, Func<T, T, bool> isTie, Func<T, bool> isMine, int topCount, int aroundRange)
    {
        var slice = new HRankingSlice<T> { totalCount = ordered.Count };
        var ranked = new List<HRanked<T>>(ordered.Count);
        int mineIndex = -1;
        for (int i = 0; i < ordered.Count; i++)
        {
            int rank = (i > 0 && isTie(ordered[i - 1], ordered[i])) ? ranked[i - 1].rank : i + 1;
            ranked.Add(new HRanked<T> { rank = rank, item = ordered[i] });
            if (mineIndex < 0 && isMine(ordered[i])) mineIndex = i;
        }

        for (int i = 0; i < ranked.Count && i < topCount; i++)
            slice.top.Add(ranked[i]);

        if (mineIndex < 0) return slice;
        slice.mine = ranked[mineIndex];

        // 내가 상위 목록 밖이면 내 앞뒤(aroundRange명)를 함께 보여줌
        if (mineIndex >= topCount)
        {
            int from = Math.Max(topCount, mineIndex - aroundRange);
            int to = Math.Min(ranked.Count - 1, mineIndex + aroundRange);
            for (int i = from; i <= to; i++)
                slice.around.Add(ranked[i]);
        }
        return slice;
    }

    public bool IsNickNameTaken(string nickName, string ignoreNickName = null)
    {
        if (string.IsNullOrWhiteSpace(nickName)) return false;
        string target = nickName.Trim();
        if (!string.IsNullOrEmpty(ignoreNickName) && string.Equals(target, ignoreNickName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var allRecords = QueryAllRecords();
        for (int i = 0; i < allRecords.Count; i++)
        {
            var r = allRecords[i];
            if (r != null && !string.IsNullOrEmpty(r.nickName) && string.Equals(r.nickName.Trim(), target, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public bool HasCompletedAllStages(string nickName, int requiredStages)
    {
        if (string.IsNullOrWhiteSpace(nickName) || requiredStages <= 0) return false;
        string target = nickName.Trim();
        var allRecords = QueryAllRecords();
        return HasCompletedStageRange(allRecords, target, 1, requiredStages)
            || HasCompletedStageRange(allRecords, target, HChapterContext.ForestStageOffset + 1, requiredStages);
    }

    private static bool HasCompletedStageRange(List<HClearRecord> allRecords, string targetNick, int minStage, int stageCount)
    {
        int clamped = Mathf.Clamp(stageCount, 1, 30);
        int fullMask = (1 << clamped) - 1;
        int maxStage = minStage + clamped - 1;
        int mask = 0;

        for (int i = 0; i < allRecords.Count; i++)
        {
            var r = allRecords[i];
            if (r == null || string.IsNullOrEmpty(r.nickName) || r.clearTime <= 0f) continue;
            if (r.stageNumber < minStage || r.stageNumber > maxStage) continue;
            if (!string.Equals(r.nickName.Trim(), targetNick, StringComparison.OrdinalIgnoreCase)) continue;

            mask |= 1 << (r.stageNumber - minStage);
            if (mask == fullMask) return true;
        }
        return false;
    }

    public void DeleteByNickName(string nickName)
    {
        if (string.IsNullOrWhiteSpace(nickName)) return;
        string target = nickName.Trim();

        // 대소문자/공백 변형까지 확실히 제거하기 위해 DB 원본 닉네임과 백업 목록을 모두 비교 삭제
        if (EnsureTable())
        {
            var dbRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns);
            var matchedNicks = new HashSet<string>();
            for (int i = 0; i < dbRows.Count; i++)
            {
                var r = dbRows[i];
                if (r != null && !string.IsNullOrEmpty(r.nickName)
                    && string.Equals(r.nickName.Trim(), target, StringComparison.OrdinalIgnoreCase))
                {
                    matchedNicks.Add(r.nickName);
                }
            }
            foreach (string rawNick in matchedNicks)
            {
                HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE nickName = ?", rawNick);
            }
        }

        var backup = LoadPrefsBackup();
        bool backupChanged = false;
        for (int i = backup.records.Count - 1; i >= 0; i--)
        {
            var r = backup.records[i];
            if (r == null || IsInvalidOrDummyNickName(r.nickName)
                || (!string.IsNullOrEmpty(r.nickName) && string.Equals(r.nickName.Trim(), target, StringComparison.OrdinalIgnoreCase)))
            {
                backup.records.RemoveAt(i);
                backupChanged = true;
            }
        }
        if (backupChanged)
        {
            SavePrefsBackup(backup);
        }

        InvalidateCache();
    }

    public void Rename(string oldNickName, string newNickName)
    {
        if (string.IsNullOrEmpty(oldNickName) || string.IsNullOrEmpty(newNickName) || oldNickName == newNickName) return;

        InvalidateCache();

        // 1. PlayerPrefs 백업 레코드를 먼저 동기화 (SQLite 갱신 전에 이전 닉네임이 백업에서 부활하지 않도록 방지)
        var backup = LoadPrefsBackup();
        var merged = new Dictionary<(int stage, string nick), HClearRecord>();
        bool backupChanged = false;
        for (int i = 0; i < backup.records.Count; i++)
        {
            var r = backup.records[i];
            if (r == null || IsInvalidOrDummyNickName(r.nickName) || r.clearTime <= 0f)
            {
                backupChanged = true;
                continue;
            }
            if (string.Equals(r.nickName, oldNickName, StringComparison.OrdinalIgnoreCase))
            {
                r.nickName = newNickName;
                backupChanged = true;
            }
            var key = (r.stageNumber, r.nickName);
            if (!merged.TryGetValue(key, out var existing) || r.clearTime < existing.clearTime)
            {
                if (existing != null) backupChanged = true;
                merged[key] = r;
            }
            else
            {
                backupChanged = true;
            }
        }
        if (backupChanged)
        {
            backup.records = new List<HClearRecord>(merged.Values);
            SavePrefsBackup(backup);
        }

        // 2. SQLite DB 레코드 직접 갱신 (SaveIfFaster->Get 호출로 백업이 재병합되거나 캐시가 오염되지 않도록 직접 머지)
        if (EnsureTable())
        {
            var oldRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE LOWER(nickName) = LOWER(?)", oldNickName);
            var targetRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE LOWER(nickName) = LOWER(?)", newNickName);
            HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE LOWER(nickName) = LOWER(?)", oldNickName);
            HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE LOWER(nickName) = LOWER(?)", newNickName);

            var fastestByStage = new Dictionary<int, HClearRecord>();
            void Accumulate(List<HClearRecord> source)
            {
                if (source == null) return;
                for (int i = 0; i < source.Count; i++)
                {
                    var row = source[i];
                    if (row == null || row.clearTime <= 0f) continue;
                    if (!fastestByStage.TryGetValue(row.stageNumber, out var prev) || row.clearTime < prev.clearTime)
                        fastestByStage[row.stageNumber] = row;
                }
            }
            Accumulate(oldRows);
            Accumulate(targetRows);

            string fallbackTime = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            foreach (var kv in fastestByStage)
            {
                var row = kv.Value;
                string recordedAt = string.IsNullOrEmpty(row.recordedAt) ? fallbackTime : row.recordedAt;
                HLocalDBMng.I.Execute(
                    "INSERT OR REPLACE INTO ClearRecord (stageNumber, nickName, clearTime, recordedAt) VALUES (?, ?, ?, ?)",
                    row.stageNumber, newNickName, row.clearTime, recordedAt);
            }
        }

        InvalidateCache();
    }

    public void DeleteAll()
    {
        InvalidateCache();
        if (EnsureTable())
        {
            HLocalDBMng.I.Execute("DELETE FROM ClearRecord");
        }
        PlayerPrefs.DeleteKey(BackupPrefsKey);
        PlayerPrefs.Save();
    }

    private static bool IsInvalidOrDummyNickName(string nickName)
    {
        if (string.IsNullOrWhiteSpace(nickName)) return true;
        string trimmed = nickName.Trim();
        return string.Equals(trimmed, "Deleted", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "Delete", StringComparison.OrdinalIgnoreCase);
    }

    private void UpsertCachedRecord(int stageNumber, string nickName, float clearTime, string recordedAt)
    {
        if (_cachedAllRecords == null) return;
        for (int i = 0; i < _cachedAllRecords.Count; i++)
        {
            var r = _cachedAllRecords[i];
            if (r != null && r.stageNumber == stageNumber && r.nickName == nickName)
            {
                if (r.clearTime <= 0f || clearTime < r.clearTime)
                {
                    r.clearTime = clearTime;
                    r.recordedAt = recordedAt;
                }
                return;
            }
        }
        _cachedAllRecords.Add(new HClearRecord
        {
            stageNumber = stageNumber,
            nickName = nickName,
            clearTime = clearTime,
            recordedAt = recordedAt
        });
    }

    private void CleanDeletedDummyRecords()
    {
        if (_hasCleanedDummyRecords) return;
        _hasCleanedDummyRecords = true;

        try
        {
            if (EnsureTable())
            {
                HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE LOWER(nickName) = 'deleted' OR LOWER(nickName) = 'delete'");
            }
        }
        catch (Exception) { }
    }

    private List<HClearRecord> QueryStageOrdered(int stageNumber)
    {
        var all = QueryAllRecords();
        var filtered = new List<HClearRecord>();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].stageNumber == stageNumber && all[i].clearTime > 0f && !string.IsNullOrEmpty(all[i].nickName))
            {
                filtered.Add(all[i]);
            }
        }
        filtered.Sort((a, b) =>
        {
            int c = a.clearTime.CompareTo(b.clearTime);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.recordedAt, b.recordedAt);
            if (c != 0) return c;
            return string.CompareOrdinal(a.nickName, b.nickName);
        });
        return filtered;
    }

    private List<HClearRecord> QueryAllRecords()
    {
        if (_cachedAllRecords != null)
            return _cachedAllRecords;

        CleanDeletedDummyRecords();
        var merged = new Dictionary<string, HClearRecord>();

        if (EnsureTable())
        {
            var dbRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns);
            for (int i = 0; i < dbRows.Count; i++)
            {
                var r = dbRows[i];
                if (r == null || IsInvalidOrDummyNickName(r.nickName) || r.clearTime <= 0f) continue;
                string key = $"{r.stageNumber}_{r.nickName}";
                merged[key] = r;
            }
        }

        var backup = LoadPrefsBackup();
        bool backupChanged = false;
        for (int i = backup.records.Count - 1; i >= 0; i--)
        {
            var r = backup.records[i];
            if (r == null || IsInvalidOrDummyNickName(r.nickName))
            {
                backup.records.RemoveAt(i);
                backupChanged = true;
                continue;
            }
            if (r.clearTime <= 0f) continue;
            string key = $"{r.stageNumber}_{r.nickName}";
            if (!merged.TryGetValue(key, out var existing) || r.clearTime < existing.clearTime)
            {
                merged[key] = r;
                if (HLocalDBMng.I != null)
                {
                    HLocalDBMng.I.Execute(
                        "INSERT OR REPLACE INTO ClearRecord (stageNumber, nickName, clearTime, recordedAt) VALUES (?, ?, ?, ?)",
                        r.stageNumber, r.nickName, r.clearTime, r.recordedAt ?? DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
                }
            }
        }

        // DB에만 있던 기록이 있으면 백업에도 동기화
        if (merged.Count > backup.records.Count)
        {
            backup.records = new List<HClearRecord>(merged.Values);
            backupChanged = true;
        }
        if (backupChanged)
        {
            SavePrefsBackup(backup);
        }

        _cachedAllRecords = new List<HClearRecord>(merged.Values);
        return _cachedAllRecords;
    }

    private static HClearRecordBackupList LoadPrefsBackup()
    {
        string json = PlayerPrefs.GetString(BackupPrefsKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var data = JsonUtility.FromJson<HClearRecordBackupList>(json);
                if (data != null && data.records != null) return data;
            }
            catch (Exception) { }
        }
        return new HClearRecordBackupList();
    }

    private static void SavePrefsBackup(HClearRecordBackupList data)
    {
        if (data == null) return;
        PlayerPrefs.SetString(BackupPrefsKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private static bool SaveToPrefsBackupIfFaster(int stageNumber, string nickName, float clearTime, string recordedAt)
    {
        var backup = LoadPrefsBackup();
        for (int i = 0; i < backup.records.Count; i++)
        {
            var r = backup.records[i];
            if (r.stageNumber == stageNumber && r.nickName == nickName)
            {
                if (r.clearTime > 0f && clearTime >= r.clearTime)
                    return false;
                r.clearTime = clearTime;
                r.recordedAt = recordedAt;
                SavePrefsBackup(backup);
                return true;
            }
        }

        backup.records.Add(new HClearRecord
        {
            stageNumber = stageNumber,
            nickName = nickName,
            clearTime = clearTime,
            recordedAt = recordedAt
        });
        SavePrefsBackup(backup);
        return true;
    }

    private bool EnsureTable()
    {
        var db = HLocalDBMng.EnsureInstance();
        if (db == null) return false;
        if (_isTableReady) return true;
        db.Execute(CreateTableQuery);
        _isTableReady = true;
        return true;
    }

    private class CountRow
    {
        public int count { get; set; }
    }
}
