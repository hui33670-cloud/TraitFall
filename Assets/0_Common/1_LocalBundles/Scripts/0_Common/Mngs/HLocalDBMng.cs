using KGSHLib;
using UnityEngine;

/// <summary>
/// 로컬 저장 브릿지. 게임 코드는 이 클래스(HLocalDBMng.I)만 알면 되고,
/// 실제 저장 구현(ILocalStorage)은 내부에서 교체 가능하다.
/// </summary>
public class HLocalDBMng : Singleton<HLocalDBMng>
{
    readonly ILocalStorage _storage = new HSQLiteLocalStorage();

    protected HLocalDBMng() { }

    private void Awake()
    {
        if (m_Instance == null)
        {
            m_Instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);
        }
        else if (m_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _storage.Initialize();
    }

    /// <summary>
    /// 어떤 씬(로비/인게임)에서 시작하더라도 HLocalDBMng 싱글톤이 파괴되지 않고 유지되도록 보장합니다.
    /// </summary>
    public static HLocalDBMng EnsureInstance()
    {
        if (m_Instance == null)
        {
            m_Instance = FindFirstObjectByType<HLocalDBMng>();
            if (m_Instance == null && Application.isPlaying)
            {
                var go = new GameObject("[HLocalDBMng]");
                DontDestroyOnLoad(go);
                m_Instance = go.AddComponent<HLocalDBMng>();
                m_Instance.Initialize();
            }
        }
        return m_Instance;
    }

    protected override void OnDestroy()
    {
        if (m_Instance == this)
        {
            base.OnDestroy();
            _storage.Close();
        }
    }

    /// <summary>
    /// DB 연결 및 JsonStore 테이블 생성.
    /// </summary>
    public void Initialize() => _storage.Initialize();

    /// <summary>
    /// JSON 객체 저장 (UPSERT).
    /// </summary>
    public void SaveJson<T>(string category, string rowKey, T data) => _storage.SaveJson(category, rowKey, data);

    /// <summary>
    /// JSON 객체 로드. 없으면 null.
    /// </summary>
    public T LoadJson<T>(string category, string rowKey) => _storage.LoadJson<T>(category, rowKey);

    /// <summary>
    /// 저장된 JSON 행 삭제.
    /// </summary>
    public void DeleteJson(string category, string rowKey) => _storage.DeleteJson(category, rowKey);

    /// <summary>
    /// 학생 확장용 — 임의 SQL 실행.
    /// </summary>
    public int Execute(string sql, params object[] args) => _storage.Execute(sql, args);

    /// <summary>
    /// SELECT 쿼리 실행 후 T 목록으로 반환 (컬럼명 = T의 public 프로퍼티명).
    /// </summary>
    public System.Collections.Generic.List<T> Query<T>(string sql, params object[] args) where T : new() => _storage.Query<T>(sql, args);
}
