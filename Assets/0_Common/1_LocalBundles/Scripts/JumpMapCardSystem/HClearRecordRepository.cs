using System;
using System.Collections.Generic;

/// <summary>층별 순위표의 한 줄. (층, 닉네임)당 최단 클리어 시간 1건만 보관합니다.</summary>
public class HClearRecord
{
    public int stageNumber { get; set; }
    public string nickName { get; set; }
    public float clearTime { get; set; }
    public string recordedAt { get; set; }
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
    /// <summary>oldNickName의 기록을 newNickName으로 옮깁니다. 둘 다 기록이 있으면 더 빠른 쪽을 남깁니다.</summary>
    void Rename(string oldNickName, string newNickName);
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

    private bool _isTableReady;

    public bool SaveIfFaster(int stageNumber, string nickName, float clearTime)
    {
        if (!EnsureTable() || clearTime <= 0f || string.IsNullOrEmpty(nickName)) return false;
        string recordedAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        return HLocalDBMng.I.Execute(UpsertQuery, stageNumber, nickName, clearTime, recordedAt) > 0;
    }

    public HClearRecord Get(int stageNumber, string nickName)
    {
        if (!EnsureTable()) return null;
        var rows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE stageNumber = ? AND nickName = ? LIMIT 1", stageNumber, nickName);
        return rows.Count > 0 ? rows[0] : null;
    }

    public List<HClearRecord> GetTop(int stageNumber, int count)
    {
        if (!EnsureTable()) return new List<HClearRecord>();
        return HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE stageNumber = ? ORDER BY clearTime ASC, recordedAt ASC LIMIT ?", stageNumber, count);
    }

    public int GetRank(int stageNumber, string nickName)
    {
        var mine = Get(stageNumber, nickName);
        if (mine == null) return 0;
        var rows = HLocalDBMng.I.Query<CountRow>("SELECT COUNT(*) AS count FROM ClearRecord WHERE stageNumber = ? AND clearTime < ?", stageNumber, mine.clearTime);
        return (rows.Count > 0 ? rows[0].count : 0) + 1;
    }

    public void Rename(string oldNickName, string newNickName)
    {
        if (!EnsureTable() || string.IsNullOrEmpty(oldNickName) || string.IsNullOrEmpty(newNickName) || oldNickName == newNickName) return;

        var oldRows = HLocalDBMng.I.Query<HClearRecord>(SelectColumns + " WHERE nickName = ?", oldNickName);
        foreach (var row in oldRows)
            SaveIfFaster(row.stageNumber, newNickName, row.clearTime);
        HLocalDBMng.I.Execute("DELETE FROM ClearRecord WHERE nickName = ?", oldNickName);
    }

    public void DeleteAll()
    {
        if (!EnsureTable()) return;
        HLocalDBMng.I.Execute("DELETE FROM ClearRecord");
    }

    private bool EnsureTable()
    {
        if (HLocalDBMng.I == null) return false;
        if (_isTableReady) return true;
        HLocalDBMng.I.Execute(CreateTableQuery);
        _isTableReady = true;
        return true;
    }

    private class CountRow
    {
        public int count { get; set; }
    }
}
