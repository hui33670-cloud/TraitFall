/// <summary>
/// TableMng.LoadAllAsync 진행 상태(2. 프로그레스 표시). 로딩 화면 등에서 구독해서 표시한다.
/// </summary>
public struct TableLoadProgress
{
    /// <summary>현재 처리 중인 순번(1부터 시작).</summary>
    public int currentIndex;
    public int totalCount;
    /// <summary>파일명 대신 표시할 별칭(TableEntry.alias).</summary>
    public string alias;

    public float Percent => totalCount <= 0 ? 0f : (float)currentIndex / totalCount;
}
