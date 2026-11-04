using System.IO;
using SQLite;
using UnityEngine;
using kgsh.debug.log;

/// <summary>
/// SQLite(info.db) 기반 ILocalStorage 구현체.
/// JsonStore 테이블에 category/rowKey 단위로 JSON을 저장한다.
/// </summary>
public class HSQLiteLocalStorage : ILocalStorage
{
    #region 쿼리's
    const string CreateTableQuery = @"
        CREATE TABLE IF NOT EXISTS JsonStore (
            category  TEXT NOT NULL,
            rowKey    TEXT NOT NULL,
            jsonData  TEXT NOT NULL,
            PRIMARY KEY (category, rowKey));
        ";

    const string InsertQuery = @"
        INSERT OR REPLACE INTO
            JsonStore (category, rowKey, jsonData)
        VALUES
            (?, ?, ?)";

    const string DeleteQuery = @"
        DELETE FROM
            JsonStore
        WHERE
            category = ? AND rowKey = ?";

    const string SelectQuery = @"
        SELECT
            jsonData
        FROM
            JsonStore
        WHERE 
            category = ? AND rowKey = ? LIMIT 1";
    #endregion

    SQLiteConnection _connection;                   //!< SQLiteConnection은 IDisposable이므로 Close()를 호출해야 한다.
    bool _isInitialized;                            //!< 초기화 여부. Initialize()는 여러 번 호출될 수 있으므로 한 번만 수행하도록 체크.

    public string DbPath { get; private set; }      //!< DB 파일 경로. Application.persistentDataPath/info.db

    /// <summary>
    /// info.db 암호화 키(SQLite3MultipleCiphers, PRAGMA key). 앱 내부 고정 키라 리버스 엔지니어링까지
    /// 막지는 못하지만, DB 브라우저 등으로 파일을 직접 열어 값을 열람/수정하는 건 막는다.
    /// </summary>
    const string DbEncryptionKey = "51ad8d280dcdba1a3589d28012d32c3e19a9f3903e0b7f74";

    /// <summary>
    /// ILocalStorage.Close() 구현. SQLiteConnection.Dispose() 호출.
    /// </summary>
    public void Close()
    {
        _connection?.Close();
        _connection = null;
        _isInitialized = false;
    }

    /// <summary>
    /// ILocalStorage.Initialize() 구현. DB 연결 및 JsonStore 테이블 생성.
    /// </summary>
    public void Initialize()
    {
        if (_isInitialized)
            return;

        //!< DB 파일 경로: Application.persistentDataPath/info.db
        DbPath = Path.Combine(Application.persistentDataPath, "info.db");

        try
        {
            OpenAndPrepare();
        }
        catch (SQLiteException)
        {
            //!< 암호화 적용 전(평문)으로 만들어졌거나 키가 안 맞는 DB. 새 암호화 DB로 재생성한다.
            _connection?.Close();
            File.Delete(DbPath);
            OpenAndPrepare();
        }

        //!< 초기화 완료
        _isInitialized = true;

        if (DebugMng.I != null)
            DebugMng.I.D($"[HSQLiteLocalStorage] Initialized: {DbPath}");
        else
            Debug.Log($"[HSQLiteLocalStorage] Initialized: {DbPath}");

    }

    /// <summary>
    /// 암호화 키로 SQLiteConnection을 열고 JsonStore 테이블을 준비한다.
    /// DbPath의 파일이 평문이거나 키가 안 맞으면 SQLiteException이 던져진다.
    /// </summary>
    void OpenAndPrepare()
    {
        var connectionString = new SQLiteConnectionString(
            DbPath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create,
            true,
            key: DbEncryptionKey);
        _connection = new SQLiteConnection(connectionString);
        //!< 기존 테이블 삭제 후 새로 생성 (테스트용)
        _connection.Execute("DROP TABLE IF EXISTS PlayerSave");
        //!< JsonStore 테이블 생성
        _connection.Execute(CreateTableQuery);
    }

    /// <summary>
    /// ILocalStorage.SaveJson() 구현. category/rowKey 단위로 JSON 저장 (UPSERT).
    /// </summary>
    /// <typeparam name="T">저장할 데이터의 타입</typeparam>
    /// <param name="category">카테고리</param>
    /// <param name="rowKey">행 키</param>
    /// <param name="data">저장할 데이터</param>
    public void SaveJson<T>(string category, string rowKey, T data)
    {
        if (data == null || string.IsNullOrEmpty(category) || string.IsNullOrEmpty(rowKey))
            return;

        //!< EnsureInitialized() 호출하여 초기화 확인
        EnsureInitialized();

        //!< JSON 직렬화
        var json = JsonUtility.ToJson(data);
        _connection.Execute(
            InsertQuery,
            category,
            rowKey,
            json);
    }

    /// <summary>
    /// ILocalStorage.LoadJson() 구현. category/rowKey 단위로 JSON 로드. 없으면 null 반환.
    /// </summary>
    /// <typeparam name="T">로드할 데이터의 타입</typeparam>
    /// <param name="category">카테고리</param>
    /// <param name="rowKey">행 키</param>
    /// <returns>로드한 데이터 또는 없으면 null</returns>
    public T LoadJson<T>(string category, string rowKey)
    {
        if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(rowKey))
            return default;

        EnsureInitialized();

        var rows = _connection.Query<JsonStoreRow>(
            SelectQuery,
            category,
            rowKey);

        if (rows == null || rows.Count == 0 || string.IsNullOrEmpty(rows[0].jsonData))
            return default;

        return JsonUtility.FromJson<T>(rows[0].jsonData);
    }

    /// <summary>
    /// ILocalStorage.DeleteJson() 구현. category/rowKey 단위로 JSON 행 삭제.
    /// </summary>
    /// <param name="category">카테고리</param>
    /// <param name="rowKey">행 키</param>
    public void DeleteJson(string category, string rowKey)
    {
        if (string.IsNullOrEmpty(category) || string.IsNullOrEmpty(rowKey))
            return;

        EnsureInitialized();

        _connection.Execute(
            DeleteQuery,
            category,
            rowKey);
    }

    /// <summary>
    /// ILocalStorage.Execute() 구현. 임의 SQL 실행.
    /// </summary>
    /// <param name="sql">실행할 SQL 문</param>
    /// <param name="args">SQL 문에 바인딩할 인자들</param>
    /// <returns>영향을 받은 행의 수</returns>
    public int Execute(string sql, params object[] args)
    {
        EnsureInitialized();
        return _connection.Execute(sql, args);
    }

    /// <summary>
    /// ILocalStorage.Query() 구현. SELECT 결과를 T의 public 프로퍼티(get/set)에 컬럼명으로 매핑해 반환.
    /// </summary>
    public System.Collections.Generic.List<T> Query<T>(string sql, params object[] args) where T : new()
    {
        EnsureInitialized();
        return _connection.Query<T>(sql, args);
    }

    /// <summary>
    /// 초기화 여부 확인. 초기화되지 않았으면 Initialize() 호출.
    /// </summary>
    void EnsureInitialized()
    {
        if (!_isInitialized)
            Initialize();
    }
    
    /// <summary>
    /// JsonStoreRow 클래스 정의. JsonStore 테이블의 행을 나타냄.
    /// </summary>
    class JsonStoreRow
    {
        public string jsonData { get; set; }
    }
}
