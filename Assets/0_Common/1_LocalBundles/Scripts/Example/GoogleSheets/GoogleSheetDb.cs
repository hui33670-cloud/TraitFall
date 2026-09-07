using System.Collections.Generic;
using System.IO;
using SQLite;
using UnityEngine;

/// <summary>
/// 구글 시트 예제 전용 SQLite 저장소입니다. 본편 info.db와 완전히 분리된 GoogleSheet.db 파일을 씁니다.
/// 암호화 없이 단순 저장/조회만 합니다(테스트용).
/// </summary>
public class GoogleSheetDb
{
    const string CreateTableQuery = @"
        CREATE TABLE IF NOT EXISTS SheetData (
            key   TEXT NOT NULL PRIMARY KEY,
            value TEXT NOT NULL
        );";

    SQLiteConnection _connection;

    void EnsureInitialized()
    {
        if (_connection != null)
            return;

        string dbPath = Path.Combine(Application.persistentDataPath, "GoogleSheet.db");
        _connection = new SQLiteConnection(dbPath);
        _connection.Execute(CreateTableQuery);
    }

    /// <summary>entries를 key 기준으로 UPSERT 저장합니다.</summary>
    public void SaveEntries(List<GoogleSheetEntry> entries)
    {
        EnsureInitialized();

        foreach (var entry in entries)
        {
            _connection.Execute(
                "INSERT OR REPLACE INTO SheetData (key, value) VALUES (?, ?)",
                entry.key, entry.value);
        }
    }

    /// <summary>저장된 전체 항목을 불러옵니다.</summary>
    public List<GoogleSheetEntry> LoadEntries()
    {
        EnsureInitialized();
        return _connection.Query<GoogleSheetEntry>("SELECT key, value FROM SheetData");
    }

    public void Close()
    {
        _connection?.Close();
        _connection = null;
    }
}

/// <summary>구글 시트에서 가져온 한 행(key/value)을 나타냅니다. SQLite-net ORM 매핑을 위해 프로퍼티로 선언합니다.</summary>
public class GoogleSheetEntry
{
    public string key { get; set; }
    public string value { get; set; }
}
