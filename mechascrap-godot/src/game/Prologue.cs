// 타이틀 화면과 첫 출격 오프닝
//
//  타이틀(attract): 뒤에서 완성형 기체가 혼자 떼거리를 벤다. 첫 화면에서 무슨 게임인지 바로 보이게.
//  처음 하는 사람이 '출격'을 누르면 그 싸움을 그대로 넘겨받는다(solo): 완성형 기체를 25초쯤 직접 몬다.
//    → 타이탄이 머리 위로 떨어져 기체가 박살 난다(crash) → 설명서 한 장(story) → 기본 기체로 첫 방
//  한 번 본 사람은 '출격'이 바로 판을 시작한다.
//
//  여기서 벌어지는 일은 기록, 저장, 경험치, 보상에 남지 않는다 (startRun 을 거치지 않는다).
//  조작 안내 줄(coach)은 이동/공격/대시/특수기를 한 번씩 해 볼 때까지 첫 판에도 이어진다.
//  저장: store 'prologue' (봤거나 건너뜀), store 'coach' ({ move, hit, dash, sp: 1 })
//  game/prologue.js 이식
namespace MechaScrap;

// state: null | title | solo | fall | crash | story
public class PrologueApi { public Action title, start, skip; public Func<string> getState; public Func<double> getT; public Action<double> setT; public string state => getState(); public double t { get => getT(); set => setT(value); } }

public static class Prologue
{
    // 완성형 기체: 다 키우면 이렇게 된다. 쓸 때마다 새로 만든다
    public static Loadout HERO() => new()
    {
        legs = "walker", frame = "standard", head = "vfin", paint = "rx",
        weapons = [new() { id = "saber", slot = "armR", level = 5, evo = true }, new() { id = "missile", slot = "shR", level = 3 }, new() { id = "funnel", slot = "back", level = 3 }],
        modules = new() { ["booster"] = 2, ["armor"] = 2, ["reactor"] = 2 },
    };
    public const double SOLO = 24;                                // 넘겨받은 뒤 타이탄이 떨어질 때까지 (초)
    // game.prologue 를 붙인다
    public static void installPrologue(Game game, Store store) => throw new NotImplementedException();
}
