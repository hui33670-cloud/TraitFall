using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// GridScrollView의 셀(칸) 하나에 붙는 뷰의 기반 클래스. CircularScrollingList의 ListBox와 같은 역할 —
/// 상속해서 <see cref="UpdateDisplayContent"/>를 오버라이드하면 커스텀 셀을 만들 수 있다.
/// 루트(또는 인스펙터에 지정된) Button이 있으면 클릭 시 자동으로 <see cref="Clicked"/>를 올려보낸다.
/// </summary>
public class GridScrollCell : MonoBehaviour
{
    [SerializeField] private Button _button;

    /// <summary>이 셀이 표시 중인 콘텐츠의 인덱스. 빈 칸이면 -1.</summary>
    public int ContentID { get; private set; } = -1;

    /// <summary>이 셀이 콘텐츠를 표시 중인지(빈 칸이 아닌지).</summary>
    public bool HasContent => ContentID >= 0;

    /// <summary>이 셀이 클릭됐을 때 발생. GridScrollView가 구독해서 ContentID로 콘텐츠를 조회한다.</summary>
    public event Action<GridScrollCell> Clicked;

    RectTransform _rectTransform;

    /// <summary>이 셀의 RectTransform(GridScrollView가 위치 계산에 사용).</summary>
    public RectTransform RectTransform =>
        _rectTransform != null ? _rectTransform : (_rectTransform = (RectTransform)transform);

    protected virtual void Awake()
    {
        if (_button != null)
            _button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    /// <summary>
    /// 이 셀에 콘텐츠를 표시한다. contentID가 음수거나 content가 null이면 빈 칸으로 비활성화한다.
    /// </summary>
    public void SetContent(int contentID, IGridScrollContent content)
    {
        ContentID = contentID;
        bool hasContent = contentID >= 0 && content != null;
        gameObject.SetActive(hasContent);

        if (hasContent)
            UpdateDisplayContent(content);
    }

    /// <summary>표시할 콘텐츠를 UI에 반영한다. 하위 클래스에서 오버라이드해서 사용.</summary>
    protected virtual void UpdateDisplayContent(IGridScrollContent content)
    {
    }
}
