// 이어하기: 방에 들어설 때마다 판 상태를 저장하고, 앱이 꺼지거나 격납고로 나가도 그 방 처음부터 다시 시작한다
//  저장: store 'run' (localStorage 'mechaforge.run'). 지는 순간과 결과 정산 때 지운다. 새로 출격하면 덮어쓴다.
//  방 배치와 갈림길은 rooms.seed 로 정해지므로, 들어가기 직전의 방 상태(pre)와 enter 인자(args)만 있으면 같은 방이 나온다.
//  오프닝/타이틀(prologue.js), 훈련, 자동 테스트는 저장하지 않는다.
//  game/resume.js 이식
namespace MechaScrap;

// 방에 들어가기 직전의 Rooms 상태
public class SavedRooms { public int depth, seed; public bool shopped; public List<PathStep> path; public List<string> zones; public string lastLayout, lastSpecial, lastOp, bossKind, lastZone; }
// store 'run' 의 모양 (JSON 칸 이름 = 아래 이름. pre, args 와 나머지가 한 층에 있다)
public class SavedRun
{
    public double v; public SavedRooms pre; public string[] args; // args: rooms.enter 의 인자 [reward, entrySide, op, zone]
    public double time, xp, xpNeed; public int level, pendingLevels, pendingCrates, chips, escortKills; public bool rookieRun;
    public Selection selection; public RunMods mods; public RunStats stats; public List<string> seen; public int escorts;
    public Loadout loadout;                                       // legs, frame, head, paint, modules, sets, transcend 만
    public List<WeaponInst> weapons;                              // id, slot, level, evo 만
    public Ups ups; public double hp, od; public bool revived;
    public Obj<object> toJson() => throw new NotImplementedException();
    public static SavedRun from(object json) => throw new NotImplementedException();               // 모양이 틀리면 null (valid 검사 포함)
}
public class ResumeApi { public Func<SavedRun> load; public Action clear; public Func<bool> start; public Func<SavedRun, string> label; }   // label(null) = 저장된 판을 읽어서

public static class Resume
{
    public const double V = 1;                                    // 판 상태 형식. 바꾸면 올린다 (다른 버전의 저장은 버린다)
    // game.resume, game.restoreRun 을 붙인다
    public static void installResume(Game game, Store store) => throw new NotImplementedException();
}
