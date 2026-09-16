using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 마우스 드래그 & 드롭 및 클릭 타겟팅 처리기.
/// 슬롯을 클릭하고 마우스를 끌어 씬의 발판에 놓으면 능력을 부여합니다.
/// IPointerDown / IPointerUp 기반으로 지연 없이 즉각 반응합니다.
/// </summary>
public class CardDragDropSlot : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IBeginDragHandler, IEndDragHandler
{
    [Header("[슬롯 참조]")]
    public int slotIndex;
    public UICardInventoryHUD hud;

    private PuzzleInteractableObject _currentHoveredTarget;
    private bool _isPointerHeld = false;
    private bool _hasDragged = false;
    private Vector2 _pointerDownPos;

    private void Update()
    {
        if (_isPointerHeld)
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 currentPos = mouse.position.ReadValue();

            // 약간이라도 마우스를 움직였으면 드래그로 판정
            if (!_hasDragged && Vector2.Distance(_pointerDownPos, currentPos) > 6.0f)
            {
                _hasDragged = true;
                if (hud != null)
                {
                    hud.OnBeginDragCard(slotIndex, currentPos);
                }
            }

            if (_hasDragged && hud != null)
            {
                hud.OnDragCard(slotIndex, currentPos);
                UpdateRaycastTarget(currentPos);
            }

            // 마우스 버튼을 놓았는데 OnPointerUp이 누락된 경우의 안전장치
            if (!mouse.leftButton.isPressed)
            {
                FinishDragOrClick(currentPos);
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (hud == null || !hud.CanUseSlot(slotIndex)) return;

        _isPointerHeld = true;
        _hasDragged = false;
        _pointerDownPos = eventData.position;
    }

    public void OnDrag(PointerEventData eventData)
    {
        // Update()에서 Mouse.current로 더 정밀하게 추적 처리
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // IBeginDragHandler 인터페이스 구현용
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        // IEndDragHandler 인터페이스 구현용
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_isPointerHeld) return;
        FinishDragOrClick(eventData.position);
    }

    private void FinishDragOrClick(Vector2 screenPos)
    {
        if (!_isPointerHeld) return;
        _isPointerHeld = false;

        if (_hasDragged)
        {
            // 드래그 앤 드롭 완료 판정
            bool success = false;
            PuzzleInteractableObject finalTarget = FindPuzzleObjectUnderScreenPoint(screenPos);

            if (finalTarget != null && hud != null)
            {
                CardData card = hud.GetCardData(slotIndex);
                if (card != null)
                {
                    if (finalTarget.HasTrait)
                    {
                        hud.ShowWarningNotice("이미 능력이 부여된 발판입니다!");
                    }
                    else if (finalTarget.ApplyCardTrait(card))
                    {
                        hud.ConsumeCardUse(slotIndex);
                        success = true;
                    }
                }
            }

            if (_currentHoveredTarget != null)
            {
                _currentHoveredTarget.OnCardHoverExit();
                _currentHoveredTarget = null;
            }

            if (hud != null)
            {
                hud.SetDragGhostHoverState(false);
                hud.OnEndDragCard(slotIndex, success);
            }
        }
        else
        {
            // 단순 클릭: 타겟팅 모드 토글
            if (hud != null)
            {
                hud.ToggleTargetingMode(slotIndex);
            }
        }

        _hasDragged = false;
    }

    private void UpdateRaycastTarget(Vector2 screenPos)
    {
        PuzzleInteractableObject hitTarget = FindPuzzleObjectUnderScreenPoint(screenPos);

        if (hitTarget != _currentHoveredTarget)
        {
            if (_currentHoveredTarget != null)
                _currentHoveredTarget.OnCardHoverExit();

            if (hitTarget != null && hud != null)
                hitTarget.OnCardHoverEnter(hud.GetCardData(slotIndex));

            _currentHoveredTarget = hitTarget;

            if (hud != null)
            {
                hud.SetDragGhostHoverState(hitTarget != null);
            }
        }
    }

    // 런타임 GC Allocation 방지용 정적 레이캐스트 버퍼
    private static readonly RaycastHit[] _raycastBuffer = new RaycastHit[16];

    /// <summary>
    /// 마우스 화면 좌표를 3D 공간으로 투사하여 가장 가까운 퍼즐 발판을 탐색합니다.
    /// 플레이어 캐릭터에 가려지더라도 관통하여 발판을 감지하며, 플레이어를 직접 조준한 경우 딛고 있는 발판을 자동 선택합니다.
    /// (Zero GC Allocation: RaycastNonAlloc & SphereCastNonAlloc 활용)
    /// </summary>
    public static PuzzleInteractableObject FindPuzzleObjectUnderScreenPoint(Vector2 screenPosition)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            if (HQuarterViewCamera.I != null)
                cam = HQuarterViewCamera.I.GetComponent<Camera>();
        }
        if (cam == null) return null;

        Ray ray = cam.ScreenPointToRay(screenPosition);

        // 1. RaycastNonAlloc으로 레이 선상의 모든 오브젝트 조사 (플레이어 피격체 관통)
        int hitCount = Physics.RaycastNonAlloc(ray, _raycastBuffer, 300f);
        PuzzleInteractableObject closestObj = null;
        float minDistance = float.MaxValue;
        HPlatformerPlayer hitPlayer = null;

        for (int i = 0; i < hitCount; i++)
        {
            var hit = _raycastBuffer[i];
            if (hit.collider == null) continue;

            var pObj = hit.collider.GetComponent<PuzzleInteractableObject>();
            if (pObj == null) pObj = hit.collider.GetComponentInParent<PuzzleInteractableObject>();

            if (pObj != null)
            {
                if (hit.distance < minDistance)
                {
                    minDistance = hit.distance;
                    closestObj = pObj;
                }
            }
            else if (hitPlayer == null)
            {
                hitPlayer = hit.collider.GetComponent<HPlatformerPlayer>();
                if (hitPlayer == null) hitPlayer = hit.collider.GetComponentInParent<HPlatformerPlayer>();
            }
        }

        if (closestObj != null) return closestObj;

        // 플레이어 캐릭터를 조준한 경우 플레이어가 딛고 서 있는 발판을 똑똑하게 감지
        if (hitPlayer != null)
        {
            var standingPlat = hitPlayer.GetCurrentStandingPlatform();
            if (standingPlat != null) return standingPlat;
        }

        // 2. 넉넉한 SphereCastNonAlloc (반경 1.0m) - 마우스가 약간 빗나가도 자석처럼 흡착
        int sphereHitCount = Physics.SphereCastNonAlloc(ray, 1.0f, _raycastBuffer, 300f);
        minDistance = float.MaxValue;

        for (int i = 0; i < sphereHitCount; i++)
        {
            var hit = _raycastBuffer[i];
            if (hit.collider == null) continue;

            var pObj = hit.collider.GetComponent<PuzzleInteractableObject>();
            if (pObj == null) pObj = hit.collider.GetComponentInParent<PuzzleInteractableObject>();

            if (pObj != null && hit.distance < minDistance)
            {
                minDistance = hit.distance;
                closestObj = pObj;
            }
        }

        return closestObj;
    }
}
