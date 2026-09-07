/// <summary>
/// 로드/파싱할 테이블 파일 목록(1. 파일 목록 구성). 새 테이블(json + 대응 클래스)을 추가하면
/// 여기에도 등록해야 TableMng.LoadAllAsync가 함께 처리한다.
/// </summary>
public static class TableManifest
{
    public static readonly TableEntry[] Entries =
    {
        new TableEntry("Item", "아이템 데이터", typeof(ItemData)),
        new TableEntry("Shop", "상점 데이터", typeof(ShopData)),
    };
}
