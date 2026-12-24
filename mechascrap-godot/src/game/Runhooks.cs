// 런 규칙(위협 등급, 파일럿)과 런 통계(무기별 피해, 중간 보스 처치)를 다른 모듈 위에 덧씌운다.
//  rooms / enemies / pickups / player 파일은 고치지 않고 인스턴스 메서드를 감싸기만 한다.
//
//  game.mods (startRun 에서 progress.runMods 로 만든다. 격납고에서는 파일럿만 반영):
//    enemyHp, enemyDmg, density  rooms.scale() 결과에 곱함 → enemies.k 로 모든 적 체력/피해/물량에 반영
//    bossHp                      중간 보스/수호자/타이탄은 자기 체력 공식을 써서 따로 곱함 (enemyHp × bossHp)
//    extraMids                   전투 방마다 중간 보스 추가 수 (planMids)
//    roomTime                    전투 방 제한 시간 배율
//    noKits, healMul             수리 키트 드롭 금지, 모든 회복량 배율
//    stats { mul, add }          플레이어 능력치에 곱하고 더하는 값 (파일럿, 취약 프레임)
//  rooms.js / enemies.js 가 나중에 game.mods 를 직접 읽게 되면 여기서 해당 감싸기를 지우면 된다.
//
//  game.dmgSrc: 지금 피해를 주는 무기 id. 무기 호출을 감싸서 정하고, 남아서 나중에 터지는 것
//  (탄, 지뢰, 원반, 폭발)은 weapons.js / 여기서 src 를 찍어 둔다 → game.stats.byWeapon
//  game/runhooks.js 이식
namespace MechaScrap;

public static class Runhooks
{
    public static readonly RunMods NO_MODS = new();
    // 능력치에 파일럿/위협 배율 덧씌우기 (격납고 능력치 막대도 같이 쓴다)
    public static Stats applyStatMods(Stats st, StatMods m)
    {
        foreach (var (k, v) in m.mul) st[k] *= v;
        foreach (var (k, v) in m.add) st[k] += v;
        st.maxHp = Math.max(1, Math.round(st.maxHp));
        return st;
    }

    public static void installRunHooks(Game game)
    {
        var rooms = game.rooms; var en = game.enemies; var pickups = game.pickups; var p = game.player; var ws = game.weapons; var shots = game.shots;
        RunMods M() => game.mods ?? NO_MODS;
        void scaleHp(Enemy e, double k) { if (e != null && k != 1) { e.hp *= k; e.maxHp *= k; } }

        // ---- 위협 등급 ----
        { var orig = rooms.scale; rooms.scale = () => {
            var s = orig().copy(); var m = M();
            s.hp *= m.enemyHp; s.swarmHp *= m.enemyHp; s.dmg *= m.enemyDmg; s.dens *= m.density;
            return s;
        }; }
        { var orig = rooms.planMids; rooms.planMids = () => {
            var o = orig(); int n = M().extraMids;
            if (n != 0 && rooms.depth >= 1) foreach (var v in new[] { 0.22, 0.58 }.slice(0, n)) o.push(v);
            return o;
        }; }
        { var orig = rooms.enter; rooms.enter = (reward, entrySide, op, zone) => { orig(reward, entrySide, op, zone); if (rooms.duration > 0) rooms.duration *= M().roomTime; }; }
        { var orig = en.spawnMid; en.spawnMid = (kind, x, z) => { var m = orig(kind, x, z); scaleHp(m?.e, M().enemyHp); return m; }; }
        { var orig = en.spawnGuardian; en.spawnGuardian = (kind) => {
            orig(kind);
            double k = M().enemyHp * M().bossHp;
            for (int i = 0; i < en.list.Count; i++) { var e = en.list[i]; if (e.guard != null && e.guard == en.guardian) scaleHp(e, k); }
        }; }
        { var orig = en.spawnBoss; en.spawnBoss = (x, z) => { orig(x, z); scaleHp(en.boss, M().enemyHp * M().bossHp); }; }
        { var orig = pickups.drop; pickups.drop = (kind, x, z) => { if (!(kind == "kit" && M().noKits)) orig(kind, x, z); }; }
        { var orig = p.heal; p.heal = (v) => orig(v * M().healMul); }

        // ---- 파일럿 / 취약 프레임: 능력치를 다시 계산할 때마다 덧씌운다 ----
        { var orig = p.refreshStats; p.refreshStats = () => {
            double? prevMax = p.stats?.maxHp; double prevHp = p.hp;                // hp 는 stats 와 함께 정해진다 (Player.reset)
            orig();
            var st = applyStatMods(p.stats, M().stats);
            if (prevMax is double pm) p.hp = Math.min(st.maxHp, st.maxHp > pm ? prevHp + st.maxHp - pm : prevHp);
        }; }

        // ---- 런 통계: 실제로 깎은 체력을 무기별로 ----
        { var orig = en.hit; en.hit = (e, dmg, dirX, dirZ, knock, crit, quiet, noNum, launch, stun) => {
            double before = e.hp;
            orig(e, dmg, dirX, dirZ, knock, crit, quiet, noNum, launch, stun);
            double done = before - Math.max(0, e.hp); var S = game.stats;
            if (done > 0 && S?.byWeapon != null) { var k = !string.IsNullOrEmpty(game.dmgSrc) ? game.dmgSrc : "other"; S.byWeapon[k] = S.byWeapon[k] + done; }
        }; }
        { var orig = en.kill; en.kill = (e) => { if (!e.dead && MidBoss.MIDBOSS_TYPES[e.type] != null && game.stats != null) game.stats.mids++; orig(e); }; }

        // 피해 출처 정하기
        void @as(string src, Action fn) { var prev = game.dmgSrc; game.dmgSrc = src; try { fn(); } finally { game.dmgSrc = prev; } }
        string idOf(WeaponInst w) => w != null ? w.id : "fist";
        { var orig = ws.fire; ws.fire = (w, yaw, mul) => @as(idOf(w), () => orig(w, yaw, mul)); }
        { var orig = ws.slash; ws.slash = (w, k) => @as(idOf(w), () => orig(w, k)); }
        { var orig = ws.flame; ws.flame = (w, yaw, L, D, mz) => @as(idOf(w), () => orig(w, yaw, L, D, mz)); }
        { var orig = ws.whip; ws.whip = (w, yaw, L, D, dir) => @as(idOf(w), () => orig(w, yaw, L, D, dir)); }
        { var orig = ws.special; ws.special = () => @as(ws.primaryKind, orig); }
        { var orig = ws.updateBarrage; ws.updateBarrage = (dt) => @as(ws.primaryKind, () => orig(dt)); }
        { var orig = ws.updateBits; ws.updateBits = (dt) => @as("funnel", () => orig(dt)); }
        { var orig = ws.updateBurns; ws.updateBurns = (dt) => @as("flamer", () => orig(dt)); }
        { var orig = ws.updateWaves; ws.updateWaves = (dt) => @as("stomp", () => orig(dt)); }
        // updateOrbitals / Shots.update 는 안에서 대상마다 dmgSrc 를 바꾸므로 끝나면 되돌린다
        { var orig = ws.updateOrbitals; ws.updateOrbitals = (dt, live) => @as(null, () => orig(dt, live)); }
        { var orig = shots.update; shots.update = (dt) => @as(null, () => orig(dt)); }
        // 연쇄 폭발: 터뜨린 무기 이름을 폭발에 찍어 두고, 터질 때 출처별로 나눠서 처리
        { var orig = en.blast; en.blast = (x, z, r, dmg, hurtsPlayer, delay) => { int n = en.blasts.length; orig(x, z, r, dmg, hurtsPlayer, delay); if (en.blasts.length > n) en.blasts[^1].src = string.IsNullOrEmpty(game.dmgSrc) ? null : game.dmgSrc; }; }
        { var orig = en.updateBlasts; en.updateBlasts = (dt) => {
            var all = en.blasts; List<string> srcs = []; foreach (var b in all) if (!srcs.Contains(b.src)) srcs.Add(b.src);
            if (srcs.Count <= 1) { @as(all.Count > 0 ? all[0].src : null, () => orig(dt)); return; }
            List<Blast> rest = [];
            foreach (var s in srcs) { en.blasts = all.filter((b) => b.src == s); @as(s, () => orig(dt)); rest.AddRange(en.blasts); }
            en.blasts = rest;
        }; }
    }
}
