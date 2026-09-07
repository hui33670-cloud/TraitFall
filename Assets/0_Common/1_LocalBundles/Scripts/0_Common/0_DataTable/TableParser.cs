using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// JSON 문자열을 지정한 테이블 데이터 타입으로 파싱한다.
/// JsonUtility 기반이라 각 테이블 데이터 클래스(ItemData, ShopData 등)는
/// 최상위가 object여야 하고, 배열/딕셔너리 키는 필드명으로 그대로 매핑되어야 한다.
/// </summary>
public static class TableParser
{
    public static object Parse(string json, Type dataType)
    {
        var data = JsonUtility.FromJson(json, dataType);
        PostProcessRows(data, dataType);
        return data;
    }

    /// <summary>
    /// 데이터 클래스의 List&lt;T&gt; 필드들을 순회하며, T가 TableRowBase를 상속하면
    /// iID가 0 이하인 행은 바로 제거하고(비활성/미사용 행), 남은 행에 대해서만 OnParsed()를 호출한다
    /// (파생 필드 계산 — 어차피 버려질 행에 계산 비용을 들이지 않는다).
    /// </summary>
    static void PostProcessRows(object data, Type dataType)
    {
        foreach (var field in dataType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!field.FieldType.IsGenericType || field.FieldType.GetGenericTypeDefinition() != typeof(List<>))
                continue;

            var rowType = field.FieldType.GetGenericArguments()[0];
            if (!typeof(TableRowBase).IsAssignableFrom(rowType))
                continue;

            if (!(field.GetValue(data) is IList list))
                continue;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                var row = (TableRowBase)list[i];

                if (row.iID <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }

                row.OnParsed();
            }
        }
    }
}
