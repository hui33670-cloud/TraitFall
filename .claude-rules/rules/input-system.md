# 입력 시스템 (Unity 전용)

**새 Input System(`com.unity.inputsystem`)만 쓴다. 레거시 `Input` 클래스(Input Manager)는 쓰지 않는다.**

- Player Settings의 Active Input Handling을 "Input System Package (New)"로 맞춘다. 패키지만 설치하고 이 설정을 놓치면 입력이 동작하지 않는다. 바꾸면 에디터 재시작이 필요하다.
- PC(키보드/마우스)와 모바일(터치)을 함께 지원하는 프로젝트면 Input Actions 에셋 하나로 통합 관리하는 방식을 기본으로 한다.
- 구체적인 액션맵 구성은 실제로 입력을 구현할 때 사용자와 정한다(기본 규칙 2).
