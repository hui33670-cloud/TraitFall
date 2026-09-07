using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GridScrollView 예제용 인벤토리 아이템 뱅크. "아이템 001" 같은 라벨 + 색상 + 개수를 가진
/// 아이템을 개수만큼 만들어 제공한다(열 개수로 안 나눠떨어지는 개수라 마지막 줄이 다 안 채워지는 것도 확인 가능).
/// 다른 Example 스크립트와 마찬가지로 본편 매니저 의존 없이 자체적으로 데이터를 생성한다.
/// </summary>
public class InventoryGridBank : GridScrollBank
{
    [SerializeField] private int _numOfContents = 47;

    readonly List<InventoryItemContent> _contents = new List<InventoryItemContent>();

    void Awake()
    {
        for (int i = 0; i < _numOfContents; i++)
        {
            _contents.Add(new InventoryItemContent
            {
                Name = "아이템 " + (i + 1).ToString("D3"),
                Count = (i % 9) + 1,
                IconColor = Color.HSVToRGB((i * 0.13f) % 1f, 0.55f, 0.85f),
            });
        }
    }

    public override IGridScrollContent GetContent(int index) => _contents[index];

    public override int GetContentCount() => _contents.Count;
}

/// <summary>인벤토리 그리드 한 칸에 표시할 데이터.</summary>
public class InventoryItemContent : IGridScrollContent
{
    public string Name;
    public int Count;
    public Color IconColor;
}
