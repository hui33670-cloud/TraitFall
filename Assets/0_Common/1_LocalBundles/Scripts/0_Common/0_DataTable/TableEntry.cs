using System;

/// <summary>
/// 로드/파싱할 테이블 파일 하나를 설명한다.
/// TableDataJ/{fileName}.json(에디터), TableData/bin_{fileName}.bytes(빌드)에 대응한다.
/// </summary>
public class TableEntry
{
    /// <summary>확장자 없는 원본 파일명(대소문자 그대로).</summary>
    public readonly string fileName;
    /// <summary>진행률 UI 등에 표시할 별칭.</summary>
    public readonly string alias;
    /// <summary>파싱 결과 타입(ItemData, ShopData 등).</summary>
    public readonly Type dataType;

    public TableEntry(string fileName, string alias, Type dataType)
    {
        this.fileName = fileName;
        this.alias = alias;
        this.dataType = dataType;
    }
}
