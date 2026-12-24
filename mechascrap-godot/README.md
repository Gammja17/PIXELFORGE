# 메카스크랩 (Godot 판)

웹 원본(`../mechaforge`)을 Godot 4.8 + C# 으로 그대로 옮긴 프로젝트입니다. 원본은 그대로 두었고, 둘의 저장 코드는 서로 읽을 수 있습니다.

## 열기

1. **Godot 4.8 .NET 판** (그냥 Godot 말고 ".NET" 이 붙은 것) 과 **.NET SDK 10** 을 설치합니다.
2. Godot 에서 이 폴더의 `project.godot` 를 엽니다.
3. 오른쪽 위 ▶ (F5) 로 실행합니다. 처음 한 번은 빌드 때문에 조금 걸립니다.

장면 편집기에는 `main.tscn` 하나만 있습니다. 기체, 적, 맵, 이펙트를 원본처럼 코드로 만들기 때문입니다.

## 폴더

| 폴더 | 내용 |
|---|---|
| `src/engine` | 수학, 도형, 렌더러, 파티클, 입력, 저장 (원본 `engine/`) |
| `src/game` | 게임 규칙과 화면 동작. 원본 `game/*.js` 하나에 C# 파일 하나 |
| `src/ui` | `assets/ui/page.html` 의 HTML/CSS 를 읽어 그리는 작은 화면 엔진 |
| `src/dev`, `tools` | 원본과 비교하는 시험 도구 (게임에는 쓰이지 않음) |
| `shaders` | 픽셀 렌더 셰이더 |
| `docs` | 옮길 때 지킨 규칙 (`PORTING.md`), 클래스 정리 (`CONTRACT.md`) |

수치를 고칠 때는 원본과 같은 이름의 표를 찾으면 됩니다. 무기는 `Weapons.cs` 의 `WEAPONS`, 적은 `Enemies.cs` 의 `ENEMY_TYPES`, 구역은 `Rooms.cs` 의 `ZONES`. 화면 모양은 `assets/ui/page.html` 의 CSS 입니다.

## 내보내기

- **안드로이드 APK**: 프로젝트 → 내보내기 → "Android APK". 스토어용은 "Android AAB" (서명 열쇠는 각자 PC 에 두고 저장소에 올리지 않습니다).
- **웹**: Godot 4.8 은 C# 웹 내보내기를 공식 지원하지 않아 엔진을 따로 구워 씁니다. 방법은 `tools/web/README.md`.

## 원본과 비교

```
tools/golden.sh [모듈...]     모양과 수치 표 비교
tools/uidump.sh [시나리오...]  같은 씨앗으로 돌려 화면 글과 게임 상태 비교 (SHOT=1 이면 화면을 찍는다)
node tools/check-names.mjs    빠진 함수, 상수, 화면 글 찾기
tools/run.sh 1280x720 -- autotest   자동 플레이
```

## 옮기지 않은 것

원본 엔진에 있지만 이 게임이 쓰지 않는 기능(잔디, 물, 스프라이트, 별 하늘, 제한 팔레트)과 웹 전용 파일(서비스 워커, PWA 설정)은 옮기지 않았습니다.
