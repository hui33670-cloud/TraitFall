# 퍼즐형 점프맵 & 카드 오브젝트 부여 시스템 코드 설명서

이 문서는 **"시작 시 카드 패를 고르고, 오브젝트에 카드를 끌어다 놓아 능력을 부여하여 점프맵을 클리어하는 퍼즐 시스템"**의 아키텍처와 소스 코드를 설명하기 위한 발표 및 코드 리뷰용 가이드입니다.

---

## 📁 1. 파일 구성 한눈에 보기

모든 핵심 코드는 **`Assets/0_Common/1_LocalBundles/Scripts/JumpMapCardSystem/`** 단일 폴더에 모여 있어 발표 및 코드 검토 시 한눈에 찾아볼 수 있습니다:

```
JumpMapCardSystem/
├── CardData.cs                  # [카드 데이터] 퍼즐 특성(Trait) 열거형 및 기본 5종 카드 풀
├── PuzzleInteractableObject.cs  # [퍼즐 블록] 카드를 부여받아 점프/이동/확장/부유하는 오브젝트
├── CardDragDropSlot.cs          # [드래그&드롭] UI 카드 슬롯을 마우스로 집어 월드 블록에 드롭
├── UICardInventoryHUD.cs        # [인게임 HUD] 3개 카드 슬롯, 드래그 고스트, 단축키(1,2,3) 타겟팅
├── PuzzleCourseSetup.cs         # [퍼즐 코스 관리] 점프맵 상에 퍼즐 블록들을 자동 배치 및 구성
├── UIPopupCardDraft.cs          # [드래프트 팝업] 시작 시 5장 중 3장을 고르는 다중 선택 UI
├── HPlatformerPlayer.cs         # [플레이어] 쿼터뷰 점프맵 컨트롤러 (무빙발판 탑승, 바운스 도약, 리스폰)
├── HQuarterViewCamera.cs        # [카메라] 45도 대각선 쿼터뷰 카메라 및 화면 기준 이동 방향 계산
├── HJumpMapGoal.cs              # [골인 판정] 점프맵 최종 목적지 도달 및 스테이지 클리어
├── HTempPlatform.cs             # [보조 기믹] 임시 발판 컴포넌트
└── README_CodeExplanation.md    # (본 문서: 발표 및 코드 설명서)
```

---

## 🔄 2. 전체 시스템 동작 흐름도 (Life Cycle)

```mermaid
sequenceDiagram
    autonumber
    actor User as 플레이어
    participant GS as GameScene
    participant Draft as UIPopupCardDraft (팝업)
    participant HUD as UICardInventoryHUD (인게임)
    participant Block as PuzzleInteractableObject (블록)
    participant Player as HPlatformerPlayer (캐릭터)
    participant Goal as HJumpMapGoal (골)

    Note over GS: 1. 씬 시작 시
    GS->>Draft: StartCardDraft() (후보 5장 제시)
    User->>Draft: 카드 3장 클릭 선택 후 '선택 완료'
    Draft-->>GS: OnDraftFinished(선택된 3장 카드 전달)
    GS->>HUD: SetupCards(3장 카드 슬롯에 장착)
    GS->>Player: 게임 시작 플래그 활성화

    Note over User,Block: 2. 퍼즐 풀이: 카드 드래그 & 드롭
    User->>HUD: 마우스로 카드 슬롯 클릭 & 드래그 (또는 1, 2, 3 누름)
    HUD->>Block: 마우스 레이캐스트 감지 -> OnCardHoverEnter() (노란색 하이라이트)
    User->>Block: 원하는 블록 위에서 마우스 드롭 (또는 좌클릭)
    Block->>Block: ApplyCardTrait(카드) -> 점프/이동/확장/부유 능력 발동!
    HUD->>HUD: 슬롯 사용 횟수 차감 및 쿨다운 표시

    Note over User,Player: 3. 점프맵 돌파
    User->>Player: W/A/S/D 이동 & Space 점프
    Player->>Block: 활성화된 블록 밟기 (무빙발판 탑승 or 슈퍼 바운스 도약)
    Player->>Goal: 최종 골인 지점 도달
    Goal->>GS: OnStageClear()
    GS->>User: "점프맵 클리어!" 결과 팝업 표시
```

---

## 📄 3. 스크립트별 핵심 역할 및 발표 포인트

### 1) `CardData.cs` (카드 및 퍼즐 특성 정의)
- **발표 요약**: *"게임 내에 등장하는 모든 카드의 속성과 퍼즐 특성을 정의한 데이터 클래스입니다."*
- **핵심 열거형 (`E_CardEffect`) 8종 특성**:
  - `Jump`: 블록이 위아래로 점프하며, 밟았을 때 위로 강하게 튕겨줌.
  - `Move`: 블록이 A와 B 지점을 왕복 순찰하는 무빙 플랫폼이 됨.
  - `Scale`: 블록의 크기가 2.5~3배로 커져 넓은 다리를 만듦.
  - `Float`: 블록이 공중으로 서서히 떠오르는 엘리베이터가 됨.
  - `Rotate`: 블록이 360도 회전하는 풍차 다리가 되어 타이밍 도약 제공.
  - `Conveyor`: 블록에 올라서면 앞으로 강력한 추진력(부스터)을 주어 먼 거리를 도약.
  - `Teleport`: 밟는 순간 전방 목표 발판으로 플레이어를 즉시 공간이동.
  - `SuperBounce`: 밟는 순간 초강력 로켓 점프로 높은 절벽을 뛰어넘음.
- **인스펙터 확장성**: `CardData.GetDefaultCardPool()`로 8종 카드를 제공하며, Unity 인스펙터의 `GameScene`에서 기획자가 코딩 없이 카드의 이름, 쿨다운, 사용 횟수를 수정할 수 있습니다.

---

### 2) `PuzzleInteractableObject.cs` (능력을 부여받는 퍼즐 오브젝트)
- **발표 요약**: *"맵 곳곳에 배치되어, 플레이어가 카드를 끌어다 놓으면 해당 특성(Trait)을 발현하는 핵심 퍼즐 블록 컴포넌트입니다."*
- **주요 기능**:
  1. **마우스 호버 피드백 (`OnCardHoverEnter`, `OnCardHoverExit`)**:
     - 카드를 드래그하여 마우스 커서가 블록 위로 올라오면 밝은 노란색으로 하이라이트 발광.
  2. **8대 특성 발현 (`ApplyCardTrait(CardData card)`)**:
     - `Move`: 왕복 무빙 플랫폼
     - `Jump`: 쿵쿵 뛰며 플레이어 도약
     - `Scale`: 크기 2.5배 확장 다리
     - `Float`: 엘리베이터 상승
     - `Rotate`: 360도 회전 다리 & 탑승자 회전 동기화
     - `Conveyor`: 전방 가속 추진 부스터
     - `Teleport`: 앞쪽 발판으로 순간이동
     - `SuperBounce`: 초고도 로켓 점프
  3. **탑승자 연동 (`CarryRidingPlayer`, `CarryRotatingPlayer`, `CarryConveyorPlayer`)**:
     - `Physics.OverlapBox`로 블록 위에 올라탄 플레이어를 감지하고, 블록의 위치 변화량, 회전 각도, 추진력을 전달하여 완벽하게 동기화합니다.

---

### 3) `CardDragDropSlot.cs` & `UICardInventoryHUD.cs` (드래그 & 드롭 UI)
- **발표 요약**: *"UI와 3D 월드를 유기적으로 연결하는 드래그 & 드롭 시스템입니다."*
- **이중 조작 체계 (최고의 조작 편의성)**:
  1. **마우스 드래그 & 드롭**:
     - 슬롯을 클릭한 채로 마우스를 끌면 `OnBeginDrag` $\rightarrow$ `OnDrag`가 실행되며 화면에 반투명 카드 프리뷰(Ghost Icon)가 커서를 따라다님.
     - 마우스 포인터의 스크린 좌표에서 `Camera.main.ScreenPointToRay`를 발사하여 3D 월드의 `PuzzleInteractableObject`를 실시간 감지.
     - 블록 위에서 마우스를 놓으면(`OnEndDrag`) 카드가 부여되고 슬롯 횟수 차감.
  2. **키보드 단축키(1, 2, 3) 타겟팅 모드**:
     - 드래그가 번거로운 사용자를 위해 키보드 1, 2, 3 또는 슬롯을 클릭하면 "타겟팅 모드"로 진입.
     - 원하는 블록을 마우스 좌클릭만 해도 즉시 능력이 부여됨 (취소는 우클릭 or ESC).

---

### 4) `PuzzleCourseSetup.cs` (퍼즐 코스 자동 생성 관리자)
- **발표 요약**: *"플레이어 혼자 힘으로는 절대 건널 수 없는 4가지 퍼즐 구간을 적재적소에 생성하여 퍼즐 플레이를 유도합니다."*
- **4대 퍼즐 구간**:
  1. **구간 1 (좁은 틈)**: 좁은 기둥 블록 $\rightarrow$ **[확장]** 카드를 부여하면 넓은 다리가 됨.
  2. **구간 2 (먼 낭떠러지)**: 정지된 블록 $\rightarrow$ **[이동]** 카드를 부여하면 왕복 무빙 발판이 됨.
  3. **구간 3 (높은 절벽 7.5m)**: 바닥 블록 $\rightarrow$ **[점프]** 또는 **[슈퍼 바운스]** 카드를 부여하면 15m 위로 솟구치는 슈퍼 바운스 패드가 됨.
  4. **구간 4 (골 앞 공백)**: 허공의 블록 $\rightarrow$ **[부유]** 카드를 부여하면 위로 3.5m 떠올라 골인 발판으로 연결.

---

### 5) `HPlatformerPlayer.cs` (점프맵 전용 캐릭터 컨트롤러)
- **발표 요약**: *"쿼터뷰 시점에 특화된 이동 및 점프 물리, 그리고 무한 사망을 방지하는 스마트 안전 체크포인트 리스폰 시스템을 처리합니다."*
- **핵심 로직**:
  - `CharacterController.Move()` 기반의 깔끔한 이동.
  - `coyoteTime` (낙하 후 0.15초 내 점프 허용) 및 `jumpBufferTime` (착지 전 0.12초 내 선입력 반영)으로 조작감 극대화.
  - `LaunchUpward(float force)`: 점프 블록이나 바운스 패드를 밟았을 때 강력한 상공 도약력 부여.
  - `ApplyExternalMotion(Vector3 deltaMove)`: 무빙 발판이나 엘리베이터에 탑승했을 때 발판과 동기화되어 함께 이동.
  - **무한 사망 방지 스마트 리스폰 (`Respawn()`)**:
    - 무빙 블록(`Move`, `Float`, `Rotate`)은 이동 중에 허공으로 사라질 수 있으므로, 해당 블록에서 낙하 시 **절대 허공에 스폰하지 않고 직전의 안전한 고정 체크포인트 발판의 상단 중심(`GetSafeStandingPosition`)으로 복귀**시킵니다.
    - 리스폰 직후 관성(`_velocity = Vector3.zero`)을 완벽히 초기화하고 0.4초간 안전 착지 보정을 부여하여 영구적인 무한 낙하 루프를 100% 원천 차단합니다.

---

### 6) `UIPopupCardDraft.cs` (카드 5장 중 3장 선택 드래프트 & 자유 맵 둘러보기)
- **발표 요약**: *"게임 시작 시 5장의 후보 카드 중 3장을 고르는 다중 선택 팝업이자, 전략적인 맵 분석을 위한 3D 자유 맵 둘러보기 모드를 지원합니다."*
- **핵심 로직**:
  - 1장 고르고 바로 닫히는 단일 선택 방식이 아니라, 3장을 토글 선택한 후 하단의 '선택 완료' 버튼을 눌러야 확정되는 UX.
  - **자유 맵 둘러보기 (`[ 🔍 맵 둘러보기 (V) ]`)**:
    - 카드 패를 선택하기 전 맵의 구조와 난코스를 미리 둘러볼 수 있는 자유 관전 기능.
    - 팝업 내 버튼 클릭 또는 `V` 키로 진입 시 카드 패널이 일시 숨겨지고 상단 가이드 HUD와 함께 쿼터뷰 카메라가 자유 비행 모드로 전환.
    - `W, A, S, D`로 수평 이동, `Q, E`로 고도 조절, `Shift` 가속, 우클릭 드래그로 회전, 마우스 휠로 줌인/줌아웃.
    - `ESC`, `Space`, `V` 키 또는 상단 '✕ 카드 선택 복귀' 버튼 클릭 시 즉시 카드 패널로 복귀하며, **기존에 선택해둔 카드 상태는 100% 안전하게 유지**.

---

### 7) `HQuarterViewCamera.cs` (쿼터뷰 추적 & 자유 맵 둘러보기 카메라)
- **발표 요약**: *"플레이어를 45도 대각선 시점에서 추적하고 수평 이동 벡터를 계산해주며, 맵 둘러보기 시 자유 비행 카메라로 전환됩니다."*
- **핵심 기능**:
  - `SmoothDamp`를 통한 부드러운 플레이어 추적.
  - `Time.unscaledDeltaTime` 기반 동작으로 일시정지 상태에서도 부드러운 맵 탐색 보장.
  - `EnterFreeMapViewMode()` / `ExitFreeMapViewMode()`를 통해 쿼터뷰 추적과 자유 관전 모드를 매끄럽게 스위칭.

---

### 8) `GameScene.cs` & `UICardInventoryHUD.cs` (인게임 원클릭 다시 도전 & 카드 재선택)
- **발표 요약**: *"플레이 중 언제든 즉시 스테이지를 처음부터 다시 시작할 수 있는 초고속 리트라이 시스템입니다."*
- **핵심 기능**:
  - **인게임 우상단 버튼 그룹 & `R` 키 단축키**:
    - `[ 🔄 다시 도전 (R) ]`: 번거로운 씬 리로드 없이 0.1초 만에 플레이어를 시작 위치로 리스폰하고, 모든 발판의 능력을 초기화(`RemoveTrait()`)하며, 보유 카드 3장의 사용 횟수와 쿨다운을 완벽히 복구(`ResetAllCardUses()`).
    - `[ 🃏 카드 다시 뽑기 ]`: 맵을 초기화하고 카드 3장을 새롭게 뽑는 드래프트 팝업을 다시 오픈.
  - `RestartStage(bool keepCards)` 메서드를 통해 단일 창구에서 일관되게 씬 상태 초기화.

### 7) `PuzzlePlatformTool.cs` (점프맵 발판 배치 & 커스터마이징 툴)
- **발표 요약**: *"레벨 디자이너가 원하는 형태와 크기의 발판을 씬에 자유자재로 배치할 수 있도록 제작한 전용 Unity 에디터 도구입니다."*
- **접근 경로**: 유니티 상단 메뉴 `Tools > 점프맵 발판 배치 툴 (JumpMap Platform Tool)`
- **주요 기능**:
  - **6종 프리팹 팔레트**: 기본 발판, 징검다리, 외나무다리, 착지 광장, 석탑 기둥, 공중 부유섬 원클릭 선택.
  - **자유로운 크기(Scale) 조절**: X(너비), Y(높이/두께), Z(길이) 슬라이더 및 프리셋 지원.
  - **씬 뷰 클릭 배치 (Click to Place)**: Shift + 좌클릭으로 마우스가 닿는 3D 지점에 즉시 스냅 배치.
  - **연속 복제 (Extrude)**: 선택한 발판을 기준으로 전방(+X, +Z)이나 계단(+Y) 방향으로 연속 생성.
  - **자동 그룹화**: 배치된 발판을 `[CustomPuzzlePlatforms]` 하위로 정리하여 씬 하이어라키 무결성 유지.

---

### 8) `PuzzleInteractableObjectEditor.cs` (발판 전용 커스텀 인스펙터)
- **발표 요약**: *"씬에 배치된 발판을 클릭했을 때 인스펙터에서 즉시 크기를 바꾸고, 이동 경로/부유 높이를 씬 뷰 기즈모로 시각화해 주는 에디터 확장입니다."*
- **주요 기능**:
  - 인스펙터 상단에 발판 크기 조절 슬라이더 및 프리셋 버튼 탑재.
  - 씬 뷰에서 이동 경로 점선, 부유 높이 기둥, 컨베이어 화살표 기즈모 표시.

---

## 💡 4. 발표 시 예상 질문 및 답변 (Q&A 대비)

**Q1. 플레이어가 직접 스킬을 쓰지 않고 오브젝트에 카드를 부여하도록 설계한 이유는 무엇인가요?**
> **A1**: 단순한 피지컬 점프맵에 머무르지 않고, 플레이어가 지형지물을 관찰하고 어떤 블록에 어떤 특성(이동, 점프, 확장, 부유)을 부여해야 길이 열리는지 고민하는 **전략적 퍼즐 요소(Puzzle Platformer)**를 결합하여 게임의 재미와 깊이를 극대화하기 위함입니다.

**Q2. UI 드래그 앤 드롭으로 3D 월드의 오브젝트를 어떻게 감지하나요?**
> **A2**: `Unity EventSystems`의 `IDragHandler`에서 제공하는 마우스 스크린 좌표를 `Camera.main.ScreenPointToRay`로 변환하여 3D 씬으로 레이캐스트(Raycast)를 발사합니다. 레이가 `PuzzleInteractableObject` 컴포넌트가 붙은 블록과 충돌하면 하이라이트 효과를 주고, 마우스를 뗐을 때 해당 블록의 `ApplyCardTrait`를 실행합니다.

**Q3. 무빙 플랫폼 위에 탔을 때 플레이어가 미끄러지지 않고 같이 움직이는 원리는 무엇인가요?**
> **A3**: `CharacterController`는 기본적으로 물리 리지드바디가 아니어서 부모 트랜스폼의 변화를 자동으로 따르지 않는 문제가 있습니다. 이를 해결하기 위해 `PuzzleInteractableObject`에서 `Physics.OverlapBox`로 블록 위에 서 있는 플레이어를 감지하고, 블록의 프레임당 위치 변화량(`deltaMove`)을 플레이어의 `ApplyExternalMotion(deltaMove)`으로 전달하여 완벽하게 함께 이동하도록 구현했습니다.

**Q4. 인스펙터에서 폰트나 텍스트를 어떻게 변경할 수 있나요?**
> **A4**: `GameScene` 및 `UICardInventoryHUD`, `UIPopupCardDraft` 인스펙터에 `TMP_FontAsset fontAsset` 필드와 각종 문자열(`draftTitle`, `guideDefaultText` 등)이 Public으로 노출되어 있어, 유니티 에디터 인스펙터에서 원하는 폰트 에셋을 드래그하여 넣거나 문구를 한글로 자유롭게 수정할 수 있습니다.
