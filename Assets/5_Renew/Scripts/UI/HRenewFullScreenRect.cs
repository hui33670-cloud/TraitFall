using UnityEngine;

/// <summary>
/// SafeArea 안쪽에 있는 UI(팝업 딤 배경 등)를 화면 전체 크기로 늘립니다.
/// 부모가 SafeArea로 줄어들어도 루트 캔버스 영역을 덮도록 오프셋을 다시 계산해서, 노치 쪽이 비어 보이지 않게 합니다.
/// 사용법: 화면 전체를 덮어야 하는 오브젝트(예: ModalRoot의 Dim)에 붙이면 됩니다.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class HRenewFullScreenRect : MonoBehaviour
{
    private static readonly Vector3[] RootCorners = new Vector3[4];

    private RectTransform _selfRectTransform;
    private RectTransform _parentRectTransform;
    private RectTransform _rootCanvasRectTransform;

    private void OnEnable()
    {
        CacheReferences();
        Apply();
    }

    private void OnTransformParentChanged()
    {
        CacheReferences();
        Apply();
    }

    // SafeArea는 Update에서 앵커를 바꾸므로, 그 다음인 LateUpdate에서 맞춥니다.
    private void LateUpdate()
    {
        Apply();
    }

    private void CacheReferences()
    {
        _selfRectTransform = (RectTransform)transform;
        _parentRectTransform = transform.parent as RectTransform;

        Canvas parentCanvas = GetComponentInParent<Canvas>(true);
        _rootCanvasRectTransform = parentCanvas != null ? parentCanvas.rootCanvas.transform as RectTransform : null;
    }

    private void Apply()
    {
        if (_selfRectTransform == null || _parentRectTransform == null || _rootCanvasRectTransform == null)
        {
            CacheReferences();
            if (_selfRectTransform == null || _parentRectTransform == null || _rootCanvasRectTransform == null)
                return;
        }

        // 루트 캔버스(전체 화면)의 모서리를 부모 좌표로 옮겨서, 부모 영역 대비 얼마나 더 늘려야 하는지 구합니다.
        _rootCanvasRectTransform.GetWorldCorners(RootCorners);
        Vector2 rootMin = _parentRectTransform.InverseTransformPoint(RootCorners[0]);
        Vector2 rootMax = _parentRectTransform.InverseTransformPoint(RootCorners[2]);

        Rect parentRect = _parentRectTransform.rect;
        Vector2 offsetMin = rootMin - parentRect.min;
        Vector2 offsetMax = rootMax - parentRect.max;

        if (_selfRectTransform.anchorMin != Vector2.zero) _selfRectTransform.anchorMin = Vector2.zero;
        if (_selfRectTransform.anchorMax != Vector2.one) _selfRectTransform.anchorMax = Vector2.one;

        // 값이 바뀔 때만 넣어서 매 프레임 레이아웃이 다시 계산되지 않게 합니다.
        if ((_selfRectTransform.offsetMin - offsetMin).sqrMagnitude > 0.01f) _selfRectTransform.offsetMin = offsetMin;
        if ((_selfRectTransform.offsetMax - offsetMax).sqrMagnitude > 0.01f) _selfRectTransform.offsetMax = offsetMax;
    }
}
