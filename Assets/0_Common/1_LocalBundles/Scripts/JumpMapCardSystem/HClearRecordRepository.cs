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
    /// <summary>oldNickName의 기록을 newNickName으로 옮깁니다. 둘 다 기록이 있으면 더 빠른 쪽을 남깁니다.</summary>
    void Rename(string oldNickName, string newNickName);
    /// <summary>해당 닉네임이 기존 기록(DB 또는 백업)에 이미 존재하는지 확인합니다. ignoreNickName은 검사에서 제외합니다.</summary>
    bool IsNickNameTaken(string nickName, string ignoreNickName = null);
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
        return savedInDb || savedInBackup;
    }

    public HClearRecord Get(int stageNumber, string nickName)
    {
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
        var allRecords = QueryAllRecords();
        var map = new Dictionary<string, HOverallRecord>();
        for (int i = 0; i < allRecords.Count; i++)
        {
            var rec = allRecords[i];
            if (string.IsNullOrEmpty(rec.nickName) || rec.clearTime <= 0f) continue;
            if (!map.TryGetValue(rec.nickName, out var ov))
            {
                ov = new HOverallRecord { nickName = rec.nickName, clearedCount = 0, totalTime = 0f };
                map[rec.nickName] = ov;
            }
            ov.clearedCount++;
            ov.totalTime += rec.clearTime;
        }

        var rows = new List<HOverallRecord>(map.Values);
        rows.Sort((a, b) =>
        {
            int c = b.clearedCount.CompareTo(a.clearedCount);
            if (c != 0) return c;
            c = a.totalTime.CompareTo(b.totalTime);
            if (c != 0) return c;
            return string.CompareOrdinal(a.nickName, b.nickName);
        });

        return BuildSlice(rows, (a, b) => a.clearedCount == b.clearedCount && Mathf.Approximately(a.totalTime, b.totalTime), row => row.nickName == nickName, topCount, aroundRange);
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

    public void Rename(string oldNickName, string newNickName)
    {
        if (string.IsNullOrEmpty(oldNickName) || string.IsNullOrEmpty(newNickName) || oldNickName == newNickName) return;

        // 1. SQLite DB 레코드 갱신
        if (EnsureTable())
        {
            var oldRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE nickName = ?", oldNickName);
            foreach (var row in oldRows)
                SaveIfFaster(row.stageNumber, newNickName, row.clearTime);
            HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE nickName = ?", oldNickName);
        }

        // 2. PlayerPrefs 백업 레코드 동기화
        var backup = LoadPrefsBackup();
        bool backupChanged = false;
        for (int i = 0; i < backup.records.Count; i++)
        {
            var r = backup.records[i];
            if (r != null && r.nickName == oldNickName)
            {
                r.nickName = newNickName;
                backupChanged = true;
            }
        }
        if (backupChanged)
        {
            SavePrefsBackup(backup);
        }
    }

    public void DeleteAll()
    {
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

    private void CleanDeletedDummyRecords()
    {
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

        return new List<HClearRecord>(merged.Values);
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
