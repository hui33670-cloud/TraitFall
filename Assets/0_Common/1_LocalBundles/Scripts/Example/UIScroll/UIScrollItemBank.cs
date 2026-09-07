using System.Collections.Generic;
using AirFishLab.ScrollingList;
using AirFishLab.ScrollingList.ContentManagement;
using UnityEngine;

/// <summary>
/// CircularScrollingList 예제용 아이템 뱅크. "아이템 001" 같은 라벨을 개수만큼 만들어 제공한다.
/// 다른 Example 스크립트와 마찬가지로 본편 매니저 의존 없이 자체적으로 데이터를 생성한다.
/// </summary>
public class UIScrollItemBank : BaseListBank
{
    [SerializeField] private int _numOfContents = 20;

    readonly List<UIScrollItemContent> _contents = new List<UIScrollItemContent>();

    void Awake()
    {
        for (int i = 0; i < _numOfContents; i++)
        {
            _contents.Add(new UIScrollItemContent
            {
                Index = i + 1,
                Label = "아이템 " + (i + 1).ToString("D3"),
            });
        }
    }

    public override IListContent GetListContent(int index) => _contents[index];

    public override int GetContentCount() => _contents.Count;
}

/// <summary>스크롤 리스트 한 칸(ListBox)에 표시할 데이터.</summary>
public class UIScrollItemContent : IListContent
{
    public int Index;
    public string Label;
}
