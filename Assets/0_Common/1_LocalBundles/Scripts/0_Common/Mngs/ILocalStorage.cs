/// <summary>
/// 로컬 저장 추상화. 게임 코드는 이 인터페이스만 알면 되고,
/// 실제 저장 방식(SQLite 등)은 구현체가 담당한다.
/// </summary>
public interface ILocalStorage
{
    void Initialize();
    void SaveJson<T>(string category, string rowKey, T data);
    T LoadJson<T>(string category, string rowKey);
    void DeleteJson(string category, string rowKey);
    int Execute(string sql, params object[] args);
    System.Collections.Generic.List<T> Query<T>(string sql, params object[] args) where T : new();
    void Close();
}
