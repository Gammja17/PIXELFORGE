# 게임플레이 이식 계약

`src/game/*.cs` 는 원본 `mechaforge/game/*.js` 파일 하나에 C# 파일 하나다. 필드, 시그니처, 데이터 표는 이미 채워져 있고 몸은 `=> throw new NotImplementedException();` 이다.
**몸만 채운다.** 시그니처나 필드를 바꿔야 하면 부르는 쪽(`grep`)도 같이 고치고 보고에 적는다. 규칙은 PORTING.md 가 먼저다.

## 이름이 원본과 다른 것

| 원본 | C# | 까닭 |
|---|---|---|
| main.js `Game`, `boot` | `GameMain.cs` `Game`, `new Game(root, overlay, ui)` | 파일 이름만 |
| hazards.js `RoomHazards`, `PROPS` | `Hazards.cs` `RoomHazards.PROPS` | `Hazards` 클래스는 원본처럼 midbosses.js 의 예고선 풀 (`Midbosses.cs`) |
| enemies.js 의 표 | `Enemies.ENEMY_TYPES` 등 클래스의 static | 모듈 이름 = 클래스 이름. Rooms, Player, Guardian, MidBoss 도 같다 |
| meta.js 의 함수와 표 | `MetaMod` (클래스 `Meta` 와 따로) | 칸 이름 충돌 |
| rooms.js `REWARDS` 한 줄 | `RewardDef` | `Reward` 는 업적 보상 (ProgressTypes.cs) |
| `game.ui` | `IUi` (GameMain.cs) | src/ui 가 구현한다 |
| `game.debug.weapon(id, 'evo')` | `weapon(id, evo: true)` | |
| `rooms.waves` (배열) | `int waves` | 길이만 쓴다 |
| `rooms.force.special = null` | `force.noSpecial = true` | undefined(무작위)와 null(없음)을 가른다 |
| `game.tutorial / prologue / resume / telemetry / pad` | `TutorialApi` ... `PadState` | 원본의 getter 는 `isActive`, `getStep` 같은 대리자로 받는다. install 함수 안의 지역 함수를 그대로 꽂으면 된다 |
| `pixIcon`, `thumbs.get`, `Choice.img` | `string` 주소 | `ImageUrl` 에 등록된 이름. `ctx.drawImage(url, ..)`, `<img src>` 에 그대로 쓴다 |

## 물체 클래스와 만드는 곳

- `Enemy` 하나를 일반 적, 정예, 최종 보스, 수호자 부위, 중간 보스 몸, 소품이 같이 쓴다. 만드는 곳: `Enemies.spawn`, `_spawnBoss`, `RoomHazards.addProp`. `Guardian`/`MidBoss` 생성자는 `en.spawn` 뒤에 칸을 채운다.
  `ramId`, `bladeId`, `_dashCut` 은 -1 이 원본의 undefined. `mass` 0 = 종류 값(`e.mass || T.mass`). `lastFlash` 는 원본 `|| -9`.
- `EnemyCtl` = `e.guard` 의 공통 부모 (Guardian, MidBoss). `Body` = `rooms.clamp` 가 받는 것 (Player, Enemy).
- `Shot, EnemyShot, Beam, Mine, Disc, Well, Lob, Harpoon, Drill`: `Shots`. `Smear, Bit, TurretBeam, Burn, QuakeWave`: `WeaponSystem`.
- `Pending, Blast, Track, Strike, Wreck`: `Enemies`. `HazardArea, HazardStrike`: `RoomHazards`. `Prize, PathStep, DoorInfo`: `Rooms`. `ControlPoint, ControlMeshes, Pin`: `Ops`.
- `Choice`: `Upgrades.rollChoices`, `Game.salvageChoice`. `Stats`: `Player.computeStats` (`st["dmgMul"] *= k` 처럼 이름으로도 고친다). `Ups`: 숫자 칸 + `_mode`.
- `Ctl` 은 `game.ctl`(이번 프레임)과 `game.btn`(화면 단추) 둘 다. `SavedRun` 은 store `run`.
- `EnemyScale` 은 `rooms.scale()` 결과 = `en.k`. 감싸는 쪽은 결과의 칸을 고쳐서 돌려준다.

## 갈아끼우는 메서드 (대리자 필드)

생성자에서 `이름 = _이름` 으로 넣는다. 감싸기: `var orig = p.hurt; p.hurt = (dmg, dx, dz) => { ...; return orig(dmg, dx, dz); };`
**클래스 안에서도 항상 필드를 부른다** (`kill(e)`; `_kill(e)` 는 생성자에서만). `orig` 를 미리 꺼내 다른 곳에 저장해 두지 않는다 (뒤에 감싼 것이 빠진다).

| 객체 | 필드 (감싸는 모듈) |
|---|---|
| Game | startRun, toHangar, update, addXp (tutorial, prologue, telemetry), gameOver (prologue, resume, telemetry), pause (prologue), pick (tutorial, telemetry), offerCards (tutorial), victory, salvageInstall, stationAct (telemetry) |
| Rooms | enter (tutorial, resume, runhooks, telemetry), scale (runhooks, prologue), planMids (runhooks), update, openDoors (tutorial) |
| Enemies | kill (archetypes, runhooks), spawnMid (runhooks, tutorial), hit, blast, updateBlasts, spawnGuardian, spawnBoss (runhooks) |
| Player | refreshStats, heal (runhooks, archetypes), hurt (archetypes, mobile, prologue, telemetry), addOd (tutorial), overdrive (mobile) |
| WeaponSystem | fire, slash, flame, whip, special, updateBarrage, updateBits, updateBurns, updateWaves, updateOrbitals (runhooks; special 은 tutorial 도) |
| Shots | update (runhooks) |
| Pickups | gem, drop, salvage (runhooks, tutorial) |
| Fx / Sound / Meta | number (prologue) / play (prologue) / finishRun (resume) |

선택 인자가 있는 것은 이름 있는 대리자(`HitFn, BlastFn, EnterFn, StartRunFn, OfferFn, FireFn, OrbitFn, SalvageFn, NumberFn, PlayFn, BuzzFn ...`)라 `en.hit(e, 5, 0, 1, 2, crit: true)` 처럼 부른다.
나중에 붙는 것(`game.archUpdate, archStart, restoreRun, setAuto, setVib, back, freshScreen, partPreview`)은 null 일 수 있으니 `?.Invoke()`.

## 만드는 순서 (main.js 생성자 그대로)

Engine(lines 360, pixelScale store `dots`, stick) → settings(bloom 1.25, vignette .32, clouds 끔, shadowSize 22, saturation 1.15) → camera(yaw π/4, pitch .78, distance 60, viewHeight 9) → fog(70, 105) → Fx, `fx.camera` → Shots → WeaponSystem → Rooms → Enemies → Pickups → Player → Installer → Sound(`music("title")`) → Thumbs → buildHangarProps → 상태값 → Meta → `mods = NO_MODS`
→ installRunHooks → installArchetypes → installTutorial → selection(`loadout2`, 잠긴 것/모르는 것 되돌리기), best(`best2`) → setSelection → hangarLighting → installPrologue → `engine.onUpdate = (dt) => update(dt)` → installResume → installMobile → installTelemetry(맨 바깥).
그 뒤 ui 가 installGamepad 를 부르고 `engine.onUpdate` 를 감싼다. **감싸는 순서가 동작을 바꾸므로 지킨다.**
생성자끼리는 `game.xxx` 가 아직 null 일 수 있다 (Fx 가 처음, Player 는 Rooms/Enemies 뒤). `Progress.register()`, `Archetypes.register()` 는 아이콘을 쓰기 전에 부른다.

## 저장

- `src/engine/Storage.cs`: `localStorage`(문자열 → `user://storage.json`, 임시 파일에 쓰고 바꿔치기), `JSON.parse/stringify`(물건 = `Obj<object>`, 배열 = `List<object>`, 수 = `double`), `Game.store`(`Store`: `get/num/truthy/obj/nums/set`, 앞에 `mechaforge.` 가 붙는다), `JsDate`.
- 키와 JSON 모양은 웹판과 같다 (내보낸 저장 코드를 서로 읽는다): `mf-meta mf-mute mf-shake mf-vol-sfx mf-vol-music mf-auto mf-vib`, `mechaforge.{tutorial,tips,feat,loadout2,best2,archSeen,zones,boss,run,dots,telemetry,prologue,coach}`. `boss` 는 store 를 거치지 않는 맨 문자열이다.
- 리플렉션 직렬화 금지. 클래스마다 `toJson()` 과 `from()` 을 손으로 쓴다.

## 주의

- `for..of` 는 도는 중에 `push` 된 것도 돈다. C# `foreach` 는 예외를 낸다. `en.list, en.mids, tracks, strikes, blasts, pending`, 탄 목록, `Grid.query` 는 번호로 돈다.
- `x ?? d`, `=== undefined` 인 수만 `double?`. 나머지는 0 이 "없음"이다. `x || d` 는 `x != 0 ? x : d`.
- `setTimeout, setInterval, clearTimeout, now()` 는 JsCompat 에 있다 (실제 시간, ms). 게임 시간으로 미루는 것은 `fx.after(t, fn)`.
- `ctx.measureText(s).width`. `game.project` 는 `[x, y]` 또는 null. `rooms.spawnSpot`, `RoomHazards.room` 도 `[x, z]` 또는 null.
- 웹 빌드: `System.IO`, `Process`, `Thread`, `Task.Run`, 리플렉션을 쓰지 않는다 (리플렉션은 `src/dev` 만). `matchMedia('(pointer: coarse)')` = `Engine.touchDevice`.
- `Sound` 는 스스로 매 프레임 돈다 (SceneTree.ProcessFrame). `game.sfx.play("dash", pitch: 1.3)`.
- 원본의 주소 뒤 `?bench=1`, `?autotest=1` 은 실행 인자 `-- bench` 다 (`Telemetry.flag`).

## 남은 일

- telemetry.js 가 감싸는 `engine.step`, `engine.renderer.render` 는 대리자 필드다.
- 소리: 웹 내보내기의 기본 재생 방식(Sample)은 버스 효과를 거치지 않아 컴프레서가 빠질 수 있다. 웹에서 폭발이 겹칠 때 크기를 귀로 확인할 것.
- `Fx.drawNumbers`, `Pickups.drawLabels` 는 옮겼지만 아직 화면으로 본 적이 없다 (GameMain 의 drawOverlay 가 있어야 보인다).

## 비교

`tools/golden.sh tables fxmeta`: `tables` 는 모든 데이터 표의 모든 칸과 computeStats 등 표에 딸린 셈, `fxmeta` 는 Fx/Pickups/Meta 를 같은 씨앗으로 돌린 상태.
`tools/golden.sh enemies`: Enemies/Troops 를 종류마다, 특성마다, 떼, 탄 무늬, 최종 보스까지 돌린 상태 (수호자와 중간 보스 제외. `Shots.enemyShot` 이 있어야 돈다).
표를 새로 만들거나 고치면 `tables.golden.mjs` 와 `GoldenTables.cs` 의 이름 목록에 같이 넣는다.
