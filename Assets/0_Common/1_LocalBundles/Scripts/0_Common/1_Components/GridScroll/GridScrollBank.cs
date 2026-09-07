using UnityEngine;

/// <summary>
/// GridScrollView가 표시할 콘텐츠를 제공하는 추상 클래스. CircularScrollingList의 BaseListBank와 같은 역할 —
/// 인덱스 하나당 콘텐츠 하나를 돌려주면 GridScrollView가 열 개수(Columns)에 맞춰 행/열로 자동 배치한다.
/// </summary>
public abstract class GridScrollBank : MonoBehaviour
{
    public abstract IGridScrollContent GetContent(int index);
    public abstract int GetContentCount();
}

/// <summary>GridScrollView 셀 하나에 표시할 콘텐츠를 나타내는 마커 인터페이스.</summary>
public interface IGridScrollContent
{
}
