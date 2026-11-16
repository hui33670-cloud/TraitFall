# SETUP — 첫 실행 설정 절차 (AI가 읽고 따르는 문서)

규칙 템플릿을 방금 설치한 사용자를 도와, 그 프로젝트에 맞는 `Rule.md`와 관련 설정 파일을 만든다.
Claude Code와 Antigravity를 지원한다. 도구마다 다른 것은 **진입 파일, 가져오기 문법, MCP 설정 위치** 세 가지뿐이고, 규칙 내용(`Rule.md`, `.claude-rules/`)은 같다.

## 진행 원칙

- **사용자가 쓰는 언어로** 묻고 답한다. 이 문서는 한국어지만 사용자는 다른 언어를 쓸 수 있다.
- 프로젝트에서 읽어서 알 수 있는 것은 묻지 않는다. 한 번 답한 것은 다시 묻지 않는다.
- 질문 도구가 있으면 쓴다(질문당 선택지는 4개까지 → 넘으면 질문을 나눈다). 없으면 번호 목록으로 묻는다.
- 비밀 값(API 키 등)은 묻지도, 받지도, 출력하지도 않는다. 키는 사용자가 직접 채운다.
- 이미 있는 파일을 덮어쓰지 않는다. 겹치면 어떻게 할지 묻는다.
- 설정이 끝날 때까지 사용자의 원래 요청은 보류하고, 끝나면 원래 요청으로 돌아간다.

## 0. 확인

- `.claude-rules/core.md`가 있는지 본다. 없으면 설치가 덜 된 것이니 중단하고 README의 설치 단계를 안내한다.
- 프로젝트 루트에 `Rule.md`가 이미 있으면 덮어쓰지 말고 묻는다: "기존 `Rule.md` 아래에 이어 붙일까요, `Rule.generated.md`로 따로 만들까요?" 이후 단계의 `Rule.md`는 사용자가 고른 파일 이름으로 읽는다.
- 진입 파일 `CLAUDE.md`, `AGENTS.md` 중 무엇이 있는지 적어 둔다(2단계에서 도구 질문의 권장 표시에 쓴다).

## 1. 프로젝트 읽기 (질문 없이)

| 알아낼 것 | 어디서 |
|-----------|--------|
| Unity 프로젝트인지 · 버전 | `ProjectSettings/ProjectVersion.txt` (없으면 Unity 프로젝트가 아님) |
| 설치된 패키지 | `Packages/manifest.json`의 `com.unity.inputsystem`, `com.unity.localization`, `com.unity.addressables`, `com.unity.render-pipelines.universal` |
| 비밀 파일 상태 | `.gitignore`에 `.env`가 있는지, `git ls-files .env`의 결과 |

- Unity 프로젝트가 아니면 사용자에게 알리고, Unity 전용 규칙(`input-system`, `localization`)은 제안하지 않는다.
- `git ls-files .env`가 `.env`를 돌려주면(이미 git이 추적 중) **5단계 보고 맨 앞에 경고**한다: 키가 저장소 기록에 이미 들어갔을 수 있으니, 키 재발급과 기록 제거는 사용자가 결정해야 한다. AI가 임의로 기록을 고치거나 지우지 않는다.

## 2. 질문 1 — 기본 설정

| 질문 | 선택지 | 쓰임 |
|------|--------|------|
| 쓰는 AI 도구 | Claude Code / Antigravity / 둘 다 | 진입 파일과 MCP 설정 위치 (4단계) |
| 답변 언어 | 한국어 / English / 日本語 / 기타(직접 입력) | `Rule.md` 프로젝트 정보 |
| 타겟 플랫폼 | PC / 모바일 / PC + 모바일 | 프로젝트 정보 (최적화 규칙이 기준으로 씀) |
| 켤 규칙 (여러 개) | 아래 표 | 진입 파일의 가져오기 줄 |

- **쓰는 AI 도구**: 지금 이 설정을 돌리고 있는 도구를 `(권장)`으로 표시한다. 진입 파일이 하나만 있으면 그에 맞는 도구를 권장으로 한다(`CLAUDE.md` → Claude Code, `AGENTS.md` → Antigravity). 목록에 없는 도구를 쓴다고 하면, 그 도구가 어떤 파일과 가져오기 문법을 쓰는지 사용자에게 묻는다. 추측하지 않는다.

켤 규칙:

| 규칙 | 파일 (`.claude-rules/` 아래) | 한 줄 설명 | 기본 |
|------|------------------------------|------------|------|
| ChangeLog | `rules/changelog.md` | 변경할 때마다 날짜별 파일에 기록 | 권장 |
| 게으른 시니어 | `rules/lazy-senior.md` | 새로 짜기 전에 이미 있는 것부터 확인, 요청 안 한 기능은 안 만듦 | 권장 |
| 최적화 | `rules/optimization.md` | 풀링·GC·드로우콜 등 기본기를 처음부터 | |
| UI 승인 우선 | `rules/ui-approval-first.md` | UI는 설계를 승인받기 전에 직접 만들지 않음 | |
| 재미·리텐션 조언 | `rules/fun-retention-advice.md` | 기능 제안마다 게임 디자인 이론으로 먼저 조언 | |
| 새 Input System | `rules/input-system.md` | 레거시 Input 금지 (Unity 전용) | 패키지가 설치돼 있으면 권장 |
| 로컬라이제이션 | `rules/localization.md` | 문자열 하드코딩 금지, String Table 사용 (Unity 전용) | 패키지가 설치돼 있으면 권장 |

- "권장" 표시가 있는 것은 선택지에 `(권장)`을 붙여 보여 준다.
- **로컬라이제이션**을 골랐으면 이어서 묻는다: 지원 언어 목록(기본 언어 포함). 중국어면 간체/번체.

## 3. 질문 2 — 외부 서비스

"쓰고 있거나 쓸 외부 서비스가 있나요?"를 여러 개 선택으로 묻는다(선택지가 4개를 넘으면 나눈다). **없음**도 선택지에 둔다.

| 서비스 | 질문에 쓰는 설명 | 환경 변수 | MCP 항목 | 규칙 파일 |
|--------|------------------|-----------|----------|-----------|
| ElevenLabs | 음성·효과음·BGM 생성 | `ELEVENLABS_API_KEY` | 없음 (REST API) | `services/elevenlabs.md` |
| PixelLab | 픽셀 캐릭터·아이템 그림 생성 | `PIXELLAB_API_KEY` | 없음 (REST API) | `services/pixellab.md` |
| Aseprite MCP | Aseprite로 픽셀 그림을 AI가 직접 편집 | 없음 | `aseprite` | `services/aseprite-mcp.md` |
| PlayFab | 로그인·세이브·서버 데이터 | `PLAYFAB_TITLE_ID`, `PLAYFAB_DEV_SECRET_KEY` | `playfab` | `services/playfab.md` |
| 기타 | 사용자가 서비스 이름과 환경 변수 이름을 알려 줌 | 사용자가 준 이름 | 없음 | 없음 (`Rule.md`의 '외부 서비스'에 한 줄) |

- **ElevenLabs나 PixelLab**을 골랐으면 이어서 **생성 비용 정책**을 묻는다:
  1. 품질 우선 — 비용·횟수에 구애받지 않고 마음에 들 때까지 다시 뽑는다
  2. 아껴 쓰기 — 생성 전에 예상 비용(크레딧·횟수)을 알리고 필요한 만큼만 뽑는다
  3. 매번 확인 — 생성 전에 사용자에게 허락을 구한다
- **Aseprite MCP**를 골랐으면 Aseprite 실행 파일 경로를 묻는다. 추측해서 채우지 않는다.

## 4. 파일 만들기

역할 분담: **`Rule.md`는 내용**(프로젝트 정보, 내 규칙)이고 도구에 상관없이 같다. **진입 파일은 연결**(어떤 파일을 불러올지)이고 도구마다 다르다. 규칙을 켜고 끄는 것은 진입 파일의 가져오기 줄로 한다.

### 4-1. `Rule.md` (프로젝트 루트)

아래 형태로 만든다. 선택하지 않은 행은 넣지 않는다. 선택하지 않은 규칙 파일은 `.claude-rules/`에 그대로 두어, 나중에 진입 파일에 가져오기 줄만 추가하면 켜지게 한다.

```markdown
# Rule.md

이 프로젝트에서 작업할 때 항상 지켜야 하는 규칙입니다. 작업을 시작하기 전에 먼저 읽습니다.
처음에는 `.claude-rules/SETUP.md`로 만들어졌고, 지금부터는 프로젝트에 맞게 자유롭게 고쳐 씁니다.
켜 둔 규칙 목록은 진입 파일(`CLAUDE.md` 또는 `AGENTS.md`)의 가져오기 줄에 있습니다.

## 프로젝트 정보

| 항목 | 값 |
|------|-----|
| 프로젝트 이름 | <프로젝트 폴더 이름> |
| Unity 버전 | <ProjectVersion.txt의 값> |
| 타겟 플랫폼 | <선택한 값> |
| 답변 언어 | <선택한 값> |
| 지원 언어 | <로컬라이제이션을 켠 경우만> |
| 외부 서비스 | <고른 서비스 이름들> |
| 생성 비용 정책 | <생성 서비스를 고른 경우만, 고른 문장 그대로> |

## 이 프로젝트만의 규칙

(여기에 직접 추가합니다.)
```

- 기타 서비스를 골랐으면 '외부 서비스' 행에 이름을 적고, '이 프로젝트만의 규칙' 위에 "`<환경 변수 이름>`은 비밀 값이다. 기본 규칙 4를 따른다." 한 줄을 넣는다.

### 4-2. `.env.example`과 `.gitignore`

- 고른 서비스의 환경 변수 이름을 `.env.example`에 **빈 값**으로 적는다(`NAME=`). 파일이 이미 있으면 없는 이름만 덧붙인다.
- `.gitignore`에 `.env`, `.env.*`, `!.env.example` 줄이 없으면 덧붙인다. (`.env.*`만 있으면 `.env.example`까지 제외되므로 `!.env.example`이 필요하다.)
- **`.env` 파일은 만들지 않는다.** 사용자가 직접 만들어 채운다.

### 4-3. 진입 파일 (프로젝트 루트)

도구 질문에서 고른 것마다 아래를 한다. "둘 다"면 두 파일 모두 만든다. 두 파일의 가져오기 목록은 서로 독립이므로, 나중에 규칙을 켜고 끌 때 둘 다 고쳐야 한다고 5단계에서 알린다.

| 도구 | 진입 파일 | 가져오기 문법 |
|------|-----------|---------------|
| Claude Code | `CLAUDE.md` | `@경로` |
| Antigravity | `AGENTS.md` | `@[라벨](경로)` — 경로는 진입 파일 기준, 가져오는 파일의 내용이 그 자리에 들어간다 |

각 진입 파일에 대해:

1. 파일이 없으면 `entry.template.md`를 그 이름으로 복사한다. 있으면 사용자의 기존 내용은 건드리지 않는다.
2. `FIRST-RUN-SETUP` 블록(시작·끝 표시 줄 포함)을 지운다. 고르지 않은 도구의 진입 파일에 이 블록이 남아 있어도 지운다(그 도구가 나중에 설정을 다시 시작하지 않게).
3. 파일 끝에 가져오기 줄을 덧붙인다. 이미 있는 줄은 다시 넣지 않는다. 선택하지 않은 규칙은 넣지 않는다.

Claude Code (`CLAUDE.md`):

```markdown
@Rule.md
@.claude-rules/core.md
@.claude-rules/rules/<선택한 규칙>.md
@.claude-rules/services/<선택한 서비스>.md
```

Antigravity (`AGENTS.md`) — 라벨은 파일 이름(확장자 제외)을 쓴다:

```markdown
@[Rule](Rule.md)
@[core](.claude-rules/core.md)
@[<선택한 규칙 이름>](.claude-rules/rules/<선택한 규칙>.md)
@[<선택한 서비스 이름>](.claude-rules/services/<선택한 서비스>.md)
```

- Antigravity는 규칙 파일 하나가 확장 후 24,000바이트를 넘으면 잘라 낸다. 이 템플릿의 규칙을 전부 켜도 `AGENTS.md`는 약 16KB라 안전하다. 사용자가 규칙을 크게 늘렸다면 `.agents/rules/`로 나누는 것을 안내한다(그 폴더의 `.md`는 맨 위 frontmatter에 `trigger`가 없으면 조용히 버려진다).
- 4단계에서 `Rule.generated.md`를 골랐다면 `Rule.md` 대신 그 이름으로 가져온다.

### 4-4. MCP 설정

고른 서비스 중 MCP 항목이 있는 것만, 도구에 맞는 파일에 쓴다. 파일이 이미 있으면 `mcpServers`에 **없는 항목만** 합친다.

**Claude Code → `.mcp.json` (프로젝트 루트)**

```json
{
  "mcpServers": {
    "aseprite": {
      "command": "npx",
      "args": ["-y", "aseprite-mcp-server"],
      "env": { "ASEPRITE_PATH": "<질문 2에서 받은 경로. Windows면 역슬래시를 \\\\로>" }
    },
    "playfab": {
      "command": "npx",
      "args": ["-y", "@akiojin/playfab-mcp-server"],
      "env": {
        "PLAYFAB_TITLE_ID": "${PLAYFAB_TITLE_ID}",
        "PLAYFAB_DEV_SECRET_KEY": "${PLAYFAB_DEV_SECRET_KEY}"
      }
    }
  }
}
```

- `${VAR}`는 Claude Code를 실행하는 환경의 환경 변수에서 치환된다. `.env` 파일을 자동으로 읽는지는 보장하지 않으므로, 사용자에게 같은 이름의 환경 변수도 설정해 두도록 안내한다(값은 AI가 대신 설정하지 않는다).

**Antigravity → `.agents/mcp_config.json` (프로젝트 루트 기준 `.agents/` 폴더)**

```json
{
  "mcpServers": {
    "aseprite": {
      "command": "npx",
      "args": ["-y", "aseprite-mcp-server"],
      "env": { "ASEPRITE_PATH": "<질문 2에서 받은 경로. Windows면 역슬래시를 \\\\로>" }
    },
    "playfab": {
      "command": "npx",
      "args": ["-y", "@akiojin/playfab-mcp-server"],
      "env": {
        "PLAYFAB_TITLE_ID": "",
        "PLAYFAB_DEV_SECRET_KEY": ""
      }
    }
  }
}
```

- Antigravity 문서에는 `env`(서버 프로세스에 넘기는 환경 변수) 필드만 있고 `${VAR}` 치환은 언급이 없다. 그래서 비밀 값 칸은 **빈 문자열로 두고 사용자가 직접 채운다**. AI가 값을 받거나 쓰지 않는다.
- PlayFab 항목이 들어가면 이 파일에 비밀 값이 들어가게 되므로 `.gitignore`에 `.agents/mcp_config.json`을 추가하고 사용자에게 알린다. 비밀 값이 없는 항목(Aseprite)만 있으면 추가하지 않는다. 대안으로 비밀 값이 필요한 서버는 사용자 전역 설정 `~/.gemini/config/mcp_config.json`에 두는 방법도 안내할 수 있다.

## 5. 점검과 보고

사용자에게 짧게 보고한다.

1. (해당할 때) `.env`가 git에 추적 중이라는 경고 — 가장 먼저
2. 만들거나 바꾼 파일 목록
3. **사용자가 직접 할 일**
   - 키 채우기: Claude Code는 `.env`와 같은 이름의 환경 변수, Antigravity는 `.agents/mcp_config.json`의 빈 칸
   - 새 MCP 서버 반영: Claude Code는 다시 시작해서 승인, Antigravity는 MCP 서버 관리 화면에서 확인하거나 앱을 다시 시작
   - (Aseprite를 골랐으면) Aseprite 설치 확인
4. 확인하지 못한 것 (예: MCP 서버가 실제로 연결되는지, 규칙이 실제로 불러와졌는지는 새 대화를 열어 보기 전에는 모름). 규칙이 불러와졌는지 보려면 새 대화에서 "지금 적용 중인 규칙을 말해 줘"라고 해 본다.
5. 나중에 규칙을 켜고 끄는 방법: 진입 파일의 가져오기 줄을 추가·삭제한다("둘 다"를 골랐으면 두 파일 모두). 질문부터 다시 하려면 "`.claude-rules/SETUP.md`를 다시 따라 줘"라고 말하면 된다.

이미 설정이 끝난 프로젝트에서 다시 실행하는 경우, 새로 만들지 않고 `Rule.md`의 프로젝트 정보 표와 진입 파일의 가져오기 줄만 고친다.
