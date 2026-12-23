# 메카스크랩 안드로이드 앱

웹 게임(`../dist/mecha.html`)을 Capacitor 8로 감싼다. 게임은 앱 안에 통째로 들어가서 인터넷 없이 돌아간다.

```
cd mechaforge && node build.mjs     # 게임 빌드
cd app && npm ci
npm run apk                         # 테스트용 설치 파일 android/app/build/outputs/apk/debug/
npm run aab                         # 스토어용 묶음 android/app/build/outputs/bundle/release/
```

- 앱 고유 이름 `com.potatoism.MechaScrap`은 임시다. 스토어에 한 번 올리면 못 바꾸니 올리기 전에 확정한다.
- 출시 서명은 `android/keystore.properties`(storeFile, storePassword, keyAlias, keyPassword)로 넣는다. 이 저장소는 공개라서 서명 키와 이 파일은 절대 올리지 않는다.
- `www/`와 `node_modules/`는 만들어지는 폴더라 올리지 않는다.
