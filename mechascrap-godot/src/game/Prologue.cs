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
using static MechaScrap.Dom;
using static MechaScrap.Gamepad;
using static MechaScrap.Icons;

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
    static Element S(string id) => document.getElementById(id);   // 원본의 $

    // game.prologue 를 붙인다
    public static void installPrologue(Game game, Store store)
    {
        var g = game; var p = g.player; var en = g.enemies; var R = g.rooms;
        string demo = null; double t = 0, spawnT = 0, dashT = 0;
        var seen = store.nums("coach");
        // 예전부터 하던 사람(출격 기록이나 훈련 기록이 있음)에게는 오프닝도 조작 안내도 없다
        bool veteran() => (g.meta.data.life?.runs ?? 0) > 0 || store.truthy("tutorial") || store.truthy("prologue");
        if (veteran() && !store.truthy("coach")) { seen["move"] = 1; seen["hit"] = 1; seen["dash"] = 1; seen["sp"] = 1; }

        void set(string v) { demo = v; g.attract = v == "title"; document.body.classList.toggle("attract", v == "title"); document.body.classList.toggle("prologue", v != null); S("proskip").hidden = v != "solo"; }

        // ---- 무대: 넓은 방 하나, 완성형 기체, 끝없이 몰려오는 떼 ----
        void stage()
        {
            g.mods = Runhooks.NO_MODS; g.escorts = [];
            g.level = 7; g.xp = 0; g.xpNeed = 1e9; g.pendingLevels = g.pendingCrates = 0; g.cardT = g.installT = -99; g.chips = 0;
            g.time = 0; g.combo = g.comboT = 0;
            g.stats = new RunStats();
            g.seen = ["mite", "drone", "bomber", "tank", "brute", "titan"]; // 소개 카드는 띄우지 않는다
            en.clear(); g.shots.clear(); g.pickups.clear();
            g.arch = "striker";
            g.loadout = HERO(); g.loadout.weapons = g.loadout.weapons.map((w) => new WeaponInst { id = w.id, slot = w.slot, evo = w.evo });
            g.weapons.reset(); g.weapons.list = HERO().weapons; foreach (var w in g.weapons.list) w.cd = 0.4;
            p.reset(g.loadout); p.size = p.baseSize;
            g.weapons.syncBits();
            g.hangar.show(false);
            R.depth = 1; R.shopped = false; R.path = []; R.seed = 20260; R.zones = ["foundry", "foundry", "foundry"]; R.bossKind = "titan"; R.lastLayout = null; R.lastSpecial = null;
            var F = R.force; var was = (F.layout, F.special, F.noSpecial, F.zone, F.op);
            F.layout = "open"; F.special = null; F.noSpecial = true; F.zone = "foundry"; F.op = "survive";
            R.enter("part", "E");
            (F.layout, F.special, F.noSpecial, F.zone, F.op) = was;
            R.op = null; R.phase = "tut"; // 문도 물결도 없는 방
            p.x = p.z = 0; p.place(); p.mech.root.visible = true;
            g.state = "play"; t = spawnT = 0;
            for (int i = 0; i < 6; i++) wave(16, 0);
        }
        void wave(int n, double delay = 0.2)
        {
            double a = Math.random() * 6.28, r = 8 + Math.random() * 3; double L(double v, double h) => Math.max(2 - h, Math.min(h - 2, v));
            en.pack(Math.random() < 0.7 ? "mite" : "drone", L(p.x + Math.cos(a) * r, R.hx), L(p.z + Math.sin(a) * r, R.hz), n, 2.4, delay);
        }
        void feed(double dt)
        {
            double keep = (g.touch ? 0.6 : 1) * (demo == "title" ? 110 : 110 + Math.min(80, t * 5));
            if ((spawnT -= dt) > 0 || en.list.Count + en.pending.Count * 8 > keep) return;
            spawnT = 0.25; wave(18);
            if (demo == "solo" && t > 6 && en.list.reduce((n, e) => n + (e.type == "tank" ? 1 : 0), 0) < 3) { var s = R.spawnSpot(8); if (s != null) en.queue("tank", s[0], s[1]); }
            if (demo == "solo" && t > 11 && en.list.reduce((n, e) => n + (e.type == "brute" ? 1 : 0), 0) < 2) { var s = R.spawnSpot(8); if (s != null) en.queue("brute", s[0], s[1]); }
        }

        // ---- 타이틀 뒤 자동 조종: 가장 붐비는 쪽으로 파고들며 벤다 ----
        void drive(double dt)
        {
            double sx = 0, sz = 0, bd = 1e9; Enemy best = null;
            foreach (var e in en.list) { if (e.dead) continue; double dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz); if (d == 0) d = 1; if (d < bd) { bd = d; best = e; } sx += dx / (d * d + 4); sz += dz / (d * d + 4); }
            double a = Math.atan2(sx - p.x * 0.05, sz - p.z * 0.05) + Math.sin(g.time * 0.9) * 0.8;
            g.botAxis = best != null ? new() { x = Math.sin(a), z = Math.cos(a) } : new() { x = 0, z = 0 };
            g.btn.attack = bd < 7; if (g.frame != 0 && g.frame % 10 == 0) g.btn.attackPressed = true; // 원본은 첫 프레임에 g.frame 이 없다
            if ((dashT -= dt) <= 0 && bd < 9) { dashT = 1.9; g.btn.dash = true; }
            if (g.weapons.specialT <= 0 && bd < 4 && g.time > 3) g.btn.special = true;
            p.hp = p.stats.maxHp;
        }

        void title()
        {
            set("title"); stage(); g.engine.camera.viewHeight = 9;
            g.sfx.music("title");
            g.ui.onTitle();
        }
        // 타이틀의 '출격'
        void start()
        {
            if (demo != "title") return;
            if (g.resume.start()) return; // 하던 판이 있으면 이어서
            if (veteran()) { g.startRun(); return; }
            set("solo");
            g.botAxis = null; g.btn.attack = false; t = 0; p.hp = p.stats.maxHp;
            g.sfx.music("level1");
            g.ui.onStart(); S("view")?.focus();
        }
        // 타이탄이 떨어진다: 표식 → 착지하는 순간 기체가 박살
        void crash()
        {
            demo = "fall"; t = 0; S("proskip").hidden = true;
            g.ui.banner("머리 위!", true, "i_warn");
            en.k = R.scale().copy();
            en.spawnBoss(p.x, p.z);
            document.body.classList.remove("bossing");
            g.slowMo(0.9);
        }
        void smash()
        {
            demo = "crash"; t = 0;
            var B = en.boss; var fx = g.fx;
            g.sfx.play("bigboom"); g.sfx.play("boom"); g.sfx.stopMusic();
            fx.explosion(p.x, 1.2, p.z, 3, color: [0.6, 0.85, 1]); fx.addTrauma(1);
            fx.ring(p.x, 0.15, p.z, 9, [1, 0.85, 0.6], 0.6);
            for (int i = 0; i < 16; i++) fx.chunk(p.x, 1.2, p.z, i % 3 != 0 ? p.mech.paint.main : p.mech.paint.sub, 11);
            p.mech.root.visible = false;
            foreach (var b in g.weapons.bits) b.mesh.visible = false;
            g.weapons.hideOrbitals();
            if (B != null) { B.st = -9; } // 내려앉은 채로 버틴다
            g.state = "victoryWait"; // 적과 파편은 움직이고, 조작과 규칙은 멈춘 상태
            g.ui.bossBar(0);
            g.hitStop(0.18, true); g.slowMo(1.8);
        }
        // 설명서 한 장: 남은 건 기본 기체뿐
        void story()
        {
            demo = "story"; g.state = "victoryWait"; g.btn.attack = false; store.set("prologue", 1); store.set("tutorial", 1);
            var el = S("story"); var sel = g.selection;
            var img = g.thumbs.get("story", () => Parts.buildMech(new() { legs = sel.legs, frame = sel.frame, head = sel.head, paint = sel.paint, weapons = [new() { id = sel.weapon, slot = "armR" }], modules = new() }).root, size: 220, dots: 74, yaw: 0.6);
            el.innerHTML = $"<img class=\"px-img\" alt=\"\" src=\"{img}\"><b>남은 건 이 기체뿐.</b><p>적의 부품을 뜯어서 다시 강해지자</p><button type=\"button\" class=\"btn primary\" id=\"storygo\">출격</button>";
            el.hidden = false;
            foreach (var id in (string[])["hud", "pad", "skills", "rack", "banner"]) S(id).hidden = true;
            S("storygo").addEventListener("click", leave);
            setTimeout(() => S("storygo")?.focus(preventScroll: true, focusVisible: false), 60);
        }
        void leave() { if (demo != null) g.startRun(); }
        S("proskip").addEventListener("click", () => { if (demo == "solo") story(); });

        // ---- 조작 안내 줄 ----
        List<(string k, string name, string[] keys, string touch, Func<bool> ok)> KEYS = [
            ("move", "이동", ["WASD"], "왼쪽을 끌어서 이동", () => p.moveMag > 0.3 && g.botAxis == null),
            ("hit", "공격", ["i_mouseL", "J"], "빨간 단추로 공격", () => g.ctl?.attack == true && g.stats?.kills > 2),
            ("dash", "대시", ["SPACE"], "화살표 단추로 대시", () => p.dashT > 0 && g.botAxis == null),
            ("sp", "특수기", ["i_mouseR", "K"], "폭발 단추로 특수기", () => g.ctl?.special == true),
        ];
        Obj<string> PAD = new() { ["move"] = "L", ["hit"] = PAD_KEY["J"] ?? "X", ["dash"] = PAD_KEY["Space"] ?? "A", ["sp"] = PAD_KEY["K"] ?? "B" };
        Obj<string> BTN = new() { ["hit"] = "atkbtn", ["dash"] = "dashbtn", ["sp"] = "spbtn" };
        string drawn = "";
        void coach()
        {
            var el = S("coach"); bool on = g.state == "play" && !g.attract && demo != "fall" && g.tutorial?.active != true && !KEYS.every((q) => seen[q.k] != 0);
            if (el.hidden == on) el.hidden = !on;
            if (!on) { if (drawn != "") { foreach (var id in BTN.values) S(id).classList.remove("tut-glow"); drawn = ""; } return; }
            bool ch = false;
            foreach (var (k, _, _, _, ok) in KEYS) if (seen[k] == 0 && ok()) { seen[k] = 1; ch = true; }
            if (g.autoAtk) seen["hit"] = 1; // 자동 공격이면 가르칠 게 없다
            if (ch) { store.set("coach", seen); g.sfx.play("ready", vol: 0.5); }
            bool pad = g.pad?.on == true;
            // 폰: 아직 안 해 본 것 하나만 크게 + 그 단추를 반짝인다
            if (g.touch && !pad)
            {
                var q = KEYS.find((q) => seen[q.k] == 0); // 없으면 칸이 모두 null
                if (drawn == (q.k ?? "")) return;
                drawn = q.k ?? ""; el.textContent = q.touch ?? "";
                foreach (var (k, id) in BTN) S(id).classList.toggle("tut-glow", k == drawn);
                return;
            }
            var key = KEYS.map((q) => seen[q.k] != 0 ? 1 : 0).join("") + (pad ? "p" : "");
            if (key == drawn) return;
            drawn = key;
            string one(string k) => k.startsWith("i_") ? $"<img class=\"px-img\" alt=\"\" src=\"{pixURL(k, 2)}\">" : $"<kbd>{k}</kbd>";
            el.innerHTML = KEYS.map((q) => $"<span class=\"{(seen[q.k] != 0 ? "ok" : "")}\">{(pad ? one(PAD[q.k]) : q.keys.map(one).join(""))}{q.name}</span>").join("");
        }

        // ---- 게임에 걸기: 데모 중에는 기록과 보상이 없다 ----
        { var orig = g.addXp; g.addXp = (v) => { if (demo == null) orig(v); }; }
        { var orig = g.pickups.gem; g.pickups.gem = (x, z, v) => { if (demo == null) orig(x, z, v); }; }
        { var orig = g.pickups.drop; g.pickups.drop = (kind, x, z) => { if (demo == null) orig(kind, x, z); }; }
        { var orig = g.pickups.salvage; g.pickups.salvage = (kind, id, x, z, src, big) => demo == null && orig(kind, id, x, z, src, big); }
        { var orig = R.scale; R.scale = () => { var k = orig(); if (demo == null) return k; k = k.copy(); k.swarmHp *= 5; k.hp *= 2; return k; }; } // 한 방에 다 사라지면 떼거리로 안 보인다
        { var orig = g.pause; g.pause = (v) => { if (demo == null || demo == "solo" || !v) orig(v); }; }
        { var orig = g.sfx.play; g.sfx.play = (name, vol, pitch, jitter) => { if (demo != "title" || name == "select" || name == "click" || name == "hover") orig(name, vol, pitch, jitter); }; }
        {
            var orig = p.hurt; p.hurt = (dmg, dx, dz) =>
            {
                if (demo == "title" || demo == "fall") return false;
                bool r = orig(dmg, dx, dz);
                if (demo != null) p.hp = Math.max(p.hp, p.stats.maxHp * 0.4);
                return r;
            };
        }
        { var orig = g.fx.number; g.fx.number = (pos, value, color, big, key, pin) => { if (demo != "title") orig(pos, value, color, big, key, pin); }; }
        { var orig = g.gameOver; g.gameOver = () => { if (demo != null) p.hp = p.stats.maxHp * 0.4; else orig(); }; }
        void quit() { if (demo != null) { set(null); g.botAxis = null; g.btn.attack = false; S("story").hidden = true; en.clear(); g.slowT = 0; } }
        { var orig = g.startRun; g.startRun = (S) => { bool first = demo != null && !veteran(); quit(); if (first) store.set("prologue", 1); orig(S); }; }
        { var orig = g.toHangar; g.toHangar = () => { quit(); orig(); }; }
        {
            var orig = g.update; g.update = (dt) =>
            {
                if (demo == "title") { drive(dt); if (g.engine.input.pressed("Enter") && document.activeElement?.tagName != "BUTTON") { start(); return; } }
                if (demo == "fall") { g.botAxis = new() { x = 0, z = 0 }; g.btn.attack = false; }
                orig(dt);
                coach();
                if (demo == null) return;
                if (g.state == "play" || g.state == "victoryWait") t += dt;
                if ((demo == "title" || demo == "solo") && g.state == "play") feed(dt);
                if (demo == "solo" && g.state == "play" && t > SOLO) crash();
                else if (demo == "fall") { document.body.classList.remove("bossing"); if (en.boss == null || en.boss.state != "drop" || t > 4) smash(); }
                else if (demo == "crash" && t > 2.6) story();
            };
        }

        g.prologue = new PrologueApi { title = title, start = start, skip = () => { if (demo == "solo") story(); }, getState = () => demo, getT = () => t, setT = (v) => t = v };
    }
}
