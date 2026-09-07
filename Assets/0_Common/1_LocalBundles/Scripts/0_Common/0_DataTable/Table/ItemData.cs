using System;
using System.Collections.Generic;

[Serializable]
public class ItemConsumableRow : TableRowBase
{
    public string name;
    public string explain;
}

/// <summary>
/// Item.json에 대응하는 테이블 데이터. 새 카테고리(KG_ITEM_GEAR, KG_ITEM_WEAPON 등)가 추가되면
/// 그에 맞는 Row 클래스와 필드를 이 클래스에 추가한다.
/// </summary>
[Serializable]
public class ItemData : ITableData
{
    public List<ItemConsumableRow> KG_ITEM_CONSUMABLE;
}
