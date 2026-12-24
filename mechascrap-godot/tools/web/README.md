# 웹 내보내기 (C# 고도 4.8 → 브라우저)

고도 4.8 은 C# 프로젝트의 웹 내보내기를 막아 두었다. 여기서는 고도를 정적 라이브러리로 구워 .NET `browser-wasm` 프로그램 안에 함께 링크한다
(상류 초안 PR godotengine/godot#123930 을 4.8-stable 에 옮긴 것 + 아래 고침).

```
tools/web/build_engine.sh [작업 폴더]                    # 한 번만. .NET 11 SDK, emsdk 6.0.2, 고도 소스를 받아 엔진을 굽는다
WEB_WORK=<작업 폴더> tools/web/export_web.sh <프로젝트> <출력 폴더>   # 정적 폴더(index.html ...) 생성
```
환경 변수: `AOT=1|0` (0 은 인터프리터, 빨리 구워짐) · `GZ=1|0` (파일을 .gz 로 넣고 브라우저에서 푼다) · `SYMBOLS=1` (오류에 함수 이름) · `GODOT=gdm` (공식 4.8 .NET 편집기) · `JOBS` (엔진). `LTO=full` 은 링크마다 메모리를 6GB 넘게 써서 쓰지 않는다
출력은 스레드를 쓰지 않아 특별한 헤더 없이 아무 정적 호스팅에나 올릴 수 있다. 게임 인자는 `?arg=a&arg=b` 로 넘긴다 (`OS.GetCmdlineUserArgs`).

- `patches/` 엔진 패치. PR 외에 더한 것: ① 뺀 모듈의 메서드가 없어도 GodotSharp 이 죽지 않게 빈 껍데기를 준다 ② 자기 자신을 그리는 뷰포트 텍스처가 재질에 물려 있으면 검정을 대신 문다 (WebGL 은 이런 그리기를 통째로 버린다 → 그림자맵) ③ 문자열 오프셋 함수의 자료형 맞춤
- `msbuild/` 복사한 csproj 앞뒤에 끼우는 설정. 프로젝트 원본은 건드리지 않는다 (작업 폴더의 복사본을 net11.0 으로 굽는다)
- `bootstrap/` C# 진입점 (PR 작성자의 데모, MIT-0/MIT)
- `shell/` 웹 페이지와 시작 코드. 숨은 탭 소리 끄기, 첫 손짓 소리 풀기, 진행 막대
- 엔진에서 뺀 것: 물리, 길찾기, GDScript, SVG/JPG/OGG/EXR 읽기, 고급 글자 배치(text_server_adv), 웹소켓 등. 다시 넣으려면 `build_engine.sh` 의 목록에서 지운다
