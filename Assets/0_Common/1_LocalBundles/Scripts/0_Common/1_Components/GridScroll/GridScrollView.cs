using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// 스크롤 격자(그리드) 뷰. CircularScrollingList처럼 "화면에 보이는 만큼만" 셀을 풀링해서
/// 재사용한다 — 콘텐츠가 몇 개든 실제로 Instantiate되는 셀 수는
/// (CrossAxisCount × (보이는 개수 + 버퍼))로 고정된다.
/// Unity 기본 GridLayoutGroup + ScrollRect 조합과 달리 화면 밖 콘텐츠까지 전부 인스턴스화하지 않는다.
/// <para/>
/// CircularScrollingList와 달리 커브 기반 등장/배치 애니메이션은 없다 — 단순 드래그 + 상수 감쇠(관성)만 지원하고,
/// 순환(무한 반복)도 하지 않는다(양 끝에서 멈춤 — 인벤토리 등 "끝이 있는" 콘텐츠에 맞는 동작).
/// <para/>
/// 별도 뷰포트 필드 없이 <b>자기 자신의 RectTransform 크기</b>를 뷰포트로 사용한다(CircularScrollingList와
/// 동일한 방식). 화면 밖 셀을 가리려면 이 오브젝트(또는 이 오브젝트를 크기 그대로 감싸는 부모)에
/// 직접 <c>RectMask2D</c>를 붙인다 — 별도 부모 패널을 두고 크기를 다르게 주면 배치가 어긋난다.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class GridScrollView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    /// <summary>스크롤이 진행되는 주축(main axis) 방향.</summary>
    public enum Direction
    {
        Vertical,
        Horizontal,
    }

    [Header("Content")]
    [SerializeField] private GridScrollBank _bank;
    [SerializeField] private GridScrollCell _cellPrefab;

    [Header("Layout")]
    [SerializeField] private Direction _direction = Direction.Vertical;
    /// <summary>스크롤 방향과 수직인 축(교차축)에 고정으로 배치할 셀 개수.
    /// Vertical이면 "열(Columns)" 개수, Horizontal이면 "행(Rows)" 개수를 뜻한다.</summary>
    [FormerlySerializedAs("_columns")]
    [SerializeField, Min(1)] private int _crossAxisCount = 4;
    [SerializeField] private Vector2 _cellSize = new Vector2(150f, 150f);
    [SerializeField] private Vector2 _spacing = new Vector2(10f, 10f);
    [FormerlySerializedAs("_bufferRows")]
    [SerializeField, Min(0)] private int _bufferCount = 1;

    [Header("Movement")]
    [SerializeField] private float _damping = 8f;
    [FormerlySerializedAs("_wheelRowsPerNotch")]
    [SerializeField] private float _wheelStepsPerNotch = 1f;

    /// <summary>셀이 클릭됐을 때 발생. (콘텐츠 인덱스, 콘텐츠)를 전달한다.</summary>
    public event Action<int, IGridScrollContent> ItemSelected;

    /// <summary>교차축 셀 개수(Vertical=열, Horizontal=행). 커스텀 인스펙터에서 라벨을 바꿔 보여준다.</summary>
    public int CrossAxisCount => _crossAxisCount;
    public Direction ScrollDirection => _direction;

    RectTransform _rectTransform;
    Camera _canvasRefCamera;

    [SerializeField] private List<GridScrollCell> _cells = new List<GridScrollCell>();
    int _poolMainCount;
    float _mainAxisStep;
    float _maxScrollOffset;
    /// <summary>Horizontal에서 한 행(교차축)의 폭(열 개수) — Ceil(콘텐츠 개수 / crossAxisCount).
    /// Vertical에서는 쓰이지 않는다(행이 원래 무제한).</summary>
    int _mainAxisLength;

    /// <summary>0 = 시작(위/왼쪽). 커질수록 콘텐츠 뒤쪽(아래/오른쪽)이 보이도록 스크롤된 상태.</summary>
    float _scrollOffset;
    float _velocity;
    bool _isDragging;
    float _lastMainAxisLocalPos;

    bool _isInitialized;

    void Start()
    {
        Initialize();
    }

    /// <summary>풀을 만들고 초기 상태를 표시한다. 이미 초기화됐으면 아무 것도 하지 않는다.</summary>
    public void Initialize()
    {
        if (_isInitialized)
            return;

        BuildAndArrange();
        _isInitialized = true;
    }

    void BuildAndArrange()
    {
        _rectTransform = (RectTransform)transform;

        var parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            _canvasRefCamera = parentCanvas.worldCamera;

        float mainCellSize = _direction == Direction.Vertical ? _cellSize.y : _cellSize.x;
        float mainSpacing = _direction == Direction.Vertical ? _spacing.y : _spacing.x;
        _mainAxisStep = mainCellSize + mainSpacing;

        float viewportMainSize = _direction == Direction.Vertical ? _rectTransform.rect.height : _rectTransform.rect.width;
        int visibleMainCount = Mathf.Max(1, Mathf.CeilToInt(viewportMainSize / _mainAxisStep));
        _poolMainCount = visibleMainCount + _bufferCount * 2;

        BuildPool();
        RecalculateMaxScroll();
        _scrollOffset = 0f;
        RepositionAndRefreshCells();
    }

    void BuildPool()
    {
#if UNITY_EDITOR
        int undoGroupID = Undo.GetCurrentGroup();
#endif
        foreach (var cell in _cells)
        {
            if (cell == null)
                continue;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                Undo.DestroyObjectImmediate(cell.gameObject);
            else
#endif
                Destroy(cell.gameObject);
        }
        _cells.Clear();

        int poolSize = _crossAxisCount * _poolMainCount;
        for (int i = 0; i < poolSize; i++)
        {
            GridScrollCell cell;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                cell = (GridScrollCell)PrefabUtility.InstantiatePrefab(_cellPrefab, _rectTransform);
                Undo.RegisterCreatedObjectUndo(cell.gameObject, "Generate Cells and Arrange");
            }
            else
#endif
                cell = Instantiate(_cellPrefab, _rectTransform);

            cell.name = _cellPrefab.name + " (" + i + ")";
            cell.Clicked += OnCellClicked;
            _cells.Add(cell);
        }
#if UNITY_EDITOR
        Undo.CollapseUndoOperations(undoGroupID);
#endif
    }

#if UNITY_EDITOR
    /// <summary>
    /// 에디터에서 셀을 미리 생성/배치해서 프리뷰한다(Play 중에는 아무 것도 하지 않음).
    /// Bank가 실제 콘텐츠를 채우는 시점(보통 Awake, Play 중에만 실행)이 아니라서 콘텐츠는 비어있는 채로
    /// 배치만(개수/위치) 미리 볼 수 있다 — CircularScrollingList의 "Generate Boxes and Arrange"와 같은 동작.
    /// </summary>
    public void GenerateAndArrangeCells()
    {
        if (Application.isPlaying)
            return;

        BuildAndArrange();
    }
#endif

    /// <summary>뱅크의 콘텐츠 개수가 바뀌었을 때(아이템 추가/삭제 등) 호출해서 다시 표시한다.</summary>
    public void Refresh()
    {
        if (!_isInitialized)
        {
            Initialize();
            return;
        }

        RecalculateMaxScroll();
        _scrollOffset = Mathf.Clamp(_scrollOffset, 0f, _maxScrollOffset);
        RepositionAndRefreshCells();
    }

    void RecalculateMaxScroll()
    {
        int contentCount = _bank != null ? _bank.GetContentCount() : 0;
        // Vertical: 필요한 행 개수. Horizontal: 한 행(교차축)당 채울 열 개수(=행 폭) — 왼쪽부터 채우고
        // 이 폭을 넘기면 다음 행으로 넘어간다(전체 개수를 알고 있어야 계산되는 값이라 에디터 프리뷰
        // 중에는 콘텐츠가 0개라 0이 된다).
        _mainAxisLength = contentCount > 0 ? Mathf.CeilToInt(contentCount / (float)_crossAxisCount) : 0;
        float contentMainSize = _mainAxisLength > 0 ? _mainAxisLength * _mainAxisStep - GetMainSpacing() : 0f;
        float viewportMainSize = _direction == Direction.Vertical ? _rectTransform.rect.height : _rectTransform.rect.width;
        _maxScrollOffset = Mathf.Max(0f, contentMainSize - viewportMainSize);
    }

    float GetMainSpacing() => _direction == Direction.Vertical ? _spacing.y : _spacing.x;

    /// <summary>현재 _scrollOffset 기준으로 풀 안의 모든 셀의 위치/콘텐츠를 다시 계산해서 반영한다.</summary>
    void RepositionAndRefreshCells()
    {
        bool isVertical = _direction == Direction.Vertical;
        float mainCellSize = isVertical ? _cellSize.y : _cellSize.x;
        float crossCellSize = isVertical ? _cellSize.x : _cellSize.y;
        float crossSpacing = isVertical ? _spacing.x : _spacing.y;
        float crossStep = crossCellSize + crossSpacing;

        // 교차축(스크롤과 수직인 축)에 남는 공간이 있으면 좌우(또는 상하)에 균등하게 배분해서 가운데 정렬한다.
        float viewportCrossSize = isVertical ? _rectTransform.rect.width : _rectTransform.rect.height;
        float crossContentSize = _crossAxisCount * crossCellSize + Mathf.Max(0, _crossAxisCount - 1) * crossSpacing;
        float crossOffset = Mathf.Max(0f, (viewportCrossSize - crossContentSize) * 0.5f);

        int topVisibleMain = Mathf.FloorToInt(_scrollOffset / _mainAxisStep) - _bufferCount;
        int contentCount = _bank != null ? _bank.GetContentCount() : 0;

        for (int i = 0; i < _cells.Count; i++)
        {
            int poolMain = i / _crossAxisCount;
            int crossIndex = i % _crossAxisCount;
            int logicalMain = topVisibleMain + poolMain;
            // Vertical: 위→아래로 행이 진행하며 각 행은 왼쪽부터 crossAxisCount(열)개씩 채운다.
            // Horizontal: 오른쪽으로 열이 진행하며, 각 행(crossIndex)은 왼쪽부터 mainAxisLength(그 행의 폭)개씩
            // 채운 뒤 다음 행으로 넘어간다 — 그래서 왼쪽→오른쪽, 위→아래 순서로 읽힌다.
            int contentIndex = isVertical
                ? logicalMain * _crossAxisCount + crossIndex
                : crossIndex * _mainAxisLength + logicalMain;

            float crossPos = crossOffset + crossIndex * crossStep + crossCellSize * 0.5f;
            float mainPos = logicalMain * _mainAxisStep - _scrollOffset + mainCellSize * 0.5f;

            var cell = _cells[i];
            cell.RectTransform.anchoredPosition = isVertical
                ? new Vector2(crossPos, -mainPos)
                : new Vector2(mainPos, -crossPos);

#if UNITY_EDITOR
            if (!Application.isPlaying)
                // 에디터 프리뷰: Bank의 실제 콘텐츠는 Play 중에만(Awake) 채워지므로 활성 상태는 건드리지
                // 않고 배치(위치)만 미리 보여준다 — CircularScrollingList의 프리뷰와 동일한 동작.
                continue;
#endif
            // Horizontal은 행 폭(mainAxisLength)을 넘어서는 열은 다음 행의 콘텐츠와 인덱스가 겹치므로
            // 별도로 막아준다(Vertical은 행이 원래 무제한이라 이 검사가 필요 없다).
            bool withinRowWidth = isVertical || logicalMain < _mainAxisLength;
            bool isValid = logicalMain >= 0 && withinRowWidth && contentIndex >= 0 && contentIndex < contentCount;
            var content = isValid ? _bank.GetContent(contentIndex) : null;
            cell.SetContent(isValid ? contentIndex : -1, content);
        }
    }

    void OnCellClicked(GridScrollCell cell)
    {
        if (!cell.HasContent || _bank == null)
            return;

        ItemSelected?.Invoke(cell.ContentID, _bank.GetContent(cell.ContentID));
    }

    #region Drag / Scroll

    bool GetMainAxisLocalPos(Vector2 screenPoint, out float localPos)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rectTransform, screenPoint, _canvasRefCamera, out var localPoint))
        {
            localPos = 0f;
            return false;
        }

        localPos = _direction == Direction.Vertical ? localPoint.y : localPoint.x;
        return true;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (_maxScrollOffset <= 0f)
            return;

        _isDragging = true;
        _velocity = 0f;
        GetMainAxisLocalPos(eventData.position, out _lastMainAxisLocalPos);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isDragging)
            return;

        if (!GetMainAxisLocalPos(eventData.position, out var localPos))
            return;

        float delta = localPos - _lastMainAxisLocalPos;
        _lastMainAxisLocalPos = localPos;

        // Vertical: 위로 드래그(delta > 0, 로컬 Y는 위가 +)하면 스크롤이 진행(offset 증가)된다.
        // Horizontal: 왼쪽으로 드래그(delta < 0, 로컬 X는 오른쪽이 +)하면 스크롤이 진행된다.
        float sign = _direction == Direction.Vertical ? 1f : -1f;
        ApplyScrollDelta(sign * delta);
        _velocity = sign * delta / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _isDragging = false;
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (_maxScrollOffset <= 0f)
            return;

        ApplyScrollDelta(eventData.scrollDelta.y * _mainAxisStep * _wheelStepsPerNotch);
        _velocity = 0f;
    }

    void ApplyScrollDelta(float delta)
    {
        _scrollOffset = Mathf.Clamp(_scrollOffset + delta, 0f, _maxScrollOffset);
        RepositionAndRefreshCells();
    }

    void Update()
    {
        if (!_isInitialized || _isDragging)
            return;

        if (Mathf.Approximately(_velocity, 0f))
            return;

        // 관성: 매 프레임 속도를 상수 비율로 감쇠시키며 이동(커브 없이 단순 지수 감쇠).
        _scrollOffset = Mathf.Clamp(_scrollOffset + _velocity * Time.deltaTime, 0f, _maxScrollOffset);
        RepositionAndRefreshCells();

        _velocity *= Mathf.Exp(-_damping * Time.deltaTime);
        if (Mathf.Abs(_velocity) < 1f || _scrollOffset <= 0f || _scrollOffset >= _maxScrollOffset)
            _velocity = 0f;
    }

    #endregion
}
