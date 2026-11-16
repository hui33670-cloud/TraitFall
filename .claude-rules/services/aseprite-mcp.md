# Aseprite MCP (Aseprite로 픽셀 그림 직접 편집)

- `.mcp.json`의 `aseprite` 서버가 로컬에 설치된 Aseprite(유료 프로그램)를 실행한다. 실행 파일 경로는 `ASEPRITE_PATH`에 적혀 있다(비밀 값이 아니다).
- 그리기 전에 MCP의 `pixel_art_guide` 도구로 지침을 읽는다. 프로젝트에 `aseprite-pixel-art` 스킬이 있으면 그 스킬을 먼저 불러온다.
- 프로젝트가 아트 스타일(스프라이트 크기·팔레트·외곽선)을 정해 두었다면 그 수치가 도구 기본값보다 우선한다.
- 한 번 그릴 때마다 결과를 이미지로 내보내(`export_frame` 등) 직접 보고 고친다. 눈으로 확인하지 못한 채 "잘 그려졌다"고 보고하지 않는다.
