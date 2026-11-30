using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 카드 슬롯의 마우스 드래그 앤 드롭 및 3D 발판 타겟팅을 처리합니다.
/// </summary>
public class CardDragDropSlot : MonoBehaviour, 
    IPointerDownHandler, IPointerUpHandler, IDragHandler, 
    IBeginDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("[슬롯 참조]")]
    public int slotIndex;
    public UICardInventoryHUD hud;
    public static event Action<CardData, PuzzleInteractableObject> OnCardApplied;
    public static PuzzleInteractableObject CurrentHoveredTarget { get; private set; }

    private PuzzleInteractableObject _currentHoveredTarget;
    private bool _isPointerHeld = false;
    private int _activePointerId = -999;
    private bool _hasDragged = false;
    private Vector2 _pointerDownPos;
    private Vector2 _currentPointerPos;
    private int _lastProcessedDragFrame = -1;
    private int _lastRaycastFrame = -1;
    private Vector2 _lastRaycastPointerPos;
    private bool _hasRaycastedThisDrag = false;
    private bool _isTouchDrag = false;
    private Vector2 _lastValidHoverAimPos;

    private Vector2 GetEffectiveTargetScreenPos(Vector2 rawScreenPos)
    {
        if (!_isTouchDrag) return rawScreenPos;
        float offsetY = Mathf.Clamp(Screen.height * 0.085f, 65f, 130f);
        return new Vector2(rawScreenPos.x, Mathf.Min(rawScreenPos.y + offsetY, Screen.height - 20f));
    }

    private void Update()
    {
        if (!_isPointerHeld) return;

        if (TryGetActivePointerPosition(_activePointerId, out Vector2 currentPos))
        {
            ProcessPointerDrag(currentPos);
        }
        else
        {
            // 창 밖으로 마우스/터치가 나가서 OnPointerUp이 누락됐을 때의 안전장치
            FinishDragOrClick(_currentPointerPos);
        }
    }

    private static bool TryGetActivePointerPosition(int pointerId, out Vector2 pos)
    {
        // 1. 모바일/터치스크린 멀티터치 지원
        var ts = Touchscreen.current;
        if (ts != null)
        {
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (t.press.isPressed && t.touchId.ReadValue() == pointerId)
                {
                    pos = t.position.ReadValue();
                    return true;
                }
            }
            if (ts.primaryTouch.press.isPressed)
            {
                pos = ts.primaryTouch.position.ReadValue();
                return true;
            }
        }

        // 2. 마우스 좌클릭 지원
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
        {
            pos = mouse.position.ReadValue();
            return true;
        }

        // 3. 범용 Pointer 디바이스 폴백 (펜, 시뮬레이터 등)
        var pointer = Pointer.current;
        if (pointer != null && pointer.press.isPressed)
        {
            pos = pointer.position.ReadValue();
            return true;
        }

        pos = Vector2.zero;
        return false;
    }

    private void ProcessPointerDrag(Vector2 currentPos)
    {
        // Update()와 IDragHandler.OnDrag()가 같은 프레임에 중복 호출되므로 프레임당 1회로 병합
        if (_hasDragged && Time.frameCount == _lastProcessedDragFrame && (currentPos - _currentPointerPos).sqrMagnitude < 0.25f)
            return;

        _currentPointerPos = currentPos;
        Vector2 aimPos = GetEffectiveTargetScreenPos(currentPos);

        // 터치 떨림을 감안해 터치는 6px, 마우스는 2px 이상 움직이면 드래그 시작으로 판정
        float dragThreshold = _isTouchDrag ? 6.0f : 2.0f;
        if (!_hasDragged && Vector2.Distance(_pointerDownPos, currentPos) > dragThreshold)
        {
            _hasDragged = true;
            _hasRaycastedThisDrag = false;
            HSoundMng.PlayEffectIfExists(SoundClipNames.CardPick);
            hud?.OnBeginDragCard(slotIndex, aimPos);
        }

        if (_hasDragged && hud != null)
        {
            _lastProcessedDragFrame = Time.frameCount;
            hud.OnDragCard(slotIndex, aimPos);

            // 2px 이상 이동하거나 5프레임 이상 경과 시에만 3D Physics Raycast/SphereCast 실행 (정지 중 이동 블록 대응)
            if (!_hasRaycastedThisDrag ||
                (aimPos - _lastRaycastPointerPos).sqrMagnitude >= 4.0f ||
                Time.frameCount - _lastRaycastFrame >= 5)
            {
                _hasRaycastedThisDrag = true;
                _lastRaycastFrame = Time.frameCount;
                _lastRaycastPointerPos = aimPos;
                UpdateRaycastTarget(aimPos);
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        // 모바일 터치(pointerId >= 0) 또는 마우스 좌클릭 허용
        if (eventData.pointerId < 0 && eventData.button != PointerEventData.InputButton.Left) return;
        if (_isPointerHeld && _activePointerId != eventData.pointerId) return;
        if (hud == null || !hud.CanUseSlot(slotIndex)) return;
        if (!HStage1InteractiveTutorial.CanDragCardSlot(slotIndex, out string blockMsg))
        {
            HStage1InteractiveTutorial.ShowBlockedToast(blockMsg);
            HSoundMng.PlayEffect(SoundClipNames.CardDeny);
            return;
        }

        _isPointerHeld = true;
        _activePointerId = eventData.pointerId;
        _isTouchDrag = eventData.pointerId >= 0;
        _lastValidHoverAimPos = Vector2.zero;
        _hasDragged = false;
        _pointerDownPos = eventData.position;
        _currentPointerPos = eventData.position;

        hud?.OnCardHoverEnterVisual(slotIndex);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!_isPointerHeld || eventData.pointerId != _activePointerId) return;
        ProcessPointerDrag(eventData.position);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isPointerHeld || eventData.pointerId != _activePointerId) return;
        ProcessPointerDrag(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!_isPointerHeld || eventData.pointerId != _activePointerId) return;
        FinishDragOrClick(eventData.position);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!_isPointerHeld || eventData.pointerId != _activePointerId) return;
        FinishDragOrClick(eventData.position);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!_isPointerHeld)
            hud?.OnCardHoverEnterVisual(slotIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!_isPointerHeld)
            hud?.OnCardHoverExitVisual(slotIndex);
    }

    /// <summary>
    /// 마우스 또는 터치를 뗐을 때 드래그 완료 여부를 검사하고 발판에 카드를 적용합니다.
    /// </summary>
    private void FinishDragOrClick(Vector2 screenPos)
    {
        if (!_isPointerHeld) return;
        _isPointerHeld = false;
        _activePointerId = -999;

        // 드래그 없이 제자리에서 뗀 단순 클릭/터치는 호버만 해제하고 무시
        if (_hasDragged)
        {
            bool success = false;
            Vector2 aimPos = GetEffectiveTargetScreenPos(screenPos);
            CardData card = hud != null ? hud.GetCardData(slotIndex) : null;
            // 손가락/마우스를 놓은 위치의 3D 퍼즐 발판 탐색
            PuzzleInteractableObject finalTarget = FindPuzzleObjectUnderScreenPoint(aimPos, card, _isTouchDrag);

            // 손가락을 떼는 순간의 미세 떨림 보정: 유효 발판 위에서 살짝 벗어났다면 직전 유효 호버 대상을 유지
            if ((finalTarget == null || (card != null && (!finalTarget.CanAcceptCard(card) || !HStage1InteractiveTutorial.IsTargetAllowedByTutorial(finalTarget, card)))) &&
                _currentHoveredTarget != null && card != null && _currentHoveredTarget.CanAcceptCard(card) && HStage1InteractiveTutorial.IsTargetAllowedByTutorial(_currentHoveredTarget, card))
            {
                float maxDrift = _isTouchDrag ? 160f : 90f;
                if (Vector2.Distance(aimPos, _lastValidHoverAimPos) <= maxDrift)
                {
                    finalTarget = _currentHoveredTarget;
                }
            }

            if (finalTarget != null && hud != null)
            {
                if (card != null)
                {
                    if (!HStage1InteractiveTutorial.CanDropCardOnTarget(slotIndex, finalTarget, out string dropBlockMsg))
                    {
                        HStage1InteractiveTutorial.ShowBlockedToast(dropBlockMsg);
                    }
                    else
                    {
                        bool isMoving = finalTarget is HMovingBlock || finalTarget.name.IndexOf("moving", System.StringComparison.OrdinalIgnoreCase) >= 0;
                        bool isSinking = finalTarget is HSinkingBlock;
                        // 시작/끝/체크포인트/사다리 구역과 가라앉는·움직이는 블록 제외 (함정 발판에는 카드 설치 가능)
                        if (finalTarget.IsAbilityRestricted)
                        {
                            hud.ShowWarningNotice($"{finalTarget.RestrictionReason}에는 능력을 사용할 수 없습니다!");
                        }
                        else if (isSinking)
                        {
                            hud.ShowWarningNotice("움직이는 블록에는 능력을 사용할 수 없습니다!");
                        }
                        // 이미 능력이 있는 발판이면 경고 문구 표시
                        else if (finalTarget.HasTrait)
                        {
                            hud.ShowWarningNotice("이미 능력이 부여된 발판입니다!");
                        }
                        // 발판에 능력 부여 성공 시 카드 1회 소모
                        else if (finalTarget.ApplyCardTrait(card))
                        {
                            hud.ConsumeCardUse(slotIndex);
                            success = true;
                            HSoundMng.PlayEffect(SoundClipNames.CardPlace);
                            OnCardApplied?.Invoke(card, finalTarget);
                        }
                        else if (isMoving)
                        {
                            hud.ShowWarningNotice("움직이는 블록에는 감속 특성만 부여할 수 있습니다!");
                        }
                    }
                }
            }

            // 발판 머리 위 3D 화살표 호버 해제
            if (_currentHoveredTarget != null)
            {
                _currentHoveredTarget.OnCardHoverExit();
                if (CurrentHoveredTarget == _currentHoveredTarget)
                    CurrentHoveredTarget = null;
                _currentHoveredTarget = null;
            }

            if (!success)
            {
                if (finalTarget != null)
                {
                    HSoundMng.PlayEffect(SoundClipNames.CardDeny);
                }
                else
                {
                    HSoundMng.PlayEffectIfExists(SoundClipNames.CardRecall);
                }
            }
            // 카드의 반투명 고스트 해제 및 손패 복귀/슬롯 갱신
            if (hud != null)
            {
                hud.SetDragGhostHoverState(false);
                hud.OnEndDragCard(slotIndex, success);
            }
        }
        else
        {
            hud?.OnCardHoverExitVisual(slotIndex);
        }

        _hasDragged = false;
        _isTouchDrag = false;
    }

    /// <summary>
    /// 드래그 중 마우스 아래의 3D 발판을 실시간 추적하여 호버 및 금지 UI를 갱신합니다.
    /// </summary>
    private void UpdateRaycastTarget(Vector2 screenPos)
    {
        CardData card = hud != null ? hud.GetCardData(slotIndex) : null;
        // 현재 커서/터치 조준점 아래의 3D 퍼즐 발판 탐색
        PuzzleInteractableObject hitTarget = FindPuzzleObjectUnderScreenPoint(screenPos, card, _isTouchDrag);

        bool isMovingBlock = hitTarget != null && (hitTarget is HMovingBlock || hitTarget is HSinkingBlock || hitTarget.name.IndexOf("moving", System.StringComparison.OrdinalIgnoreCase) >= 0);
        bool tutorialAllowsDrop = hitTarget == null || HStage1InteractiveTutorial.CanDropCardOnTarget(slotIndex, hitTarget, out _);
        bool canAccept = hitTarget != null && hitTarget.CanAcceptCard(card) && tutorialAllowsDrop;
        if (hitTarget != null && canAccept)
            _lastValidHoverAimPos = screenPos;

        // 사다리/체크포인트 등 제한 구역 발판 및 움직이는/가라앉는 블록은 거부 피드백(빨간색/금지)을 표시하기 위해 타겟 유지
        // 단, 이미 능력이 발현 완료된 발판은 마우스 간섭을 줄이기 위해 배제 가능
        if (hitTarget != null && !canAccept && !isMovingBlock && !hitTarget.IsAbilityRestricted && tutorialAllowsDrop)
        {
            hitTarget = null;
        }

        // 타겟팅 대상이 변경되었을 때만 갱신 (중복 연산 방지)
        if (hitTarget != _currentHoveredTarget)
        {
            // 이전에 가리키던 발판 호버 해제
            if (_currentHoveredTarget != null)
                _currentHoveredTarget.OnCardHoverExit();

            // 새로 가리킨 발판 호버 진입 (발판 머리 위 3D 화살표 표시)
            if (hitTarget != null && hud != null)
                hitTarget.OnCardHoverEnter(card);

            _currentHoveredTarget = hitTarget;
            CurrentHoveredTarget = hitTarget;

            if (hud != null)
            {
                // 발판 위로 올라오면 카드를 반투명(고스트)하게 만들어 발판 시야 확보
                hud.SetDragGhostHoverState(hitTarget != null);

                // 배치 불가능한 발판(움직이는/가라앉는 블럭, 제한 구역, 튜토리얼 비대상) 위에서 카드 금지 표시(X)
                bool isForbidden = hitTarget != null && !canAccept;
                hud.SetForbiddenIndicator(slotIndex, isForbidden);
            }
        }
    }

    private void OnDisable()
    {
        if (_currentHoveredTarget != null)
        {
            _currentHoveredTarget.OnCardHoverExit();
            if (CurrentHoveredTarget == _currentHoveredTarget)
                CurrentHoveredTarget = null;
            _currentHoveredTarget = null;
        }
        _isPointerHeld = false;
        _hasDragged = false;
    }

    // GC 방지용 고정 레이캐스트 버퍼
    private static readonly RaycastHit[] _raycastBuffer = new RaycastHit[16];

    /// <summary>충돌체에서 카드 대상 발판을 찾습니다. 기둥 몸통·톱날·가시 함정을 가리켜도 연동 발판이 대상이 됩니다.</summary>
    public static PuzzleInteractableObject ResolvePuzzleObject(Collider col)
    {
        if (col == null) return null;

        var pObj = col.GetComponent<PuzzleInteractableObject>();
        if (pObj == null) pObj = col.GetComponentInParent<PuzzleInteractableObject>();
        if (pObj != null) return pObj;

        var saw = col.GetComponent<HDungeonSawbladeTrap>() ?? col.GetComponentInParent<HDungeonSawbladeTrap>();
        if (saw != null && saw.RidePlatform != null) return saw.RidePlatform;

        var spike = col.GetComponent<HSpikeHazard>() ?? col.GetComponentInParent<HSpikeHazard>();
        if (spike != null && spike.RidePlatform != null) return spike.RidePlatform;

        var pillar = col.GetComponent<HPillar>();
        return pillar != null ? pillar.AbilityPad : null;
    }

    /// <summary>
    /// 마우스/터치 화면 좌표를 3D 공간으로 투사하여 가장 가까운 퍼즐 발판을 탐색합니다.
    /// </summary>
    public static PuzzleInteractableObject FindPuzzleObjectUnderScreenPoint(Vector2 screenPosition, CardData card = null, bool isTouch = false)
    {
        // 메인 카메라 참조 (쿼터뷰 카메라 싱글톤으로 안전 폴백)
        Camera cam = Camera.main;
        if (cam == null && HQuarterViewCamera.I != null)
            cam = HQuarterViewCamera.I.GetComponent<Camera>();

        if (cam == null) return null;

        // 마우스/터치 2D 좌표를 3D 광선(Ray)으로 변환
        Ray ray = cam.ScreenPointToRay(screenPosition);

        // 1. 레이 선상의 오브젝트 검사 (플레이어 몸체 및 보이지 않는 트리거 관통)
        int hitCount = Physics.RaycastNonAlloc(ray, _raycastBuffer, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        PuzzleInteractableObject closestObj = null;
        float minDistance = float.MaxValue;
        HPlatformerPlayer hitPlayer = null;

        for (int i = 0; i < hitCount; i++)
        {
            var hit = _raycastBuffer[i];
            if (hit.collider == null) continue;

            // 충돌체 본체 또는 부모에서 발판 컴포넌트 탐색
            var pObj = ResolvePuzzleObject(hit.collider);

            if (pObj != null)
            {
                // 가장 가까운 발판 갱신
                if (hit.distance < minDistance)
                {
                    minDistance = hit.distance;
                    closestObj = pObj;
                }
            }
            // 발판이 아닌 플레이어 캐릭터가 맞은 경우 임시 저장 (뒤쪽 발판 탐색 유지)
            else if (hitPlayer == null)
            {
                hitPlayer = hit.collider.GetComponent<HPlatformerPlayer>();
                if (hitPlayer == null) hitPlayer = hit.collider.GetComponentInParent<HPlatformerPlayer>();
            }
        }

        // 직선 상에서 발판을 찾았으면 즉시 반환
        if (closestObj != null) return closestObj;

        // 2. 플레이어 캐릭터를 조준한 경우 딛고 서 있는 발판 자동 선택
        if (hitPlayer != null)
        {
            var standingPlat = hitPlayer.GetCurrentStandingPlatform();
            if (standingPlat != null) return standingPlat;
        }

        // 3. 넓은 자석 SphereCast로 모바일 터치(2.5m)/PC 마우스(2.2m) 빗나간 조준 보정 (사용 가능한 발판 우선)
        float magnetRadius = isTouch ? 2.5f : 2.2f;
        int sphereHitCount = Physics.SphereCastNonAlloc(ray, magnetRadius, _raycastBuffer, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        PuzzleInteractableObject bestAcceptable = null;
        float bestAcceptableScore = float.MaxValue;
        PuzzleInteractableObject bestFallback = null;
        float bestFallbackScore = float.MaxValue;

        for (int i = 0; i < sphereHitCount; i++)
        {
            var hit = _raycastBuffer[i];
            if (hit.collider == null) continue;

            var pObj = ResolvePuzzleObject(hit.collider);
            if (pObj == null) continue;

            Vector3 toHit = hit.collider.bounds.center - ray.origin;
            float score = Vector3.Cross(ray.direction, toHit).sqrMagnitude + hit.distance * 0.01f;

            if (card != null && pObj.CanAcceptCard(card) && HStage1InteractiveTutorial.IsTargetAllowedByTutorial(pObj, card))
            {
                if (score < bestAcceptableScore)
                {
                    bestAcceptableScore = score;
                    bestAcceptable = pObj;
                }
            }
            else if (score < bestFallbackScore)
            {
                bestFallbackScore = score;
                bestFallback = pObj;
            }
        }

        return bestAcceptable ?? bestFallback;
    }
}
