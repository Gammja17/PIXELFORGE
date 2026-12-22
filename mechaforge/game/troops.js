// 역할이 뚜렷한 일반 적 (enemies.js 의 ENEMY_TYPES 에 합쳐진다)
//  ai(en, e, c): 매 프레임 이동/공격. c = { dx, dz, d, mx, mz, sp, dt, depth, p, g } 를 고쳐서 이동을 정한다.
//                true 를 돌려주면 이번 프레임에 죽었다는 뜻 (나머지 처리 생략).
//
//  저격 기체 (sniper): 멀리서 멈춰 조준선 (따라오다 고정) → 관통 레이저 한 방. 옆으로 빠지면 피한다
//  방패 기체 (shield): 정면 방패가 피해를 대부분 막는다. 천천히 돌므로 옆/뒤로 돌아가서 친다
//  그림자 암살기 (assassin): 사라졌다가 플레이어 등 뒤에 표식 → 나타나서 베기 돌진
//  분열 기체 (splitter): 부서지면 작은 조각 3개로 갈라진다
//  수리 드론 (medic): 다친 적에게 수리 빔. 플레이어를 피해 다닌다 (먼저 잡을 것)
//  지뢰 부설기 (miner): 맴돌며 지뢰를 깐다. 지뢰는 쏘면 터지고 (주변 적도 피해), 밟으면 플레이어가 다친다
//  돌격 기체 (charger): 바닥에 돌진 경로 예고 → 직선 돌진. 벽에 부딪히면 기절
//  톱날 바퀴 (buzzer): 벽에서 세 번 튕기는 질주 / 방사포차 (rocketeer): 앞길에 줄지어 떨어지는 로켓 / 갑주충 (roller): 말면 단단, 뒤집히면 약점

import { laserHits } from './midbosses.js';

const TAU = Math.PI * 2, R = Math.random;
const angDiff = (a, b) => ((a - b + Math.PI * 3) % TAU) - Math.PI;
const turnTo = (yaw, want, k) => yaw + Math.max(-k, Math.min(k, angDiff(want, yaw)));


// 거리 유지 + 옆걸음 (가까우면 물러나고 멀면 다가간다)
function orbit(c, e, near, far, side = 0.6) {
  const s = Math.sin(c.g.time * 0.6 + e.seed * 3) > 0 ? 1 : -1, f = c.d > far ? 1 : c.d < near ? -1 : 0;
  c.mx = (c.dx / c.d) * f + (c.dz / c.d) * s * side; c.mz = (c.dz / c.d) * f - (c.dx / c.d) * s * side;
}
const puff = (fx, x, y, z, col) => { for (let i = 0; i < 8; i++) fx.trail.emit({ position: [x + (R() - 0.5) * 0.8, y + R(), z + (R() - 0.5) * 0.8], velocity: [(R() - 0.5) * 3, 1 + R() * 2, (R() - 0.5) * 3], life: 0.4, size: 3, sizeEnd: 0.5, color: col, colorEnd: [0.2, 0.1, 0.3], emissive: 1, gravity: 0 }); };

export const TROOP_TYPES = {
  // 톱날 바퀴: 경로를 예고한 뒤 벽에서 세 번 튕기며 질주한다. 튕긴 다음 방향도 선으로 보여 준다
  buzzer: {
    name: '톱날 바퀴', hp: 34, speed: 3.2, r: 0.5, dmg: 13, xp: 3, mass: 1.6, fly: 0, cap: 14, boom: 0.8,
    ai(en, e, c) {
      const g = c.g, fx = g.fx, toP = Math.atan2(c.dx, c.dz), RUN = 13;
      if (e.state === 'walk') {
        orbit(c, e, 5, 9, 0.9); e.yaw = turnTo(e.yaw, Math.atan2(c.mx, c.mz), 7 * c.dt);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 13 && e.spawnT > 1) { e.state = 'wind'; e.st = 0; }
      } else if (e.state === 'wind') {
        c.sp = 0;
        if (e.st < 0.45) e.yaw = turnTo(e.yaw, toP, 8 * c.dt);
        en.hazards.line(e.x, e.z, e.yaw, 12 * Math.min(1, e.st / 0.5), 0.5, [1, 0.6, 0.2], 0.35);
        if (R() < 0.6) fx.sparks.emit({ position: [e.x, 0.1, e.z], velocity: [-Math.sin(e.yaw) * 5 + (R() - 0.5) * 3, 2 + R() * 2, -Math.cos(e.yaw) * 5 + (R() - 0.5) * 3], life: 0.25, size: 2, sizeEnd: 0.5, color: [1, 0.8, 0.4], colorEnd: [1, 0.3, 0.1], emissive: 1 });
        if (e.st > 0.7) { e.state = 'charge'; e.st = 0; e.hops = 0; e.cx = Math.sin(e.yaw); e.cz = Math.cos(e.yaw); e.lx = e.x - e.cx; e.lz = e.z - e.cz; g.sfx.play('dash', { vol: 0.5, pitch: 1.3 }); }
      } else if (e.state === 'charge') {
        c.mx = e.cx; c.mz = e.cz; c.sp = RUN; e.yaw = Math.atan2(e.cx, e.cz);
        if (R() < 0.7) fx.sparks.emit({ position: [e.x - e.cx * 0.4, 0.08, e.z - e.cz * 0.4], velocity: [-e.cx * 4 + (R() - 0.5) * 3, 1.5 + R() * 2, -e.cz * 4 + (R() - 0.5) * 3], life: 0.22, size: 2, sizeEnd: 0.5, color: [1, 0.85, 0.5], colorEnd: [1, 0.3, 0.1], emissive: 1 });
        // 막힌 축을 찾아 그 방향만 뒤집는다
        const mx = e.x - e.lx, mz = e.z - e.lz, want = RUN * c.dt; e.lx = e.x; e.lz = e.z;
        if (e.st > 0.08 && Math.hypot(mx, mz) < want * 0.72) {
          if (Math.abs(mx) < Math.abs(e.cx) * want * 0.6) e.cx *= -1;
          if (Math.abs(mz) < Math.abs(e.cz) * want * 0.6) e.cz *= -1;
          e.hops++; e.st = 0; fx.hitSpark([e.x, 0.4, e.z], [1, 0.8, 0.4], 8); g.sfx.play('tink', { vol: 0.5, pitch: 0.8 });
          if (e.hops > 3) { e.state = 'rest'; e.stun = 1.1; e.stunT = 1; }
        } else if (e.st > 1.1) { e.state = 'rest'; e.st = 0; }
      } else { c.sp = 0; if (e.st > 0.9) { e.state = 'walk'; e.st = 0; e.cd = 2.6 + R() * 1.6; } }
    },
  },
  // 방사포차: 멀리서 로켓 다섯 발을 하늘로 쏜다. 플레이어가 가는 길을 따라 표식이 줄지어 떨어진다
  rocketeer: {
    name: '방사포차', hp: 52, speed: 2.4, r: 0.8, dmg: 13, xp: 5, mass: 3, fly: 0, cap: 8, boom: 1.1, calm: true,
    ai(en, e, c) {
      const g = c.g, p = c.p, fx = g.fx;
      if (e.state === 'walk') {
        orbit(c, e, 9, 14, 0.8); e.yaw = turnTo(e.yaw, Math.atan2(c.mx, c.mz), 2.6 * c.dt); c.mx = Math.sin(e.yaw); c.mz = Math.cos(e.yaw);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 18 && e.spawnT > 1) { e.state = 'fire'; e.st = 0; e.shots = 0; }
      } else if (e.state === 'fire') {
        c.sp = 0; e.charging = true; e.yaw = turnTo(e.yaw, Math.atan2(c.dx, c.dz), 3 * c.dt);
        if (e.st > 0.55 + e.shots * 0.16 && e.shots < 5) {
          const n = e.shots++, sx = Math.sin(e.yaw), sz = Math.cos(e.yaw), sp = Math.hypot(p.vx, p.vz) || 1, lead = 0.4 + n * 0.32;
          fx.muzzle([e.x + sx * 0.2, 1.5, e.z + sz * 0.2], [sx * 0.5, 0.85, sz * 0.5], [1, 0.6, 0.3], 1.4);
          for (let i = 0; i < 6; i++) fx.trail.emit({ position: [e.x + sx * 0.2, 1.4 + i * 0.35, e.z + sz * 0.2], velocity: [sx * 3, 9 + i * 1.6, sz * 3], life: 0.35, size: 4, sizeEnd: 1, color: [1, 0.8, 0.5], colorEnd: [0.4, 0.3, 0.3], emissive: 0.8 });
          // 가만히 있으면 주위에 흩어지고, 움직이면 앞길에 줄지어 떨어진다
          const still = sp < 1.5, a = R() * TAU, k = still ? 0.6 + n * 0.55 : 0;
          en.strike(p.x + (still ? Math.sin(a) * k : (p.vx / sp) * lead * 5), p.z + (still ? Math.cos(a) * k : (p.vz / sp) * lead * 5), 1.35, 1.05, e.T.dmg, 0);
          g.sfx.play('missile', { vol: 0.4 });
        }
        if (e.st > 1.7) { e.state = 'walk'; e.st = 0; e.charging = false; e.cd = 4.4 + R() * 2; }
      }
    },
  },
  // 갑주충: 등껍질이 단단하다. 몸을 말고 굴러와 들이받은 뒤 뒤집혀 속살을 드러낸다
  roller: {
    name: '갑주충', hp: 70, speed: 2.5, r: 0.7, dmg: 15, xp: 4, mass: 3, fly: 0, cap: 10, boom: 1.0,
    ai(en, e, c) {
      const g = c.g, fx = g.fx, toP = Math.atan2(c.dx, c.dz);
      e.plate = e.state === 'wind' || e.state === 'charge';                   // 말고 있을 때는 거의 안 들어간다 (enemies.hit)
      if (e.state === 'walk') {
        e.rx = (e.rx || 0) * 0.8; e.exposed = false; e.yaw = turnTo(e.yaw, toP, 3.4 * c.dt); e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 11 && e.spawnT > 1) { e.state = 'wind'; e.st = 0; e.rx = 0; }
      } else if (e.state === 'wind') {
        c.sp = 0; e.yaw = turnTo(e.yaw, toP, 4 * c.dt); e.rx = (e.rx || 0) + c.dt * 14 * e.st;
        if (R() < 0.5) fx.dust(e.x, e.z, 1);
        if (e.st > 0.8) { e.state = 'charge'; e.st = 0; e.cx = Math.sin(e.yaw); e.cz = Math.cos(e.yaw); e.lx = e.x - 1; e.lz = e.z; g.sfx.play('dash', { vol: 0.5, pitch: 0.7 }); }
      } else if (e.state === 'charge') {
        // 구르면서 조금씩 따라온다
        const a = turnTo(Math.atan2(e.cx, e.cz), toP, 0.9 * c.dt); e.cx = Math.sin(a); e.cz = Math.cos(a); e.yaw = a;
        c.mx = e.cx; c.mz = e.cz; c.sp = 9.5; e.rx = (e.rx || 0) + c.dt * 15;
        if (R() < 0.5) fx.dust(e.x, e.z, 1);
        const moved = Math.hypot(e.x - e.lx, e.z - e.lz); e.lx = e.x; e.lz = e.z;
        const wall = e.st > 0.15 && moved < 9.5 * c.dt * 0.3;
        if (wall || e.st > 1.6) { e.state = 'rest'; e.st = 0; e.rx = Math.PI; if (wall) { fx.explosion(e.x, 0.4, e.z, 0.5, { color: [0.6, 0.9, 1], scorch: false }); g.sfx.play('clank', { vol: 0.7 }); fx.addTrauma(0.1); } }
      } else {
        // 뒤집힘: 다리를 버둥거린다. 피해를 더 받는다
        c.sp = 0; e.exposed = true; e.rx = Math.PI + Math.sin(e.st * 16) * 0.16;
        if (e.st > 1.7) { e.state = 'walk'; e.st = 0; e.rx = 0; e.cd = 2.6 + R() * 1.4; }
      }
    },
  },
  sniper: {
    name: '저격 기체', hp: 30, speed: 2.7, r: 0.55, dmg: 20, xp: 3, mass: 1.4, fly: 0, cap: 6, boom: 0.8, shoots: true, calm: true,
    ai(en, e, c) {
      const H = en.hazards, p = c.p, L = 22, toP = Math.atan2(c.dx, c.dz);
      if (e.state === 'walk') {
        orbit(c, e, 10, 15, 0.5);
        e.yaw = turnTo(e.yaw, toP, 4 * c.dt);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 20 && e.spawnT > 1) { e.state = 'aim'; e.st = 0; }
      } else if (e.state === 'aim') {
        // 조준선: 0.95초까지 천천히 따라오다 고정 → 깜빡임 → 발사
        c.sp = 0; e.charging = true;
        const lock = e.st > 0.95, k = Math.min(1, e.st / 1.35);
        if (!lock) e.yaw = turnTo(e.yaw, toP, 2.4 * c.dt);
        H.line(e.x, e.z, e.yaw, L, 0.05 + k * 0.12, lock ? [1, 1, 1] : [1, 0.2, 0.3], lock ? 0.5 + 0.4 * Math.sin(e.st * 50) : 0.2 + 0.35 * k, 0.82, 0.05);
        if (e.st > 1.35) {
          e.state = 'fire'; e.st = 0;
          const sx = Math.sin(e.yaw), sz = Math.cos(e.yaw);
          if (laserHits(p.x, p.z, e.x, e.z, e.yaw, L, 0.3 + p.r * 0.6)) p.hurt(e.T.dmg * (e.elite ? 1.5 : 1) * en.k.dmg, sx, sz);
          c.g.fx.muzzle([e.x + sx * 1.6, 0.82, e.z + sz * 1.6], [sx, 0, sz], [1, 0.4, 0.5], 2);
          c.g.sfx.play('beam', { vol: 0.5 });
          e.kx -= sx * 4; e.kz -= sz * 4;
        }
      } else {
        c.sp = 0;
        H.laser(e.x, e.z, e.yaw, L, 0.45, true, e.st);
        if (e.st > 0.18) { e.state = 'walk'; e.st = 0; e.cd = 3.4 + R() * 1.6; e.charging = false; }
      }
    },
  },
  shield: {
    name: '방패 기체', hp: 70, speed: 2.1, r: 0.75, dmg: 12, xp: 4, mass: 4, fly: 0, cap: 24, boom: 1.0, shield: true,
    ai(en, e, c) {
      const toP = Math.atan2(c.dx, c.dz);
      if (e.state === 'walk') {
        // 천천히 돈다 → 옆으로 돌아가면 방패가 못 따라온다
        e.yaw = turnTo(e.yaw, toP, 1.5 * c.dt);
        c.mx = Math.sin(e.yaw); c.mz = Math.cos(e.yaw);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 3.6) { e.state = 'wind'; e.st = 0; }
      } else if (e.state === 'wind') { c.sp = 0; if (e.st > 0.45) { e.state = 'charge'; e.st = 0; e.cx = Math.sin(e.yaw); e.cz = Math.cos(e.yaw); } }
      else if (e.state === 'charge') { c.mx = e.cx; c.mz = e.cz; c.sp = 10; if (e.st > 0.22) { e.state = 'rest'; e.st = 0; } }
      else { c.sp = 0; if (e.st > 0.5) { e.state = 'walk'; e.cd = 2 + R(); } }
    },
  },
  assassin: {
    name: '그림자 암살기', hp: 40, speed: 4.6, r: 0.5, dmg: 16, xp: 4, mass: 1.2, fly: 0, cap: 8, boom: 0.8,
    ai(en, e, c) {
      const g = c.g, p = c.p, fx = g.fx;
      if (e.state === 'walk') {
        orbit(c, e, 5, 8, 0.9);
        e.yaw = Math.atan2(c.mx, c.mz);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 16 && e.spawnT > 1) { e.state = 'vanish'; e.st = 0; puff(fx, e.x, 0.3, e.z, [0.9, 0.2, 0.8]); g.sfx.play('dash', { vol: 0.5 }); }
      } else if (e.state === 'vanish') {
        c.sp = 0; e.under = true; e.vis = Math.max(0, 1 - e.st / 0.35);
        if (e.st > 0.35) {
          // 등 뒤(조준 반대편)에 표식
          const back = (p.aimYaw ?? p.yaw) + Math.PI + (R() - 0.5) * 0.8, spot = { x: p.x + Math.sin(back) * 2.8, z: p.z + Math.cos(back) * 2.8 };
          g.rooms.clamp(spot, 0.6);
          e.x = spot.x; e.z = spot.z; e.kx = e.kz = 0; e.state = 'marked'; e.st = 0; e.vis = 0;
        }
      } else if (e.state === 'marked') {
        c.sp = 0;
        en.hazards.ring(e.x, e.z, 1.1, [1, 0.2, 0.7], 0.3 + 0.4 * Math.sin(e.st * 30));
        if (e.st > 0.55) { e.under = false; e.vis = 1; e.state = 'wind'; e.st = 0; e.yaw = Math.atan2(c.dx, c.dz); puff(fx, e.x, 0.3, e.z, [0.9, 0.2, 0.8]); }
      } else if (e.state === 'wind') {
        c.sp = 0; e.yaw = Math.atan2(c.dx, c.dz);
        if (e.st > 0.2) { e.state = 'charge'; e.st = 0; e.cx = c.dx / c.d; e.cz = c.dz / c.d; g.sfx.play('swing', { vol: 0.6 }); }
      } else if (e.state === 'charge') {
        c.mx = e.cx; c.mz = e.cz; c.sp = 15;
        if (R() < 0.6) fx.trail.emit({ position: [e.x, 0.7, e.z], velocity: [0, 0, 0], life: 0.25, size: 2.5, sizeEnd: 0.5, color: [1, 0.3, 0.8], colorEnd: [0.3, 0.1, 0.4], emissive: 1, gravity: 0 });
        if (e.st > 0.28) { e.state = 'rest'; e.st = 0; }
      } else { c.sp = 0; if (e.st > 0.8) { e.state = 'walk'; e.cd = 2.8 + R() * 2; } }
    },
  },
  splitter: {
    name: '분열 기체', hp: 60, speed: 2.5, r: 0.8, dmg: 10, xp: 2, mass: 2.4, fly: 0, cap: 30, boom: 0.9, split: 'splitling',
    ai(en, e, c) {
      const w = Math.sin(c.g.time * 2.2 + e.seed) * 0.4, cs = Math.cos(w), sn = Math.sin(w);
      [c.mx, c.mz] = [c.mx * cs - c.mz * sn, c.mx * sn + c.mz * cs];
      e.yaw = Math.atan2(c.mx, c.mz);
    },
  },
  splitling: {
    name: '분열 조각', hp: 12, speed: 4.3, r: 0.4, dmg: 6, xp: 1, mass: 0.7, fly: 0, cap: 140, boom: 0.4, swarm: true,
  },
  medic: {
    name: '수리 드론', hp: 38, speed: 3.4, r: 0.5, dmg: 5, xp: 4, mass: 1, fly: 1.1, cap: 6, boom: 0.7, calm: true,
    ai(en, e, c) {
      const g = c.g, fx = g.fx, dt = c.dt;
      // 0.5초마다 수리할 아군 찾기 (가장 많이 다친 것)
      if ((e.scan = (e.scan ?? 0) - dt) <= 0) {
        e.scan = 0.5; let best = null, bk = 0.97;
        en.grid.query(e.x, e.z, 12, (o) => { if (o === e || o.dead || o.under || o.T.part || o.T.mine || o.type === 'medic') return; const k = o.hp / o.maxHp; if (k < bk) { bk = k; best = o; } });
        e.ally = best;
      }
      const A = e.ally && !e.ally.dead ? e.ally : null;
      const ax = A ? A.x - e.x : 0, az = A ? A.z - e.z : 0, ad = Math.hypot(ax, az) || 1;
      if (c.d < 6.5) { c.mx = -c.dx / c.d; c.mz = -c.dz / c.d; }      // 플레이어를 피한다
      else if (A && ad > 2.6) { c.mx = ax / ad; c.mz = az / ad; }
      else if (A) c.sp = 0;
      else orbit(c, e, 8, 11, 0.7);
      e.yaw = A ? Math.atan2(ax, az) : Math.atan2(c.mx, c.mz);
      if (e.state === 'walk') {
        e.cd -= dt; e.charging = e.cd < 0.4 && !!A;
        if (e.cd <= 0 && A && ad < 6) { e.state = 'beam'; e.st = 0; fx.ring(A.x, 0.15, A.z, 1.6, [0.3, 1, 0.45], 0.4); }
      } else {
        c.sp *= 0.4; e.charging = true;
        if (!A || ad > 7 || e.st > 1.1) { e.state = 'walk'; e.cd = 2.6 + R(); e.charging = false; }
        else {
          // 수리 빔: 1초 동안 대상 22% + 주변 아군 조금
          en.hazards.line(e.x, e.z, e.yaw, ad, 0.14, [0.3, 1, 0.45], 0.55 + 0.3 * Math.sin(e.st * 30), 0.95, 0.06);
          A.hp = Math.min(A.maxHp, A.hp + A.maxHp * 0.22 * dt);
          en.grid.query(A.x, A.z, 3, (o) => { if (o !== A && !o.dead && !o.T.part && !o.T.mine && Math.hypot(o.x - A.x, o.z - A.z) < 3) o.hp = Math.min(o.maxHp, o.hp + o.maxHp * 0.08 * dt); });
          if (R() < 0.4) fx.trail.emit({ position: [A.x + (R() - 0.5) * 1.2, 0.3 + R(), A.z + (R() - 0.5) * 1.2], velocity: [0, 2, 0], life: 0.5, size: 2, sizeEnd: 0.5, color: [0.4, 1, 0.5], colorEnd: [0.1, 0.5, 0.2], emissive: 1, gravity: 0 });
        }
      }
    },
  },
  miner: {
    name: '지뢰 부설기', hp: 50, speed: 2.9, r: 0.65, dmg: 8, xp: 3, mass: 2, fly: 0, cap: 8, boom: 0.9,
    ai(en, e, c) {
      orbit(c, e, 6, 10, 1);
      e.yaw = Math.atan2(c.mx, c.mz);
      e.cd -= c.dt; e.charging = e.cd < 0.3;
      if (e.cd <= 0) {
        e.cd = (1.5 + R() * 0.6) * (c.depth >= 6 ? 0.75 : 1);
        const m = en.spawn('mine', e.x - Math.sin(e.yaw) * 0.9, e.z - Math.cos(e.yaw) * 0.9);
        if (m) { m.spawnT = 0.25; m.yaw = R() * TAU; c.g.sfx.play('clank', { vol: 0.25 }); }
      }
    },
  },
  mine: {
    name: '지뢰', hp: 6, speed: 0, r: 0.35, dmg: 24, xp: 0, mass: 99, fly: 0, cap: 48, boom: 0.5, mine: true,
    ai(en, e, c) {
      c.sp = 0;
      // 1초 뒤 무장. 밟을 거리면 0.4초 깜빡이고 폭발. 20초가 지나면 스스로 꺼진다
      if (e.st > 20) { e.fizzle = true; e.hp = 0; en.kill(e); return true; }
      if (e.state === 'walk') {
        e.charging = e.st > 1 && Math.sin(e.st * 4 + e.seed) > 0.6;
        if (c.d < 4.5 && e.st > 1) en.hazards.ring(e.x, e.z, 1.9, [1, 0.35, 0.2], 0.18);
        if (e.st > 1 && c.d < 1.7 && !c.p.stats.flying) { e.state = 'fuse'; e.st = 0; c.g.sfx.play('tink', { vol: 0.6 }); }
      } else {
        e.charging = Math.sin(e.st * 40) > 0;
        en.hazards.ring(e.x, e.z, 1.9, [1, 0.3, 0.2], 0.5 + 0.3 * Math.sin(e.st * 40));
        if (e.st > 0.4) { e.trip = true; e.hp = 0; en.kill(e); return true; }
      }
    },
  },
  charger: {
    name: '돌격 기체', hp: 55, speed: 2.7, r: 0.7, dmg: 16, xp: 4, mass: 3, fly: 0, cap: 14, boom: 1.0,
    ai(en, e, c) {
      const g = c.g, fx = g.fx, toP = Math.atan2(c.dx, c.dz), RUN = 17, LEN = 11;
      if (e.state === 'walk') {
        e.yaw = toP;
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < 12 && e.spawnT > 1) { e.state = 'wind'; e.st = 0; }
      } else if (e.state === 'wind') {
        // 바닥에 돌진 경로 예고 (처음 0.6초는 조준을 따라온다)
        c.sp = 0;
        if (e.st < 0.6) e.yaw = turnTo(e.yaw, toP, 5 * c.dt);
        const k = Math.min(1, e.st / 0.95);
        en.hazards.line(e.x, e.z, e.yaw, LEN * k, e.r * 1.8, [1, 0.45, 0.15], 0.2 + 0.4 * k);
        if (R() < 0.3) fx.dust(e.x - Math.sin(e.yaw) * 0.6, e.z - Math.cos(e.yaw) * 0.6, 1);
        if (e.st > 0.95) { e.state = 'charge'; e.st = 0; e.cx = Math.sin(e.yaw); e.cz = Math.cos(e.yaw); e.lx = e.x; e.lz = e.z; g.sfx.play('dash', { vol: 0.6 }); }
      } else if (e.state === 'charge') {
        c.mx = e.cx; c.mz = e.cz; c.sp = RUN;
        if (R() < 0.6) fx.dust(e.x, e.z, 1);
        // 벽/장애물에 막혔다 → 쾅, 기절
        const moved = Math.hypot(e.x - e.lx, e.z - e.lz); e.lx = e.x; e.lz = e.z;
        if (e.st > 0.12 && moved < RUN * c.dt * 0.3) {
          e.state = 'rest'; e.st = 0; e.stun = 1.3;
          fx.explosion(e.x + e.cx * 0.6, 0.5, e.z + e.cz * 0.6, 0.6, { color: [1, 0.7, 0.4], scorch: false }); fx.addTrauma(0.12); g.sfx.play('clank', { vol: 0.7 });
        } else if (e.st > LEN / RUN) { e.state = 'rest'; e.st = 0; }
      } else { c.sp = 0; if (e.st > 0.9) { e.state = 'walk'; e.cd = 2.8 + R() * 1.5; } }
    },
  },
  // 견인 기체: 조준선을 긋고 갈고리를 쏜다. 맞으면 끌려간다 (대시로 피하면 헛친다)
  grappler: {
    name: '견인 기체', hp: 58, speed: 2.6, r: 0.62, dmg: 8, xp: 4, mass: 2.2, fly: 0, cap: 6, boom: 0.9, calm: true,
    ai(en, e, c) {
      const H = en.hazards, g = c.g, p = c.p, fx = g.fx, L = 11, toP = Math.atan2(c.dx, c.dz);
      if (e.state === 'walk') {
        orbit(c, e, 6, 9, 0.6);
        e.yaw = turnTo(e.yaw, toP, 5 * c.dt);
        e.cd -= c.dt;
        if (e.cd <= 0 && c.d < L - 1 && e.spawnT > 1) { e.state = 'aim'; e.st = 0; }
      } else if (e.state === 'aim') {
        c.sp = 0; e.charging = true;
        const lock = e.st > 0.55;
        if (!lock) e.yaw = turnTo(e.yaw, toP, 3 * c.dt);
        H.line(e.x, e.z, e.yaw, L, lock ? 0.16 : 0.08, lock ? [1, 0.85, 0.2] : [1, 0.7, 0.2], lock ? 0.5 + 0.4 * Math.sin(e.st * 50) : 0.3, 0.7, 0.04);
        if (e.st > 0.85) {
          e.state = 'rest'; e.st = 0; e.charging = false;
          const hit = p.dashT <= 0 && p.invuln <= 0 && laserHits(p.x, p.z, e.x, e.z, e.yaw, L, 0.45 + p.r);
          const reach = hit ? c.d : L, sx = Math.sin(e.yaw), sz = Math.cos(e.yaw);
          for (let t = 0.6; t < reach; t += 0.35) fx.pxr.emit({ position: [e.x + sx * t, 0.7, e.z + sz * t], velocity: [0, 0, 0], life: 0.14 + t * 0.012, size: 2, sizeEnd: 1, ramp: [[1, 1, 0.8], [0.8, 0.75, 0.6], [0.45, 0.42, 0.4]], emissive: 0.4, hard: true });
          g.sfx.play('clank', { pitch: 1.4, vol: 0.6 });
          if (hit) {
            // 끌려가기: 적 쪽으로 강하게 당긴다 + 약한 피해
            p.ex -= (c.dx / c.d) * 26; p.ez -= (c.dz / c.d) * 26;
            p.hurt(c.g.enemies.k.dmg * 6, -c.dx, -c.dz);
            fx.impact([p.x, 1.2, p.z], [1, 0.85, 0.3], 0.8);
            g.ui.toast('대시로 탈출!', 'i_dash');
          }
        }
      } else { c.sp = 0; if (e.st > 0.7) { e.state = 'walk'; e.cd = 3 + R() * 1.5; } }
    },
  },
  // 흡착 드론: 빠르게 날아와 달라붙어 기동을 떨어뜨린다. 대시하면 떨어져 나간다
  leech: {
    name: '흡착 드론', hp: 12, speed: 6.2, r: 0.38, dmg: 0, xp: 1, mass: 0.6, fly: 0.9, cap: 12, boom: 0.5, noTouch: true,
    ai(en, e, c) {
      const g = c.g, p = c.p, fx = g.fx;
      if (e.state === 'walk') {
        if (c.d < 0.9 + p.r && e.spawnT > 0.5 && p.dashT <= 0) { e.state = 'latch'; e.st = 0; e.oa = Math.atan2(-c.dx, -c.dz); g.sfx.play('tink', { pitch: 0.6 }); if (!g._leechTold) { g._leechTold = true; g.ui.toast('대시로 떼어내기!', 'i_dash'); } }
      } else if (e.state === 'latch') {
        c.sp = 0; e.kx = e.kz = 0;
        const a = e.oa + g.time * 0.5;
        e.x = p.x + Math.sin(a) * 0.55; e.z = p.z + Math.cos(a) * 0.55;
        p.slowK = Math.max(0.4, (p.slowK || 1) * 0.72);
        e.charging = Math.sin(e.st * 12) > 0;
        if ((g.frame & 7) === 0) fx.pxr.emit({ position: [e.x, 1.1, e.z], velocity: [0, 1, 0], life: 0.18, size: 1, sizeEnd: 1, ramp: [[1, 0.4, 0.8]], emissive: 0.6, hard: true });
        if (p.dashT > 0) {
          // 대시: 떨어져 나가 기절
          e.state = 'walk'; e.stun = 1.2; e.kx = -Math.sin(a) * -12; e.kz = -Math.cos(a) * -12;
          fx.hitSpark([e.x, 1, e.z], [1, 0.4, 0.8], 4);
        }
      }
    },
  },
  // 증폭 탑: 거의 안 움직이고 주변 아군을 빠르고 단단하게 만든다 (먼저 부술 것)
  amp: {
    name: '증폭 탑', hp: 90, speed: 1.1, r: 0.7, dmg: 6, xp: 5, mass: 4, fly: 0, cap: 4, boom: 1.0, calm: true,
    ai(en, e, c) {
      const g = c.g, fx = g.fx, R6 = 6;
      if (c.d < 5) { c.mx = -c.dx / c.d; c.mz = -c.dz / c.d; } else c.sp = 0;
      e.yaw += c.dt * 0.8;
      e.charging = Math.sin(g.time * 6) > 0.3;
      en.grid.query(e.x, e.z, R6, (o) => { if (o !== e && !o.dead && !o.T.part && !o.T.mine && o.type !== 'amp' && Math.hypot(o.x - e.x, o.z - e.z) < R6) o.ampT = g.time + 0.3; });
      if ((e.pulse = (e.pulse || 0) - c.dt) <= 0) { e.pulse = 1.2; en.hazards.ring(e.x, e.z, R6, [0.8, 0.45, 1], 0.3); }
      if ((g.frame & 3) === 0) en.grid.query(e.x, e.z, R6, (o) => { if (o.ampT > g.time && o !== e && Math.random() < 0.15) fx.pxr.emit({ position: [o.x, (o.y || 0) + 1.4, o.z], velocity: [0, 1.5, 0], life: 0.2, size: 1, sizeEnd: 1, ramp: [[0.85, 0.5, 1]], emissive: 0.6, hard: true }); });
    },
  },
};
