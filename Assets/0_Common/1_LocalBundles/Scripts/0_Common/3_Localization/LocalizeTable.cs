namespace kgsh.localization
{
    /// <summary>
    /// String Table Collection 선택용 enum. 실제 컬렉션 이름 매핑은 <see cref="TextLocalizer"/> 안의 TableName().
    /// 현재 프로젝트엔 Localize 컬렉션 하나뿐이며, 컬렉션을 추가하면 여기에 값을 늘리고 매핑도 함께 갱신합니다.
    /// </summary>
    public enum LocalizeTable
    {
        /// <summary>Localize.asset — Localize_ko-KR / Localize_en</summary>
        Localize,
    }
}
