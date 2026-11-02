using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// TableManifest에 등록된 모든 테이블(json)을 로드·파싱해서 들고 있는 매니저(4. 관리 클래스).
/// 다른 Mng들과 달리 MonoBehaviour(Singleton)가 아닌 static class다 — 씬 배치나 GameObject
/// 라이프사이클과 무관한 전역 데이터 캐시라 이 형태가 더 단순하다(프로젝트 컨벤션의 의도적 예외).
/// 게임 코드는 TableMng.Get&lt;ItemData&gt;()처럼 타입으로 접근한다.
/// </summary>
public static class TableMng
{
    static readonly Dictionary<Type, ITableData> _tables = new Dictionary<Type, ITableData>();
    static readonly Dictionary<(Type, int), TableRowBase> _rowCache = new Dictionary<(Type, int), TableRowBase>();

    /// <summary>
    /// TableManifest.Entries를 순서대로 로드·파싱한다.
    /// onProgress는 파일 하나가 끝날 때마다 호출된다(로딩 화면 진행률 표시용).
    /// </summary>
    public static async Task LoadAllAsync(Action<TableLoadProgress> onProgress = null)
    {
        _rowCache.Clear();
        var entries = TableManifest.Entries;
        for (int i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];

            var json = await TableLoader.LoadJsonAsync(entry.fileName);
            //!< JsonUtility 파싱 + iID 필터링(리플렉션)은 순수 C# 작업이라 백그라운드 스레드로 넘겨 메인 스레드를 안 막는다.
            var data = (ITableData)await Task.Run(() => TableParser.Parse(json, entry.dataType));
            _tables[entry.dataType] = data;

            // 로드 시점에 행 캐시 사전 인덱싱 (이후 런타임 조회 시 리플렉션/GC 0)
            IndexTableRows(data);

            onProgress?.Invoke(new TableLoadProgress
            {
                currentIndex = i + 1,
                totalCount = entries.Length,
                alias = entry.alias,
            });

            //!< 테이블/데이터가 늘어도 매 파일 처리 후 한 프레임은 양보해서 프로그레스바가 끊기지 않게 한다.
            await Task.Yield();
        }
    }

    static void IndexTableRows(ITableData data)
    {
        if (data == null) return;
        foreach (var field in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.GetValue(data) is System.Collections.IEnumerable list)
            {
                foreach (var item in list)
                {
                    if (item is TableRowBase row)
                    {
                        _rowCache[(row.GetType(), row.iID)] = row;
                    }
                }
            }
        }
    }

    /// <summary>로드 완료된 테이블 데이터를 타입으로 가져온다. 없으면 null.</summary>
    public static T Get<T>() where T : class, ITableData
    {
        return _tables.TryGetValue(typeof(T), out var data) ? (T)data : null;
    }

    /// <summary>
    /// 로드된 모든 테이블을 뒤져서 iID가 일치하는 TRow 행을 찾는다(예: Get&lt;ItemConsumableRow&gt;(10000)).
    /// O(1) 캐시 딕셔너리를 사용하여 리플렉션 및 가비지 할당 없이 즉시 반환한다.
    /// </summary>
    public static TRow Get<TRow>(int iID) where TRow : TableRowBase
    {
        if (_rowCache.TryGetValue((typeof(TRow), iID), out var cached))
            return (TRow)cached;

        // 캐시에 없는 경우(동적 추가 등) fallback 탐색 후 캐시 등록
        foreach (var data in _tables.Values)
        {
            foreach (var field in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!(field.GetValue(data) is List<TRow> list))
                    continue;

                foreach (var row in list)
                {
                    if (row.iID == iID)
                    {
                        _rowCache[(typeof(TRow), iID)] = row;
                        return row;
                    }
                }
            }
        }

        return null;
    }
}
