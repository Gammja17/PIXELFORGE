// 게임 본체: 상태 머신, 방 진행, 카메라, 히트스톱, 장착 연출, 오버레이
//
//  hangar → play ⇄ (levelup → install) → transition(다음 방) … → boss → victory
//                      ↘ dying → over

import { buildHangar } from './hangar.js';
import { Engine, Geometry, Mesh, Material, clamp, damp, v3 } from '../engine/index.js';
import { Fx } from './fx.js';
import { Shots, WeaponSystem, WEAPONS, weaponName, ARCS, ARC_FREE, slotArc } from './weapons.js';
import { Enemies, AFFIXES, FINAL_BOSSES } from './enemies.js';
import { Pickups } from './pickups.js';
import { installResume } from './resume.js';
import { installMobile } from './mobile.js';
import { Player } from './player.js';
import { rollChoices, applyChoice, freeSlot, cardImage, MAX_WEAPONS } from './upgrades.js';
import { MODULES, LEGS, FRAMES, HEADS, PAINTS } from './parts.js';
import { Rooms, RUN_ZONES, ZONES } from './rooms.js';
import { Installer } from './install.js';
import { Thumbs } from './icons.js';
import { Sound } from './sound.js';
import { Meta, PRICES } from './meta.js';
import { activeSets, canTranscend, SETS, TRANSCEND } from './sets.js';
import { EVOLUTIONS, MAX_LEVEL } from './weapons.js';
import { runMods } from './progress.js';
import { installRunHooks, NO_MODS } from './runhooks.js';
import { installTutorial } from './tutorial.js';
import { installArchetypes, ARCHETYPES, archUnlocked } from './archetypes.js';
import { installTelemetry } from './telemetry.js';
import { installPrologue } from './prologue.js';

const store = {
  get(k, d) { try { const v = localStorage.getItem('mechaforge.' + k); if (!v) return d; const q = JSON.parse(v); return d && typeof d === 'object' && (!q || typeof q !== 'object') ? d : q; } catch { return d; } }, // 깨진 값이면 기본값
  set(k, v) { try { localStorage.setItem('mechaforge.' + k, JSON.stringify(v)); } catch { /* 저장 불가 환경 */ } },
};
// 카드는 방마다 한 번쯤: 레벨 하나의 값이 예전의 두 배인 대신 경험치도 그만큼 든다 (upgrades.js CARD_STEP, 레벨 능력치 _lv)
const xpNeedFor = (L) => Math.floor(56 + (L - 1) * 92 + Math.pow(L - 1, 2) * 6);

export class Game {
  constructor(canvas, overlay, ui) {
    this.ui = ui;
    this.engine = new Engine(canvas, { lines: 360, pixelScale: store.get('dots', 0), stick: true }); // 도트 크기: 기본은 자동 (세로 약 360줄), 도트 버튼으로 고정
    this.scene = this.engine.scene;
    this.overlay = overlay;
    this.octx = overlay.getContext('2d');
    this.touch = matchMedia('(pointer: coarse)').matches;
    const st = this.engine.renderer.settings;
    Object.assign(st, { bloomStrength: 1.25, vignette: 0.32, clouds: false, shadowSize: 22, saturation: 1.15 });
    const cam = this.engine.camera;
    cam.yaw = Math.PI / 4; cam.pitch = 0.78; cam.distance = 60; cam.viewHeight = 9;
    this.scene.fog.near = cam.distance + 10; this.scene.fog.far = cam.distance + 45;

    this.fx = new Fx(this.scene);
    this.fx.camera = this.engine.camera;
    this.shots = new Shots(this);
    this.weapons = new WeaponSystem(this);
    this.rooms = new Rooms(this);
    this.enemies = new Enemies(this);
    this.pickups = new Pickups(this);
    this.player = new Player(this);
    this.installer = new Installer(this);
    this.sfx = new Sound();
    this.sfx.music('title');
    this.thumbs = new Thumbs(this.engine);
    this.buildHangarProps();

    this.time = 0;
    this.state = 'hangar';
    this.hitStopT = 0; this.slowT = 0;
    this.view = { hw: 10, hh: 10 };
    this.pendingLevels = 0;
    this.ctl = { attack: false, attackPressed: false, special: false, dash: false };
    this.btn = { attack: false, attackPressed: false, special: false, dash: false };
    this.meta = new Meta();
    this.mods = NO_MODS; // 위협 등급 + 파일럿 규칙 (startRun 에서 정함, runhooks.js 참고)
    installRunHooks(this);
    installArchetypes(this); // 기체 계열 규칙 (archetypes.js)
    installTutorial(this, store); // 첫 실행 튜토리얼 + 처음 겪는 일 팁 (tutorial.js)
    this.selection = { legs: 'walker', frame: 'standard', head: 'vfin', weapon: 'saber', paint: 'rx', ...store.get('loadout2', {}) };
    // 잠긴 부품이 선택돼 있으면 기본값으로
    for (const k of Object.keys(PRICES)) if (!this.meta.isUnlocked(k, this.selection[k])) this.selection[k] = Object.keys(PRICES[k])[0];
    for (const [k, T] of [['legs', LEGS], ['frame', FRAMES], ['head', HEADS], ['weapon', WEAPONS], ['paint', PAINTS]]) if (!T[this.selection[k]]) this.selection[k] = Object.keys(T)[0];
    if (!WEAPONS[this.selection.weapon].starter) this.selection.weapon = 'saber';
    this.best = store.get('best2', { depth: 0, win: false });
    if (!ARCHETYPES[this.selection.arch] || !archUnlocked(this, this.selection.arch)) this.selection.arch = 'striker';
    if (this.best.win) this.meta.migrateWin();
    this.setSelection(this.selection);
    this.hangarLighting();
    installPrologue(this, store); // 타이틀 뒤 자동 전투 + 첫 출격 오프닝 (prologue.js)
    this.engine.onUpdate = (dt) => this.update(dt);
    installResume(this, store); // 이어하기 (resume.js)
    installMobile(this); // 자동 공격, 진동, 뒤로 가기, 화면 꺼짐 (mobile.js)
    installTelemetry(this, store); // 플레이 기록, F3 성능 표시, ?bench=1, ?autotest=1 (telemetry.js). 맨 바깥에서 감싸도록 마지막에
  }

  // ---- 격납고 ----
  buildHangarProps() { this.hangar = buildHangar(this.scene); this.hangarLights = this.hangar.lights; }
  hangarLighting() {
    const sc = this.scene;
    sc.sun.direction = [0.4, 0.8, 0.5]; sc.sun.color = [1, 0.92, 0.85]; sc.sun.intensity = 0.65;
    sc.ambientSky = [0.3, 0.32, 0.45]; sc.ambientGround = [0.18, 0.16, 0.2]; sc.skyColor = sc.fog.color = [0.07, 0.07, 0.1];
  }

  // 격납고 선택 → 미리보기 메카
  // tryPaint: 아직 없는 도색을 입어만 본다 (저장하지 않고, 다음 setSelection 에서 원래 도색으로)
  setSelection(sel, tryPaint = null) {
    this.selection = { ...sel };
    store.set('loadout2', this.selection);
    const W = WEAPONS[sel.weapon];
    this.loadout = { legs: sel.legs, frame: sel.frame, head: sel.head, paint: tryPaint || sel.paint, weapons: [{ id: sel.weapon, slot: freeSlot([], W.prefer) }], modules: {} };
    // 계열 시작 장비
    this.arch = sel.arch || 'striker';
    for (const [kind, id] of ARCHETYPES[this.arch]?.kit || []) {
      if (kind === 'weapon' && !this.loadout.weapons.some((w) => w.id === id)) { const slot = freeSlot(this.loadout.weapons, WEAPONS[id].prefer); if (slot) this.loadout.weapons.push({ id, slot }); }
      if (kind === 'module') this.loadout.modules[id] = 1;
    }
    this.weapons.list = this.loadout.weapons.map((w) => ({ ...w, level: 1, cd: 0.4 }));
    this.player.reset(this.loadout);
    this.weapons.syncBits();
    this.player.buildFlash = 0.3;
    this.player.yaw = this.player.aimYaw = this.turn || 0.6;
  }

  // S: 이어하기로 되살릴 판 (resume.js). 없으면 새 판
  startRun(S = null) {
    this.mods = S ? S.mods : runMods(this.meta.threatSel, this.meta.pilot);
    this.setSelection(S ? { ...this.selection, ...S.selection } : this.selection);
    this.weapons.reset(); this.weapons.list = this.loadout.weapons.map((w) => ({ ...w, level: 1, cd: 0.4 }));
    this.time = 0;
    this.stats = { kills: 0, dealt: 0, taken: 0, bestCombo: 0, mids: 0, byWeapon: {} };
    this.seen = new Set(['mite', 'drone']); // 이번 런에 만난 적 (처음 만나면 소개 카드)
    this.combo = 0; this.comboT = 0;
    this.level = 1; this.xp = 0; this.xpNeed = xpNeedFor(1); this.pendingLevels = 0; this.pendingCrates = 0; this.cardT = -99; this.installT = -99; this.chips = 1 + this.mods.chips;
    this.enemies.clear(); this.shots.clear(); this.pickups.clear();
    this.hangar.show(false);
    this.player.mech.root.visible = true;
    this.rooms.newRun();
    if (S) this.restoreRun(S);
    else {
      this.rooms.enter('start', 'E');
      if (!this.trainingRun) this.rooms.enter('part', 'E'); // 빈 출격 지점은 건너뛰고 바로 첫 싸움 (훈련만 거기서 한다)
    }
    this.zoneMusic();
    this.player.invuln = 1.2;
    this.state = 'play';
    if (!S) this.archStart();
    this.fx.ring(this.player.x, 0.15, this.player.z, 4, [0.5, 0.9, 1], 0.5);
    this.ui.onStart();
  }

  toHangar() {
    this.state = 'hangar';
    this.enemies.clear(); this.shots.clear(); this.pickups.clear();
    this.rooms.clear();
    this.mods = NO_MODS;
    this.escorts = []; this.archUpdate?.(0);
    this.weapons.hideSwings(); this.weapons.hideOrbitals(); this.fx.clearMarks(); this.fx.debris = [];
    this.fx.extraLights = this.hangarLights;
    this.hangar.show(true);
    this.hangarLighting();
    this.player.mech.root.visible = true;
    this.setSelection(this.selection);
    this.sfx.music('title');
    this.ui.onHangar();
  }

  // ---- 방 이동 ----
  nextRoom(reward, entry, op = null, zone = null) {
    if (this.state !== 'play') return;
    this.state = 'transition';
    // 남은 경험치 결정은 자동 회수
    for (const q of this.pickups.gems) this.addXp(q.value);
    this.ui.fade(true);
    setTimeout(() => {
      this.enemies.clear(); this.shots.clear(); this.pickups.clear();
      this.rooms.enter(reward, entry, op, zone);
      this.zoneMusic();
      this.player.invuln = 0.8;
      this.state = 'play';
      this.ui.fade(false);
      const Z = ZONES[this.rooms.zone];
      this.ui.banner(this.rooms.reward === 'boss' ? `${FINAL_BOSSES[this.rooms.bossKind]?.short || '타이탄'}의 방` : `${Z.name} ${this.rooms.depth}/${this.rooms.last}`, this.rooms.reward === 'boss');
    }, 260);
  }

  zoneMusic() { const R = this.rooms; if (R.reward === 'boss') this.sfx.music('level2', 1.08); else this.sfx.music(...(ZONES[R.zone]?.music || ['level1'])); }

  // ---- 진행 ----
  // 능력치와 적 체력 계산에 쓰는 레벨 (레벨 하나 = 두 단계)
  get power() { return 1 + (this.level - 1) * 2; }
  addXp(v) {
    this.xp += v * this.player.stats.xpMul;
    while (this.xp >= this.xpNeed) {
      this.xp -= this.xpNeed;
      this.level++;
      this.pendingLevels++;
      this.xpNeed = xpNeedFor(this.level);
      this.player.ups._lv = this.power - 1; this.player.refreshStats();
    }
  }
  // 카드 3장 제시 (레벨업 / 부품 캐시 / 시스템 튜닝 / 작업장)
  offerCards(kind = 'any', title = null) {
    this.state = 'levelup';
    this.cardKind = kind; this.cardT = this.time;
    this.cardMul = kind === 'any' && this.pendingLevels > 1 ? 2 : 1; // 밀린 레벨 업은 한 번에 (upgrades.js)
    this.choices = rollChoices(this, kind);
    for (const c of this.choices) c.img = cardImage(this, c);
    this.fx.light([this.player.x, 2, this.player.z], [0.6, 0.9, 1], 5, 0.8, 0.5);
    this.sfx.play(kind === 'part' && title !== '레벨 업!' ? 'crate' : 'levelup'); this.sfx.duck(true);
    this.ui.levelUp(this.choices, title || (this.cardMul > 1 ? '레벨 업 ×2!' : `레벨 업! LV ${this.level - this.pendingLevels + 1}`));
  }
  pick(i) {
    if (this.state !== 'levelup' || !this.choices[i]) return;
    const c = this.choices[i];
    if (this.cardKind === 'level') this.pendingLevels -= Math.min(this.pendingLevels, this.cardMul || 1);
    this.ui.closeLevelUp();
    this.sfx.play(c.kind === 'evolve' ? 'evolve' : 'select'); this.sfx.duck(false);
    if (c.kind === 'evolve') this.ui.cutin('EVOLUTION', c.name, c.img, 'evo');
    const r = applyChoice(this, c);
    this.state = 'install';
    this.installer.start(r.mode, r.key, c.name);
  }
  // ---- 세트 각성 / 초월 검사 (부품 구성이 바뀔 때마다) ----
  refreshSets() {
    const p = this.player, lo = p.loadout, ws = this.weapons.list;
    const sets = activeSets(lo, ws), before = lo.sets || [];
    const gained = sets.filter((s) => !before.includes(s)), lost = before.filter((s) => !sets.includes(s));
    const tr = !lo.transcend && canTranscend(lo, ws);
    if (!gained.length && !lost.length && !tr) return;
    lo.sets = sets;
    if (tr) lo.transcend = true;
    p.rebuild(true);
    for (const s of gained) this.ui.cutin('SET AWAKEN', `세트 각성: ${SETS[s].name}`, null, 'evo');
    if (gained.length) { this.ui.banner(SETS[gained[0]].desc, false, 'i_star'); this.sfx.play('evolve'); }
    if (lost.length) this.ui.toast(`세트 해제: ${lost.map((s) => SETS[s].name).join(', ')}`, 'i_break');
    if (tr) {
      this.ui.cutin('TRANSCEND', TRANSCEND.name, null, 'od');
      setTimeout(() => this.ui.banner(TRANSCEND.desc, false, 'i_star'), gained.length * 1350 + 200);
      this.sfx.play('overdrive'); this.sfx.play('bigboom');
      this.slowMo(1.2);
      this.enemies.blast(p.x, p.z, 8, 200 * p.stats.dmgMul, false, 0.1);
      this.fx.ring(p.x, 0.15, p.z, 10, [1, 0.9, 0.5], 0.8);
      this.fx.light([p.x, 3, p.z], [1, 0.9, 0.6], 12, 2.5, 0.8);
      this.bigFlare([1, 0.9, 0.5]);
    }
    if (gained.length) this.bigFlare(SETS[gained[0]].color);
  }
  // 각성, 초월, 오버드라이브용 큰 섬광: 8갈래 섬광 + 육각 고리 3겹 + 사방 줄기
  bigFlare(col) {
    // 모으기(0.12초) → 한 번 번쩍 + 기둥으로 솟구침 → 고리 두 겹. 크기는 기체 주변으로 한정
    const p = this.player, fx = this.fx, C = [p.x, 1.4, p.z];
    fx.gather(C, 2.2, col, 26, 0.12);
    fx.after(0.12, () => {
      const C2 = [p.x, 1.4, p.z];
      fx.starPx(C2, 8, col, 1.6, 0.2, 0.39);
      fx.impact(C2, col, 1.2);
      fx.rise(p.x, p.z, 1.3, col, 34, [7, 12]);
      fx.ring(p.x, 0.12, p.z, 3.2, col, 0.24);
      fx.after(0.08, () => fx.ring(p.x, 0.12, p.z, 4.6, col, 0.3));
      fx.light(C2, col, 4, 1, 0.16);
      fx.addTrauma(0.3);
    });
  }

  // ---- 정비 드론 기지 (덱 관리): 부품 강화, 진화, 분해, 수리 ----
  openStation() {
    this.state = 'station';
    this.sfx.play('drone'); this.sfx.duck(true);
    this.ui.station(true);
  }
  closeStation() {
    if (this.state !== 'station') return;
    this.state = 'play'; this.sfx.duck(false);
    this.ui.station(false);
    this.refreshSets();
    this.player.invuln = Math.max(this.player.invuln, 0.8);
  }
  addChips(n, why) { this.chips = (this.chips || 0) + n; if (why) this.ui.toast(`+${n}`, 'i_gear'); }
  // 기지에서 할 수 있는 일 목록
  stationParts() {
    const lo = this.player.loadout, out = [];
    for (const w of this.weapons.list) {
      const W = WEAPONS[w.id], E = EVOLUTIONS[w.id];
      out.push({ kind: 'weapon', id: w.id, level: w.level, max: W.levels.length, evo: !!w.evo, name: w.evo ? E.name : W.name,
        canEvolve: !w.evo && E && w.level >= MAX_LEVEL && !!lo.modules[E.need], need: E?.need });
    }
    for (const [id, lv] of Object.entries(lo.modules)) if (lv) out.push({ kind: 'module', id, level: lv, max: MODULES[id].max, name: MODULES[id].name });
    return out;
  }
  stationAct(act, kind, id) {
    const p = this.player, lo = p.loadout;
    const cost = act === 'up' ? 1 : act === 'evo' ? 2 : act === 'repair' ? 1 : 0;
    if ((this.chips || 0) < cost) { this.sfx.play('hurt', { vol: 0.4 }); this.ui.toast('포인트 부족', 'i_gear'); return false; }
    this.chips -= cost;
    if (act === 'up' || act === 'evo') this.meta.count('stationUps');
    if (act === 'repair') { p.heal(p.stats.maxHp * 0.4); this.sfx.play('tune'); return true; }
    if (kind === 'weapon') {
      const w = this.weapons.get(id);
      if (act === 'up') w.level = Math.min(WEAPONS[id].levels.length, w.level + 1);
      else if (act === 'evo') w.evo = true;
      else if (act === 'scrap') { this.weapons.list = this.weapons.list.filter((q) => q !== w); this.addChips(w.level + (w.evo ? 2 : 0)); }
      lo.weapons = this.weapons.list.map((q) => ({ id: q.id, slot: q.slot, evo: q.evo }));
    } else {
      if (act === 'up') lo.modules[id] = Math.min(MODULES[id].max, lo.modules[id] + 1);
      else if (act === 'scrap') { this.addChips(lo.modules[id]); delete lo.modules[id]; }
    }
    p.rebuild(true); this.weapons.syncBits(); p.refreshStats();
    this.sfx.play(act === 'scrap' ? 'boom' : act === 'evo' ? 'evolve' : 'clank');
    this.fx.ring(p.x, 0.15, p.z, 2.4, act === 'scrap' ? [1, 0.5, 0.3] : [0.5, 0.9, 1], 0.3);
    return true;
  }

  // 노획 부품 줍기 → 무기/모듈로 장착 (이미 있으면 레벨 업, 못 달면 경험치로 분해)
  // 노획 부품을 장착할 수 있으면 카드 정보, 꽉 찼으면 null. pending: 바닥에 이미 떨어져 있는 같은 부품 수
  salvageChoice(kind, id, pending = 0) {
    const p = this.player, ws = this.weapons.list;
    if (kind === 'weapon') {
      const W = WEAPONS[id], own = ws.find((w) => w.id === id);
      if (own) return !own.evo && own.level + pending < W.levels.length ? { kind: 'weapon', id, level: own.level + 1, name: W.name } : null;
      const slot = freeSlot(ws, W.prefer);
      return !pending && slot && ws.length < MAX_WEAPONS ? { kind: 'weapon', id, level: 1, isNew: true, slot, name: W.name } : null;
    }
    const M = MODULES[id], lv = p.loadout.modules[id] || 0;
    return lv + pending < M.max ? { kind: 'module', id, level: lv + 1, isNew: !lv, name: M.name } : null;
  }
  salvageInstall(kind, id, from) {
    const p = this.player;
    const c = this.salvageChoice(kind, id);
    if (!c) { this.addXp(this.xpNeed * 0.35); p.heal(p.stats.maxHp * 0.15); this.ui.toast('자리 없음, 분해해서 경험치로', 'xp'); this.sfx.play('crate'); return; }
    const r = applyChoice(this, c);
    // 이미 가진 부품은 게임을 멈추지 않고 바로 용접한다. 새 부품의 장착 연출(멈춤)도 전투 중에는 40초에 한 번만
    if (!c.isNew || (this.rooms.phase === 'fight' && this.time - this.installT < 40)) {
      this.refreshSets(); this.sfx.play('tune');
      this.fx.ring(p.x, 0.15, p.z, 2.2, [1, 0.85, 0.35], 0.3); this.fx.starPx([p.x, 1.6, p.z], 5, [1, 0.85, 0.35], 0.9, 0.2, 0);
      this.ui.toast(c.isNew ? `노획: ${c.name}` : `${c.name} +1`, 'i_pick'); return;
    }
    this.installT = this.time;
    this.state = 'install';
    this.installer.start(r.mode, r.key, `${c.name}${c.isNew ? '' : ` Lv${c.level}`}`, { from });
    this.ui.toast(`노획: ${c.name}`, 'i_pick');
  }

  endInstall() {
    this.state = 'play';
    this.refreshSets();
    const p = this.player;
    // 숨 돌릴 틈: 주변 적을 밀어내고 잠깐 무적
    this.enemies.each(p.x, p.z, 4.5, (e) => { const dx = e.x - p.x, dz = e.z - p.z, d = Math.hypot(dx, dz) || 1; e.kx += (dx / d) * 14; e.kz += (dz / d) * 14; });
    p.invuln = Math.max(p.invuln, 0.8);
  }
  // 짧은 멈춤: 자잘한 건 0.5초에 한 번만 (계속 끊기는 느낌 방지)
  hitStop(t, force = false) {
    const now = this.engine.time;
    if (!force && t < 0.1 && now - (this.lastStop || -9) < 0.5) return;
    this.lastStop = now;
    this.hitStopT = Math.max(this.hitStopT, Math.min(t, 0.18));
  }
  slowMo(t) { this.slowT = Math.max(this.slowT, t); }

  // ---- 연속 처치 ----
  //  1.6초 안에 다음 처치가 이어지면 콤보 유지. 짧은 순간 대량 처치 → 잠깐 슬로모션
  onKill() {
    if (this.state !== 'play') return;
    this.combo = this.comboT > 0 ? this.combo + 1 : 1;
    this.comboT = 1.6;
    this.burst = (this.burst || 0) + 1;
    if (this.combo > (this.stats.bestCombo || 0)) this.stats.bestCombo = this.combo;
    for (const m of [50, 100, 200, 300, 500]) if (this.combo === m) { this.ui.comboMilestone(m); this.sfx.play('ready'); }
  }
  updateCombo(dt) {
    if (this.comboT > 0 && (this.comboT -= dt) <= 0) { this.ui.comboEnd(this.combo); this.combo = 0; }
    this.burstT = (this.burstT || 0) + dt;
    if (this.burstT > 0.3) {
      if (this.burst >= 25 && (this.slowCd || 0) <= 0) { this.slowMo(0.45); this.slowCd = 12; }
      this.burst = 0; this.burstT = 0;
    }
    this.slowCd = (this.slowCd || 0) - dt;
  }

  pause(v) {
    if (v && this.state === 'play') { this.state = 'paused'; this.ui.pause(true); }
    else if (!v && this.state === 'paused') { this.state = 'play'; this.ui.pause(false); }
  }

  gameOver() {
    if (this.state !== 'play') return;
    this.sfx.play('bigboom'); this.sfx.stopMusic(); setTimeout(() => this.sfx.play('lose'), 900);
    const p = this.player;
    this.state = 'dying';
    this.dyingT = 0;
    this.fx.explosion(p.x, 1.2, p.z, 2.4, { color: [0.6, 0.85, 1] });
    for (let i = 0; i < 10; i++) this.fx.chunk(p.x, 1.2, p.z, p.mech.paint.main, 9);
    p.mech.root.visible = false;
    for (const b of this.weapons.bits) b.mesh.visible = false;
    this.weapons.hideOrbitals();
    this.slowMo(1.6);
    this.saveBest(false);
  }
  victory() {
    this.state = 'victoryWait';
    this.sfx.play('win'); this.sfx.music('ending');
    this.slowMo(0.7);
    this.saveBest(true);
    setTimeout(() => { this.state = 'victory'; this.ui.result(this.resultData(true)); }, 3400); // 보스가 터지는 연출(enemies.updateWreck)이 끝난 뒤
  }
  saveBest(win) {
    const d = this.rooms.depth;
    if (win || d > this.best.depth) { this.best = { depth: Math.max(d, this.best.depth), win: win || this.best.win }; store.set('best2', this.best); }
  }
  resultData(win) {
    const lo = this.player.loadout, S = this.stats, m = this.mods, R = this.rooms;
    const run = this.meta.finishRun({
      win, kills: S.kills, depth: R.depth, rooms: win ? R.last + 1 : R.depth, level: this.level, combo: S.bestCombo || 0, mids: S.mids,
      evolved: this.weapons.list.some((w) => w.evo), transcend: !!lo.transcend, sel: this.selection, boss: R.bossKind,
      threat: m.threat, noKits: m.noKits, pilot: m.pilot, scrapMul: m.scrapMul,
    });
    // 무기별 피해 (실제로 깎은 체력) → 초당 피해
    const t = Math.max(1, this.time), total = Object.values(S.byWeapon).reduce((a, b) => a + b, 0) || 1;
    const srcName = (id) => this.srcName(id);
    return {
      scrap: run.gain, bonus: run.bonus, newBest: run.newBest, achieved: run.achieved, total: this.meta.scrap,
      threat: m.threat, bestThreat: this.meta.bestThreat, scrapMul: m.scrapMul, pilot: m.pilot, mids: S.mids,
      win, combo: S.bestCombo || 0, time: this.time, depth: R.depth, last: R.last, kills: S.kills, level: this.level, dealt: S.dealt, taken: S.taken,
      zone: ZONES[R.zone]?.name || '', bossName: FINAL_BOSSES[R.bossKind]?.short,
      dps: Object.entries(S.byWeapon).sort((a, b) => b[1] - a[1]).map(([id, dmg]) => ({ id, name: srcName(id), dmg, dps: dmg / t, share: dmg / total })),
      weapons: this.weapons.list.map((w) => w.evo ? weaponName(w) : `${weaponName(w)} Lv${w.level}`),
      modules: Object.entries(lo.modules).map(([k, v]) => `${MODULES[k].name} Lv${v}`),
    };
  }
  restart() { this.player.mech.root.visible = true; this.startRun(); }

  // ---- 매 프레임 ----
  update(dt) {
    const input = this.engine.input, p = this.player;
    // 조작 모으기 (키보드 + 마우스 + 화면 버튼)
    const b = this.btn;
    const ctl = this.ctl = {
      attack: input.down('j') || b.attack,
      attackPressed: input.pressed('j') || b.attackPressed,
      special: input.pressed('k') || b.special,
      dash: input.pressed('jump') || input.pressed('Shift') || b.dash,
      overdrive: input.pressed('l') || input.pressed('q') || b.overdrive,
      mode: input.pressed('e') || input.pressed('Tab') || b.mode,
    };
    b.attackPressed = b.special = b.dash = b.overdrive = b.mode = false;
    if (this.state === 'play' && ctl.mode) p.switchMode();
    this.frame = (this.frame || 0) + 1;
    if (this.state === 'play' && ctl.overdrive && p.overdrive()) { this.sfx.play('overdrive'); this.sfx.play('bigboom'); this.ui.cutin('OVERDRIVE', '오버드라이브', null, 'od'); this.bigFlare([1, 0.4, 0.75]); }

    if (input.pressed('Escape') || input.pressed('p')) this.pause(this.state === 'play');
    if (this.state === 'levelup') { for (const k of ['1', '2', '3']) if (input.pressed(k)) this.pick(Number(k) - 1); }
    if (this.state === 'hangar' && input.pressed('Enter')) this.ui.launch?.();
    if (this.state === 'install' && this.installer.t > 0.25 && (ctl.attackPressed || ctl.special || ctl.dash || input.pressed('Enter'))) this.installer.skip();

    let simDt = 0;
    if (this.state === 'play' || this.state === 'dying' || this.state === 'victoryWait') {
      if (this.hitStopT > 0) { this.hitStopT -= dt; simDt = 0; }
      else {
        let s = 1;
        if (this.slowT > 0) { this.slowT -= dt; s = this.slowT > 0.4 ? 0.3 : 0.3 + (0.4 - this.slowT) * 1.75; }
        simDt = dt * s;
      }
    }
    this.fx.timeScale = this.state === 'hangar' || this.state === 'install' ? 1 : dt > 0 ? simDt / dt : 0;

    if (simDt > 0) {
      if (this.state === 'play') { this.updateCombo(simDt); this.time += simDt; p.update(simDt, input, ctl); this.archUpdate(simDt); this.weapons.update(simDt, ctl); this.rooms.update(simDt); }
      if (this.state === 'victoryWait') { p.animate(simDt, 0); this.weapons.updateSmears(simDt); } // 휘두르던 자세를 풀고 선다
      this.enemies.update(simDt);
      this.shots.update(simDt);
      this.pickups.update(simDt);
    }
    if (this.state === 'install') { this.installer.update(dt); p.animate(dt, 0); this.weapons.updateBits(dt); this.weapons.updateOrbitals(dt, false); }
    if (this.state === 'dying') { this.dyingT += dt; if (this.dyingT > 1.8) { this.state = 'over'; this.ui.bossBar(0); this.ui.result(this.resultData(false)); } }
    // 전투 중에는 카드가 연달아 뜨지 않게 간격을 둔다 (방을 정리하면 밀린 카드를 바로 받는다)
    const calm = this.rooms.phase !== 'fight' || this.tutorial?.active || this.time - (this.cardT ?? -99) > 28;
    // 부품 상자는 싸움이 끝난 뒤, 방 보상과 겹치지 않을 때만 연다
    if (this.state === 'play' && calm && this.rooms.phase === 'exits' && this.pendingCrates > 0 && this.hitStopT <= 0) { this.pendingCrates--; this.offerCards('part', '정예 부품 노획'); this.cardKind = 'crate'; }
    if (this.state === 'play' && calm && this.pendingLevels > 0 && this.hitStopT <= 0) { this.cardKind = 'level'; this.offerCards('any'); this.cardKind = 'level'; }

    if (this.state === 'hangar') {
      // 직접 돌려 보기: 드래그(ui) 또는 ←/→, A/D. 손을 떼면 관성으로 조금 돌다 멈춘다
      if (this.turn == null) { this.turn = 0.6; this.turnVel = 0; }
      const kx = (input.down('ArrowRight') || input.down('d') ? 1 : 0) - (input.down('ArrowLeft') || input.down('a') ? 1 : 0);
      if (kx) this.turnVel = kx * 2.6;
      else if (!this.turnDrag) this.turnVel *= Math.pow(0.03, dt);
      if (!this.turnDrag) this.turn += this.turnVel * dt;
      p.x = 0; p.z = 0; p.yaw = this.turn; p.aimYaw = this.turn;
      p.buildFlash = Math.max(0, p.buildFlash - dt);
      p.animate(dt, 0);
      this.fx.extraLights = this.hangarLights;
      this.hangar.update(this.engine.time, dt, this.fx);
    }
    this.fx.update(simDt, dt);
    this.updateCamera(dt);
    this.drawOverlay();
    this.ui.frame(this);
  }

  updateCamera(dt) {
    const cam = this.engine.camera, c = this.engine.canvas, p = this.player;
    const w = c.clientWidth || 1, h = c.clientHeight || 1, short = Math.min(w, h);
    const hangar = this.state === 'hangar';
    const install = this.state === 'install';
    // 줌: 장착 연출이나 오버드라이브로는 바뀌지 않고, 레벨 성장에 따라 아주 천천히만 물러난다
    const worldShort = hangar ? (h > w ? 5.7 : 6.3) : clamp(short / 34, 13, 17) * (1 + (p.baseSize - 1) * 0.35) * (h < 480 && this.enemies.boss ? 1.14 : 1) * (this.attract ? 0.6 : 1); // 낮은 화면의 보스전은 조금 더 멀리
    const goal = worldShort * (h / short);
    cam.viewHeight = Math.abs(cam.viewHeight - goal) < 0.01 ? goal : damp(cam.viewHeight, goal, hangar ? 5 : 1.2, dt);
    const sinP = Math.sin(cam.pitch);
    this.view = { hw: (cam.viewHeight * (w / h)) / 2, hh: cam.viewHeight / 2 / sinP };
    const tr = this.fx.trauma * this.fx.trauma, amp = tr * 0.4;
    const ox = (Math.random() * 2 - 1) * amp, oy = (Math.random() * 2 - 1) * amp;
    const r = cam.right || [1, 0, 0], u = cam.up || [0, 1, 0];
    // 격납고: 메카를 판(왼쪽, 화면 폭의 hangarInset 만큼)이 가리지 않은 공간 가운데로
    const lift = hangar ? (h > w ? -cam.viewHeight * 0.435 : 0) : 0;
    const side = hangar && w > h ? cam.viewHeight * (w / h) * (this.hangarInset ?? 0.32) / 2 : 0;
    const ty = damp(cam.target[1], hangar ? 1.12 : install ? 1.2 : 0.8, 4, dt);
    // 전투: 벽에 붙으면 방 안쪽으로, 큰 적이 있으면 그쪽으로 화면을 조금 옮긴다 (기체는 화면 가운데 40% 안에 남는다)
    let lx = 0, lz = 0;
    const L = (this.camLead ||= [0, 0]), R = this.rooms;
    if (!hangar && !install && R) {
      const mx = R.hx * 0.3, mz = R.hz * 0.3;
      lx = (clamp(p.x, -mx, mx) - p.x) * 0.6; lz = (clamp(p.z, -mz, mz) - p.z) * 0.6;
      const big = this.enemies.boss || this.enemies.guardian;
      const bx = big?.x ?? big?.hx, bz = big?.z ?? big?.hz; // 샌드웜은 머리 위치
      if (big && !big.dead && bx !== undefined) { lx += (bx - p.x) * 0.22; lz += (bz - p.z) * 0.22; }
      // 화면 좌표로 바꿔 한도를 건다
      const fl = Math.hypot(r[0], r[2]) || 1, rx = r[0] / fl, rz = r[2] / fl;
      const sx = clamp(lx * rx + lz * rz, -this.view.hw * 0.35, this.view.hw * 0.35);
      let sy = clamp(-lx * rz + lz * rx, -this.view.hh * 0.35, this.view.hh * 0.35);
      // 위쪽(-)에 있는 큰 적의 머리가 상단 HUD 뒤로 들어가지 않게 그만큼 더 올린다
      if (big && !big.dead && bx !== undefined) {
        const up = (bx - p.x) * rz - (bz - p.z) * rx, tall = (big === this.enemies.boss ? 5 : 3) * Math.cos(cam.pitch);
        const free = cam.viewHeight * (0.5 - (h > w ? 170 : 90) / h);
        if (up > 0) sy = Math.max(-this.view.hh * 0.42, Math.min(sy, -(up * sinP + tall - free) / sinP));
      }
      if (this.attract) { const ax = w > h ? -this.view.hw * 0.2 : 0, ay = w > h ? 0 : this.view.hh * 0.2; lx = ax * rx - ay * rz; lz = ax * rz + ay * rx; } // 타이틀: 글자 옆(폰은 위)에 기체가 크게
      else { lx = sx * rx - sy * rz; lz = sx * rz + sy * rx; }
    }
    // 격납고로 돌아가거나 방을 건너뛰면 바로, 전투 중에는 천천히
    if (hangar || this.camRoom !== R?.depth) { this.camRoom = R?.depth; L[0] = lx; L[1] = lz; } else { L[0] = damp(L[0], lx, 2.2, dt); L[1] = damp(L[1], lz, 2.2, dt); }
    cam.target = [p.x + L[0] + r[0] * (ox - side) + u[0] * (oy + lift), ty + u[1] * oy, p.z + L[1] + r[2] * (ox - side) + u[2] * (oy + lift)];
  }

  // 월드 좌표 → 오버레이 캔버스 디바이스 픽셀
  project(pt) {
    const cam = this.engine.camera, c = this.engine.canvas;
    if (!cam.right || !cam.pixelWorld) return null;
    const d = v3.sub(pt, cam.target), s = this.engine.scale / cam.pixelWorld;
    const x = c.width / 2 + v3.dot(d, cam.right) * s, y = c.height / 2 - v3.dot(d, cam.up) * s;
    return [x, y];
  }
  drawOverlay() {
    const o = this.overlay, c = this.engine.canvas, ctx = this.octx;
    if (o.width !== c.width || o.height !== c.height) { o.width = c.width; o.height = c.height; }
    ctx.clearRect(0, 0, o.width, o.height);
    const px = Math.max(2, Math.round(2 * this.engine.dpr));
    this.pickups.drawLabels(ctx, (q) => this.project(q), px);
    if (this.state === 'play') this.drawEnemyBars(ctx, px);
    if (this.state === 'play' || this.state === 'dying') this.drawPlayerGauge(ctx, px);
    this.fx.drawNumbers(ctx, (q) => { const s = this.project(q); return s && s[0] > -50 && s[1] > -50 && s[0] < c.width + 50 && s[1] < c.height + 50 ? s : null; }, px);
  }

  srcName(id) { const w = this.weapons.get(id); return id === 'fist' ? '주먹' : id === 'other' ? '기타 (연쇄/세트)' : id === 'dash' ? '돌파 대시' : id === 'escort' ? '호위 드론' : id === 'counter' ? '반격 충격파' : w ? weaponName(w) : WEAPONS[id]?.name || id; }

  // 적 머리 위: 맞은 적은 체력 막대 (떼거리 제외), 정예는 항상 금색 막대 + 특성 이름
  drawEnemyBars(ctx, px) {
    const dpr = this.engine.dpr, u = Math.max(1, Math.round(dpr)), fs = 12 * Math.max(1, Math.round(px / 2)), now = this.time;
    ctx.font = `${fs}px Galmuri, sans-serif`; ctx.textBaseline = 'bottom'; ctx.textAlign = 'center';
    // 정예가 아닌 적은 방금 맞은 가까운 6기만 (떼로 몰려오는 종류는 빼고)
    const kin = this.enemies.kin || {}, P = this.player, near = [];
    const show = this.enemies.list.filter((e) => {
      if (e.dead || e.under || e.guard || e.T.mine || e.T.inert) return false;
      if (e.elite) return true;
      if (!e.T.swarm && kin[e.type] < 7 && e.hp < e.maxHp && now - (e.hitT || -9) < 2) near.push(e);
      return false;
    });
    const D = (e) => (e.x - P.x) ** 2 + (e.z - P.z) ** 2;
    for (const e of [...near.sort((a, b) => D(a) - D(b)).slice(0, 6), ...show]) {
      const s = this.project([e.x, (e.y || 0) + e.r * 2.3 + 0.5, e.z]);
      if (!s) continue;
      const W = Math.round((28 + Math.min(48, e.r * 30)) * dpr), H = Math.round((e.elite ? 7 : 5) * dpr), x0 = Math.round(s[0] - W / 2), y0 = Math.round(s[1]);
      const k = Math.max(0, e.hp / e.maxHp);
      ctx.fillStyle = '#05060a'; ctx.fillRect(x0 - u, y0 - u, W + 2 * u, H + 2 * u);
      ctx.fillStyle = '#3a1218'; ctx.fillRect(x0, y0, W, H);
      ctx.fillStyle = e.elite ? '#ffcf4a' : '#ff4a5e'; ctx.fillRect(x0, y0, Math.round(W * k), H);
      if (e.shield > 0) { ctx.fillStyle = '#7fd8ff'; ctx.fillRect(x0, y0 - 2 * u, Math.round(W * e.shield / e.shieldMax), u * 2); }
      if (e.elite && e.affixes?.length) {
        const txt = e.affixes.map((a) => AFFIXES[a]?.name).join(' ');
        ctx.fillStyle = '#05060a'; for (const [dx, dy] of [[-u, 0], [u, 0], [0, -u], [0, u * 2]]) ctx.fillText(txt, s[0] + dx, y0 - 3 * u + dy);
        ctx.fillStyle = '#ffd86a'; ctx.fillText(txt, s[0], y0 - 3 * u);
      }
    }
    ctx.textAlign = 'left';
  }

  // 기체 발밑 게이지: 체력 바 + 대시 칸 + 특수기, 그리고 탄이 가까우면 판정 코어
  drawPlayerGauge(ctx, px) {
    if (this.attract) return;
    const p = this.player, st = p.stats, dpr = this.engine.dpr, sz = p.size || 1;
    // 다리가 넓게 벌어진 기체는 앞발이 화면 아래로 나오므로 막대를 그만큼 카메라 쪽(+x, +z)으로 내린다
    const legR = ({ quad: 0.62, spider: 0.62, treads: 0.4, tankbase: 0.5, stomper: 0.3, rotor: 0.4 }[p.mech?.legs] || 0) * p.size, cf = this.engine.camera.forward, cl = Math.hypot(cf[0], cf[2]) || 1;
    const base = this.project([p.x - (cf[0] / cl) * legR * 1.4, 0, p.z - (cf[2] / cl) * legR * 1.4]);
    if (!base) return;
    // 사격 방향 표시: 어깨(전방), 등(후방) 무기가 있으면 발밑에 그 범위를 점선 호로. 쏠 준비가 되면 밝게
    const arcs = {};
    for (const w of this.weapons.list) {
      const W = WEAPONS[w.id];
      if ((W.prefer === 'arm' && w.slot.startsWith('arm')) || ARC_FREE.has(w.id)) continue;
      const a = slotArc(w.slot);
      if (a !== 'fwd' && a !== 'rear') continue;
      const ready = (w.cd || 0) <= 0.05;
      if (!arcs[a] || ready) arcs[a] = { c: W.color, ready };
    }
    for (const [a, q] of Object.entries(arcs)) {
      const half = ARCS[a].half, mid = p.yaw + (a === 'rear' ? Math.PI : 0), R = 3.4 * sz;
      ctx.beginPath();
      for (let t = -half; t <= half + 1e-6; t += half / 10) {
        const s = this.project([p.x + Math.sin(mid + t) * R, 0.05, p.z + Math.cos(mid + t) * R]);
        if (s) { if (t === -half) ctx.moveTo(s[0], s[1]); else ctx.lineTo(s[0], s[1]); }
      }
      ctx.setLineDash([4 * dpr, 4 * dpr]); ctx.lineWidth = Math.round(2 * dpr);
      ctx.strokeStyle = `rgba(${q.c.map((v) => Math.round(v * 255)).join(',')},${q.ready ? 0.85 : 0.3})`; ctx.stroke(); ctx.setLineDash([]);
    }
    const u = Math.round(dpr), W = Math.round(64 * dpr), H = Math.round(7 * dpr);
    const x0 = Math.round(base[0] - W / 2), y0 = Math.round(base[1] + 12 * dpr);
    const k = Math.max(0, p.hp / st.maxHp);
    this.lagHp = this.lagHp == null ? k : Math.max(k, this.lagHp - 0.6 / 60);
    // 바탕 + 지연 바(흰색) + 체력
    ctx.fillStyle = '#05060a'; ctx.fillRect(x0 - 2 * u, y0 - 2 * u, W + 4 * u, H + 4 * u);
    ctx.fillStyle = '#2a1018'; ctx.fillRect(x0, y0, W, H);
    ctx.fillStyle = '#fff2c2'; ctx.fillRect(x0, y0, Math.round(W * this.lagHp), H);
    ctx.fillStyle = k < 0.3 ? (Math.floor(this.engine.time * 8) % 2 ? '#ff2a48' : '#ff8a9a') : k < 0.6 ? '#ffb13d' : '#4dff88';
    ctx.fillRect(x0, y0, Math.round(W * k), H);
    ctx.fillStyle = 'rgba(255,255,255,.55)'; ctx.fillRect(x0, y0, Math.round(W * k), u);
    // 25 단위 눈금
    ctx.fillStyle = '#05060a';
    for (let v = 25; v < st.maxHp; v += 25) ctx.fillRect(x0 + Math.round(W * v / st.maxHp), y0, u, H);
    // 대시 칸
    const n = st.dashCharges, pw = Math.round(9 * dpr), ph = Math.round(3 * dpr), gy = y0 + H + 4 * u;
    for (let i = 0; i < n; i++) {
      const xx = x0 + i * (pw + 2 * u);
      ctx.fillStyle = '#05060a'; ctx.fillRect(xx - u, gy - u, pw + 2 * u, ph + 2 * u);
      const f = i < p.charges ? 1 : i === p.charges ? p.chargeT / st.dashCd : 0;
      ctx.fillStyle = '#5fe0ff'; ctx.fillRect(xx, gy, Math.round(pw * f), ph);
    }
    // 특수기 (오른쪽 정렬)
    const sk = 1 - Math.min(1, this.weapons.specialT / st.specialCd), sw = Math.round(24 * dpr);
    ctx.fillStyle = '#05060a'; ctx.fillRect(x0 + W - sw - u, gy - u, sw + 2 * u, ph + 2 * u);
    ctx.fillStyle = sk >= 1 ? '#ff6bc8' : '#8a3a6e'; ctx.fillRect(x0 + W - sw, gy, Math.round(sw * sk), ph);
    // 판정 코어: 적 탄이 가까울 때 또렷하게. 적 탄이 흰 심이라 하늘색으로 구분한다
    const dg = this.shots.danger || 0;
    this.shots.danger = Math.max(0, dg - 0.08);
    if (dg > 0.02) {
      const c = this.project([p.x, 0.9 * sz, p.z]);
      if (c) {
        const r = Math.max(3 * u, (p.hit / (this.engine.camera.pixelWorld || 0.05)) * this.engine.scale);
        ctx.globalAlpha = Math.min(1, dg * 1.6);
        ctx.fillStyle = '#05060a'; ctx.beginPath(); ctx.arc(c[0], c[1], r + 3 * u, 0, 6.29); ctx.fill();
        ctx.fillStyle = '#ffffff'; ctx.beginPath(); ctx.arc(c[0], c[1], r + 1.5 * u, 0, 6.29); ctx.fill();
        ctx.fillStyle = '#19d3ff'; ctx.beginPath(); ctx.arc(c[0], c[1], r, 0, 6.29); ctx.fill();
        ctx.globalAlpha = 1;
      }
    }
  }

  // 테스트/디버그용
  get debug() {
    const g = this;
    return {
      spawn(type, n = 10, d = 6) { for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2; const e = g.enemies.spawn(type, g.player.x + Math.cos(a) * d, g.player.z + Math.sin(a) * d); if (e) e.spawnT = 1; } },
      xp(v) { g.addXp(v); },
      cards(kind = 'part') { g.offerCards(kind, '테스트'); },
      room(reward = 'part', op = null) { g.nextRoom(reward, 'E', op); },
      clear() { for (const e of g.enemies.list) e.hp = 0, g.enemies.kill(e); g.enemies.list = []; g.enemies.pending = []; g.rooms.roomT = g.rooms.duration; },
      od() { g.player.od = 1; },
      level(n) { for (let i = 0; i < n; i++) g.addXp(g.xpNeed - g.xp + 0.01); },
      boss() { g.rooms.depth = g.rooms.last - 1; g.nextRoom('boss', 'E'); },
      guardian(depth = 1) { g.rooms.depth = depth; g.nextRoom('guardian', 'E'); },
      // 무기 바로 달기/올리기: weapon('saw', 5), weapon('saw', 'evo')
      weapon(id, lv = 1) {
        let w = g.weapons.get(id);
        if (!w) { const slot = freeSlot(g.weapons.list, WEAPONS[id].prefer); if (!slot) return 'no slot'; w = { id, level: 1, slot, cd: 0.3 }; g.weapons.list.push(w); }
        if (lv === 'evo') { w.level = MAX_LEVEL; w.evo = !!EVOLUTIONS[id]; } else w.level = Math.min(MAX_LEVEL, lv);
        g.player.loadout.weapons = g.weapons.list.map((q) => ({ id: q.id, slot: q.slot, evo: q.evo }));
        g.player.rebuild(true); g.weapons.syncBits();
        return w.slot;
      },
    };
  }
}

export function boot(canvas, overlay, ui) { return new Game(canvas, overlay, ui); }
