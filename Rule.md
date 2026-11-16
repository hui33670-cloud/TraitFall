# Rule.md

이 프로젝트에서 작업할 때 항상 지켜야 하는 규칙입니다. 작업을 시작하기 전에 먼저 읽습니다.
처음에는 `.claude-rules/SETUP.md`로 만들어졌고, 지금부터는 프로젝트에 맞게 자유롭게 고쳐 씁니다.
켜 둔 규칙 목록은 진입 파일(`CLAUDE.md` 또는 `AGENTS.md`)의 가져오기 줄에 있습니다.

## 프로젝트 정보

| 항목 | 값 |
|------|-----|
| 프로젝트 이름 | `2026_TraitFall_Leegangmin` (`TraitFall`) |
| Unity 버전 | `6000.3.17f1` |
| 타겟 플랫폼 | PC + 모바일 |
| 답변 언어 | 한국어 |
| 지원 언어 | 한국어(`ko-KR`, 기본) / 영어(`en`) / 일본어(`ja`) / 중국어 간체(`zh-Hans`) |
| 외부 서비스 | ElevenLabs, PixelLab, Aseprite MCP, PlayFab |
| 생성 비용 정책 | 매번 확인 — 생성 전에 사용자에게 허락을 구한다 |
| 핵심 패키지 | URP `17.4.0`, Input System `1.19.0`, Localization `1.5.12` (+ Addressables `2.9.1`), TextMeshPro(`com.unity.ugui 2.0.0`에 통합), Cinemachine `2.10.7`, SQLite-net `1.3.2` |
| 바이너리 에셋 관리 | Git LFS 권장 (텍스처/오디오/비디오/3D 모델/폰트/dll 등) |

## 이 프로젝트만의 규칙

### 1. 코딩 스타일 네이밍 규칙

`Assets/CODING_STYLE.md`의 네이밍 규칙을 신규 코드에 항상 적용합니다.

| 대상 | 규칙 | 예시 |
|------|------|------|
| public 변수·필드 | camelCase | `followSpeed`, `targetTransform` |
| private / `[SerializeField] private` | `_` + camelCase | `_damage`, `_isTouching`, `_moveVector` |
| 클래스·메서드·프로퍼티 | PascalCase | `PlayerMove()`, `HGameInstance` |
| 열거형 타입 | `E_` + PascalCase | `E_CONTROL` |
| 상수 | PascalCase | `MaxHealth` |
| bool | `is` / `has` / `can` 접두사 | `isGameStarted`, `hasTarget`, `canMove` |
| Unity 컴포넌트 참조 | 의미 + 타입명 | `targetTransform`, `backRect`, `playerRigidbody` |
| 지역 변수 | camelCase | `damage`, `elapsed` |

- 타입 접두사(`n`, `f`, `b`, `m_`) 및 헝가리안 표기법은 신규 코드에서 **금지**합니다.
- 더 자세한 예시/치트시트는 `Assets/CODING_STYLE.md`를 확인합니다.

### 2. 사전 확인 필요 항목 — 프레임워크 / 아키텍처

아래 항목들은 **임의로 적용하거나 변경하지 않습니다.** 특정 기능을 구현할 때 이 구조를 쓸지 말지는 그때그때 먼저 사용자에게 확인합니다 (`.claude-rules/core.md` 규칙 2 참고).

- `KGSHLib.dll` 프레임워크 (`Singleton<T>`, `SingleState`/`MultState` 상태 머신, `StateRoot` 등)
- 씬 흐름 (`1_LogoScene → 2_LoginScene → 3_LobbyScene → 4_GameScene`)
- `TableMng` 데이터 테이블 시스템 (JSON + 암호화 바이너리 + Addressable) — 상세: `Assets/TABLE_SYSTEM.md`
- `HSoundMng`(사운드), `HLocalDBMng`(SQLite 로컬 저장), `TextLocalizer`(로컬라이제이션) 등 매니저들

커밋 메시지 및 ChangeLog에는 `[ADD]` / `[CHG]`(`[MOD]`) / `[FIX]` / `[DEL]` / `[REFACTOR]` / `[DOCS]` / `[CHORE]` 같은 대괄호 접두사를 사용합니다.
