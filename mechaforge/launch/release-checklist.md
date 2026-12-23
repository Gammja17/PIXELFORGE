# 메카스크랩 출시 진행표

순서는 포테토이즘 모바일 출시 가이드(Google Play)를 따른다. 가이드는 Godot 기준이라 3단계(빌드)만 이 게임에 맞게 바뀐다.

| 단계 | 상태 | 남은 일 |
| --- | --- | --- |
| 0 계정 확인 | 사람 | Play Console 로그인 확인 |
| 1 광고, 결제 | 나중 | 첫 비공개 테스트는 광고와 결제 없이 시작하고, 14일 동안 도색 결제를 넣은 버전으로 올린다 |
| 2 업로드 키 | 사람 | 키 만들기, 두 군데 백업 |
| 3 AAB 빌드 | 됨 | 업로드 키로 서명만 하면 된다 |
| 4 앱 만들기 | 사람 | 무료, 게임, 한국어 |
| 5 내부 테스트 | 사람 | 서명한 AAB 올리기 |
| 6 기기 확인 | 사람 | 아래 표 |
| 7 등록정보, 설문 | 자료 됨 | `play-store.md`와 `play/` 붙여 넣기. 개인정보처리방침 페이지는 main에 배포해야 열린다 |
| 8 비공개 테스트 | 글 됨 | 12명 이상, 14일 연속 |
| 9 프로덕션 신청 | | 고친 기록으로 설문 쓰기 |
| 10 출시 | | 10~20%부터 |

## 2, 3단계: 키 만들기와 서명 (윈도우 PowerShell)

```
mkdir "$HOME\keys" -Force
& "$HOME\Android\jdk17\bin\keytool.exe" -genkeypair -v -keystore "$HOME\keys\mechascrap-upload.jks" -alias upload -keyalg RSA -keysize 2048 -validity 10000
powershell -ExecutionPolicy Bypass -File sign_aab.ps1 -Aab "MechaScrap-1.0.0-1-unsigned.aab"
```

끝나면 옆에 `-signed.aab` 파일이 생긴다. 이 파일을 Play Console에 올린다. 키와 비밀번호는 이 저장소(공개)에 절대 올리지 않는다.

새로 빌드할 때는 `app/android/app/build.gradle`의 `versionCode`를 1 올리고 `cd app && npm run aab`.

## 6단계: 폰이나 에뮬레이터에서 볼 것

- [ ] 첫 실행, 튜토리얼, 한 판
- [ ] 껐다 켜도 고철과 하던 판이 남아 있는지
- [ ] 뒤로 가기: 게임 중이면 일시정지, 첫 화면이면 앱이 내려가는지
- [ ] 홈에 갔다가 돌아왔을 때 소리와 조작이 멀쩡한지
- [ ] 버튼이 카메라 구멍이나 화면 끝에 가리지 않는지 (가로, 세로)
- [ ] 저장 관리에서 파일로 내보내기 (앱에서만 되는 공유 창)
- [ ] 진동, 끊김, 발열은 실제 폰에서

## 출시 전에 따로 확인

- [ ] 상표 검색 (키프리스에서 "메카스크랩", "MechaScrap")
