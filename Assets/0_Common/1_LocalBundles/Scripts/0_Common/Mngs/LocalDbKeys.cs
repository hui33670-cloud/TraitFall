/// <summary>
/// JsonStore 논리 테이블(category) 이름 상수.
/// 새 데이터 종류를 추가할 때 여기에 문자열을 추가하세요.
/// <para>사용 예시:</para>
/// <code>
/// // 인벤토리 (List는 래퍼 클래스로 감싸기)
/// [System.Serializable]
/// public class InventorySave { public System.Collections.Generic.List&lt;int&gt; itemIds; }
///
/// var save = new InventorySave { itemIds = ids };
/// HLocalDBMng.I.SaveJson(LocalDbCategory.Inventory, LocalDbRowKey.Main, save);
/// var loaded = HLocalDBMng.I.LoadJson&lt;InventorySave&gt;(LocalDbCategory.Inventory, LocalDbRowKey.Main);
/// </code>
/// </summary>
public static class LocalDbCategory
{
    public const string Player = "Player";
    public const string Settings = "Settings";
    public const string Inventory = "Inventory";
    public const string StageRecord = "StageRecord";
}

/// <summary>
/// JsonStore 논리 테이블(rowKey) 이름 상수.
/// </summary>
public static class LocalDbRowKey
{
    public const string Main = "main";
    public const string Audio = "audio";
    public const string KeyBindings = "keyBindings";
}