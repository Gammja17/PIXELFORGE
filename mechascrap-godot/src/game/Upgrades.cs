// 업그레이드 카드: 무기 / 몸통 모듈 / 시스템(스탯) 중에서 뽑기 + 적용
//  kind 필터: 'part'(무기·모듈) / 'system'(스탯) / 'any'
//  각 카드에는 그림이 붙는다: 무기·모듈 = 엔진으로 렌더한 3D 픽셀 썸네일, 스탯 = 도트 아이콘
//  game/upgrades.js 이식
namespace MechaScrap;

// 카드 한 장. 정비소/노획(salvageChoice, applyChoice)도 같은 모양을 쓴다
public class Choice
{
    public string kind, id;                                       // kind: weapon | module | stat | evolve | heal
    public int level, from;
    public double w;                                              // 뽑기 가중치
    public string name, tag, desc, line, slot, where, img;        // img: 그림 주소 (cardImage, Dom <img src>)
    public List<string[]> chips;
    public bool isNew, isEvo;
}
public class InstallMode { public string mode, key; }               // mode: part | weld | tune

public static class Upgrades
{
    // 카드 한 장이 이미 가진 부품을 올리는 단계 수. 카드가 드물게 나오는 대신 한 장이 크게 느껴지게 (GameMain.cs 의 xpNeedFor 와 짝)
    public const int CARD_STEP = 2;
    // 레벨 업이 밀려 있으면 카드 한 번에 묶는다 (game.cardMul = 2): 올리는 단계도 두 배, 새 부품은 그만큼 높은 레벨로
    static int mul = 1;
    static int up(int lv, int max) => Math.min(max, lv + CARD_STEP * mul);
    static int first(int max) => Math.min(max, 1 + CARD_STEP * (mul - 1));
    // 시작 무기 1 + 런 무기 5 (호위 비트 포함)
    public const int MAX_WEAPONS = 6;
    // 무기를 놓을 빈 슬롯 (선호 슬롯 우선). 팔 무기 외에는 왼팔(armL)도 마지막 자리로 쓴다
    static readonly Obj<string[]> SLOT_ORDER = new()
    {
        ["arm"] = ["armR", "armL", "shR", "shL"],
        ["shoulder"] = ["shR", "shL", "hpR", "hpL", "back", "armL"],
        ["hip"] = ["hpR", "hpL", "shR", "shL", "back", "armL"],
        ["back"] = ["back", "hpL", "hpR", "shL", "shR", "armL"],
    };
    static readonly Obj<string> SLOT_NAMES = new() { ["armR"] = "오른팔", ["armL"] = "왼팔", ["shR"] = "오른 어깨", ["shL"] = "왼 어깨", ["back"] = "등", ["hpR"] = "오른 허리", ["hpL"] = "왼 허리" };
    public static string freeSlot(IEnumerable<WeaponInst> weapons, string prefer)   // 없으면 null
    {
        HashSet<string> used = [.. weapons.Select((w) => w.slot)];
        return Array.Find(SLOT_ORDER[prefer] ?? SLOT_ORDER["arm"], (s) => !used.Contains(s) && Parts.SLOT_IDS.Contains(s));
    }
    public static List<Choice> rollChoices(Game game, string kind = "any", int n = 3) => throw new NotImplementedException();
    public static string cardImage(Game game, Choice c) => throw new NotImplementedException();
    public static InstallMode applyChoice(Game game, Choice c) => throw new NotImplementedException();
}
