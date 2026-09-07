using System;
using System.Collections.Generic;

[Serializable]
public class ShopPackageRow : TableRowBase
{
    public string name;
    public string explain;
}

[Serializable]
public class ShopConsumableRow : TableRowBase
{
    public string name;
    public string explain;
}

/// <summary>
/// Shop.json에 대응하는 테이블 데이터.
/// </summary>
[Serializable]
public class ShopData : ITableData
{
    public List<ShopPackageRow> KG_SHOP_PACKAGE;
    public List<ShopConsumableRow> KG_SHOP_CONSUMABLE;
}
