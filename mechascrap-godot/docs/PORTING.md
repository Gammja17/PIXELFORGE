# 포팅 규칙 (JS → C#)

원본: `mechaforge/` (웹 버전). **원본 동작이 정답이다.** 고치거나 줄이거나 "개선"하지 않는다. 숫자, 문구, 순서, 주석까지 그대로.

## 파일과 이름
- `game/foo.js` → `src/game/Foo.cs`, `namespace MechaScrap;` (파일 범위 네임스페이스). 원본 파일 하나에 C# 파일 하나.
- 모듈의 최상위 함수/상수 → `public static class Foo` 의 정적 멤버. 내보내지 않던 것은 `internal`/`private`.
- `export class Bar` → `public class Bar` (같은 파일). 클래스 이름과 모듈 이름이 겹치면 모듈 쪽을 `FooMod` 로.
- `import { a, b } from './shapes.js'` → `using static MechaScrap.Shapes;`
- 함수/필드/지역 변수 이름은 원본 그대로 (camelCase 도 유지). C# 예약어만 `@base`, `@in`, `@lock` 처럼.
- 원본의 한국어 주석은 옮긴다. 첫 줄 주석 끝에 `game/foo.js 이식` 을 붙인다.
- `node tools/check-names.mjs` 가 원본의 이름 목록과 대조한다: 빠진 함수/표 항목이 있으면 실패.

## 값과 타입
- 숫자는 기본 `double`. 배열 번호/개수처럼 확실한 정수만 `int`.
- **정수 나눗셈 함정**: JS `i / n` 은 실수. C# 에서 `int / int` 는 버림. `(double)i / n` 또는 상수에 `.0`. `level / 2`, `count / 3` 전부 확인.
- `x | 0` → `(int)x` (0 쪽으로 버림), `~~x` 같음. `Math.floor` 는 `double` 을 돌려준다. 번호로 쓰면 `Math.floori / roundi / ceili`.
- `[x, y, z]` 위치/색/회전 → `V3` (값 타입, 식 `[a, b, c]` 그대로 쓸 수 있다). **대입하면 복사된다**: 원본이 같은 배열을 두 곳에서 일부러 공유하면 (한쪽을 고치면 다른 쪽도 바뀌는 것에 기대면) 클래스 필드를 통해 접근하도록 옮긴다.
  - 속성에 든 V3 의 칸을 고칠 때 `node.position.x = 1` / `node.position[0] = 1` 은 필드라서 된다. `List<V3>` 안의 것은 `l[i]` 를 꺼내 고친 뒤 다시 넣는다.
- 선택 인자 `V3? c = null` 뒤 `c ?? 기본값`. JS 의 `||` 기본값은 0/빈 문자열/NaN 도 기본값으로 바뀌는 점까지 맞춘다 (`x || 1` → `x != 0 ? x : 1`).
- `{ 키: 값 }` 표 → `Obj<T>` (넣은 순서 유지, 없는 키는 `default`). `new() { ["a"] = ..., }`. `o.has(k) / o.keys / o.values / o.entries / o.copy() / o.assign(p)`.
- 즉석 객체 → 필드를 전부 가진 클래스 (참조 의미가 같다). `{...a, b: 1}` 복사가 필요하면 `MemberwiseClone` 을 부르는 `copy()`.
- `undefined` 여부를 보는 숫자 필드 → `double?`. 참/거짓 판정 `if (e.t)` → `if (e.t != 0)` (null, 0, NaN 모두 거짓).
- 함수 값 → `Func<...>` / `Action<...>`. 묶음 구조분해 → 튜플 또는 지역 변수.
- 문자열 보간의 숫자: `$"{str(v)}"` (1.0 → "1"). `v.toFixed(1)` → `toFixed(v, 1)`, `v.toLocaleString()` → `toLocale(v)`.
- 배열 메서드는 `src/engine/JsCompat.cs` 에 원본 이름으로 있다 (length, push, pop, shift, splice, filter, map, sort(안정), find, some, every, slice, concat, reduce, join ...). `[...a].sort(f)` → `a.sorted(f)`. JS `a.find()` 의 undefined → 참조형은 null, 값형은 `default` 주의.
- `rng(7)` → `Rng R`; `R()` → `R.Next()`, `R.range`, `R.pick`. **난수를 뽑는 횟수와 순서를 원본과 똑같이** (배치가 달라진다). `Math.random()` → `Math.random()`.
- JS 의 평가 순서(왼→오)는 C# 도 같다. 단 `a ? b : c` 타입은 맞춰야 한다.
- `const wrap = (obj, 'name', fn)` 로 메서드를 갈아끼우는 모듈(runhooks, archetypes, tutorial, ...)은 대상 메서드를 **갈아끼울 수 있는 형태**로 둔다. 방법은 아래 "갈아끼우기".

## 갈아끼우기 (wrap)
원본은 `obj.name = (...a) => fn(orig, ...a)` 로 메서드를 감싼다. C# 에서는 감싸이는 메서드를
`public Func<A, R> name;` (또는 `Action<...>`) 대리자 필드로 두고 생성자에서 `name = _name;` 으로 본체를 잇는다.
감쌀 때: `var orig = rooms.scale; rooms.scale = () => { var s = orig(); ...; return s; };` 순서도 원본의 설치 순서 그대로.
어떤 메서드가 대리자인지는 `docs/CONTRACT.md` 에 적는다.

## 도형
- 엔진: `src/engine/Geometry.cs`, 공용 도형 `src/game/Shapes.cs`. `add(g, part, [0,1,0], [0,a,0], [1,1,2])` 그대로 쓸 수 있다 (scale 은 숫자도 됨).
- `Geometry.cylinder(rTop, rBottom, h, seg, color)`, `icosphere(r, subdiv, color, jitter, seed, squashY)`, `loft(rings, c, bands: [...], caps: false)`, `plate(..., bev: 0.05, rim: C)`.
- 다각형/단면은 `double[][]`, 점 목록은 `V3[]`. 부르는 자리에서 `[[0, 1], [2, 3]]` 식 그대로 쓴다. 식의 첫 숫자가 int 여도 대상 타입이 double 이면 괜찮다.
- `[g, glow]` 를 돌려주는 짝은 튜플.

## 빌드와 실행
```
export PATH=/opt/dotnet:$PATH DOTNET_ROOT=/opt/dotnet DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build -v q 2>&1 | grep -E "error|warn" | sort -u
tools/run.sh 1280x720
```
여럿이 함께 작업 중이면 자기 복사본(`cp -r`)에서 빌드하고 자기 파일만 원본 폴더로 되돌려 넣는다.

원본 옵션 객체 `{ jitter: 0.3 }` → 이름 있는 인자 `jitter: 0.3`.

## 원본과 비교 (golden)
`tools/golden/<모듈>.golden.mjs` (원본 쪽)와 `src/dev/Golden<Module>.cs` 의 `[GoldenDump] static Obj<string> <모듈>()` (이쪽)이 같은 키로 같은 값을 적고, `tools/golden.sh [모듈...]` 이 비교한다. 본보기: `shapes`.
모양은 `geo(g)`, 숫자는 `num(v)`. 난수는 양쪽 `seed(n)` 으로 맞춘다. 모듈의 **모든** 항목(모든 부품 x 도색 몇 가지, 모든 단계)을 넣는다.

## 웹에서도 돈다
이 프로젝트는 Android 앱과 웹 브라우저(PC, 폰) 양쪽으로 내보낸다. 스레드 없음, 파일 다이얼로그 없음, `System.IO`/`Process`/`Task.Run`/`Thread` 쓰지 않기 (파일은 `Godot.FileAccess`, 저장은 `user://`). 리플렉션은 개발용(src/dev)에서만.
폰인지는 `OS.HasFeature("mobile")` 만으로 보지 말고 `Engine.touchDevice` 를 쓴다 (웹의 폰 브라우저 포함, 원본의 `pointer: coarse`).

`cond ? 어떤V3 : null` 은 `V3?` 로 받는다. 결과가 이상하면 `(V3?)null` 로 적는다.
