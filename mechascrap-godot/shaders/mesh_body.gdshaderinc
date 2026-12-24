// 일반 메시 + 인스턴스 메시. engine/shaders.js 의 LIGHTING, SCENE_VS, PATTERN, sceneFS, SHADOW 이식
// 같은 셰이더를 두 카메라가 쓴다: 보통 카메라는 색을, 그림자 카메라(레이어 2만 보는)는 깊이를 쓴다.
#include "res://shaders/pack.gdshaderinc"
uniform sampler2D uShadowMap : filter_nearest, repeat_disable;
uniform vec3 uMatColor = vec3(1.0);
uniform float uEmissive = 0.0;
uniform float uOutline = 1.0;
uniform float uOpacity = 1.0;
uniform float uGloss = 0.0;   // 금속 광택 (면 단위로 끊긴 반사 + 윤곽 역광)
uniform float uRim = 0.0;     // 1이면 대기 껍질: 가장자리만 디더링으로 보임
#ifndef INSTANCED
uniform float uPat = 0.0;     // 0 없음, 1 호랑이, 2 위장, 3 회로, 4 용암, 5 홀로그램, 6 은하
uniform vec3 uPatBase = vec3(1.0);
uniform vec3 uPatA = vec3(1.0);
uniform vec3 uPatB = vec3(1.0);
varying vec3 vLocal;
#endif
varying vec3 vWorld;
varying vec3 vWNormal;
varying vec3 vColor;
varying float vDepth;
varying flat float vEmis;
varying flat float vFlip;

float hash12(vec2 p){ vec3 p3 = fract(vec3(p.xyx) * .1031); p3 += dot(p3, p3.yzx + 33.33); return fract((p3.x + p3.y) * p3.z); }
float vnoise(vec2 p){
	vec2 i = floor(p), f = fract(p);
	vec2 u = f*f*(3.0-2.0*f);
	return mix(mix(hash12(i), hash12(i+vec2(1.0,0.0)), u.x), mix(hash12(i+vec2(0.0,1.0)), hash12(i+vec2(1.0,1.0)), u.x), u.y);
}
float shadowAt(vec3 world, float ndl){
	vec4 w = vec4(world, 1.0);
	vec3 p = vec3(dot(uLightX, w), dot(uLightY, w), dot(uLightZ, w)); // 빛 공간 0~1
	if (p.x < 0.0 || p.x > 1.0 || p.y < 0.0 || p.y > 1.0 || p.z > 1.0) return 1.0;
	float bias = 0.0012 * (1.0 + 3.0 * (1.0 - clamp(ndl, 0.0, 1.0)));
	vec2 s = texture(uShadowMap, vec2(p.x, 1.0 - p.y)).rg;
	float d = (floor(s.r * 1023.0 + 0.5) * 1024.0 + floor(s.g * 1023.0 + 0.5)) / 1048575.0;
	return p.z - bias > d ? 0.0 : 1.0;
}
// 구름 그림자: 땅 위를 천천히 흘러가는 큰 얼룩
float cloudShadow(vec3 world){
	if (uClouds < 0.5) return 1.0;
	vec2 qq = world.xz * 0.06 + vec2(uTime * 0.025, uTime * 0.012);
	float n = vnoise(qq) * 0.65 + vnoise(qq * 2.3 + 7.0) * 0.35;
	return n > 0.58 ? 0.3 : 1.0;
}
// 툰 램프: 빛의 양을 3단계로 끊어서 "손으로 칠한" 명암을 만든다
float toonRamp(float l){ return l > 0.5 ? 1.0 : (l > 0.14 ? 0.6 : 0.0); }
// 점광원 (총구 섬광, 폭발 등) — 거리 감쇠도 3단계로 끊어서 픽셀아트스러운 동심원 빛
vec3 onePoint(vec3 n, vec3 world, vec4 pos, vec4 col){
	vec3 L = pos.xyz - world;
	float d = length(L);
	float att = clamp(1.0 - d / pos.w, 0.0, 1.0);
	att *= att;
	float ndl = max(dot(n, L / max(d, 1e-4)), 0.0) * 0.7 + 0.3;
	float a = att * ndl;
	a = a > 0.45 ? 1.0 : (a > 0.18 ? 0.55 : (a > 0.04 ? 0.22 : 0.0));
	return col.rgb * col.a * a;
}
vec3 pointLights(vec3 n, vec3 world){
	vec3 sum = vec3(0.0);
	if (uPointCount > 0) sum += onePoint(n, world, uPP0, uPC0);
	if (uPointCount > 1) sum += onePoint(n, world, uPP1, uPC1);
	if (uPointCount > 2) sum += onePoint(n, world, uPP2, uPC2);
	if (uPointCount > 3) sum += onePoint(n, world, uPP3, uPC3);
	if (uPointCount > 4) sum += onePoint(n, world, uPP4, uPC4);
	if (uPointCount > 5) sum += onePoint(n, world, uPP5, uPC5);
	if (uPointCount > 6) sum += onePoint(n, world, uPP6, uPC6);
	if (uPointCount > 7) sum += onePoint(n, world, uPP7, uPC7);
	return sum;
}
vec3 shade(vec3 base, vec3 n, vec3 world){
	float ndl = dot(n, uSunDir);
	float sh = ndl > 0.0 ? shadowAt(world, ndl) * cloudShadow(world) : 0.0;
	float r = toonRamp(max(ndl, 0.0) * sh);
	vec3 amb = mix(uGroundAmb, uSkyAmb, n.y * 0.5 + 0.5);
	return base * (amb + uSunColor * r + pointLights(n, world));
}
vec3 applyFog(vec3 c, float depth){ return mix(c, uFogColor, smoothstep(uFog.x, uFog.y, depth)); }

#ifndef INSTANCED
// 무늬 도색: 도색 주색인 면에만 부품 좌표 기준으로 무늬를 그린다. 돌려주는 값의 a = 스스로 빛나는 정도
float ph3(vec3 p){ p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
float pn3(vec3 p){
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(ph3(i), ph3(i + vec3(1.0,0.0,0.0)), f.x), mix(ph3(i + vec3(0.0,1.0,0.0)), ph3(i + vec3(1.0,1.0,0.0)), f.x), f.y),
		mix(mix(ph3(i + vec3(0.0,0.0,1.0)), ph3(i + vec3(1.0,0.0,1.0)), f.x), mix(ph3(i + vec3(0.0,1.0,1.0)), ph3(i + vec3(1.0,1.0,1.0)), f.x), f.y), f.z);
}
vec4 paintPattern(vec3 base, vec3 p, vec3 n, vec3 vd){
	if (dot(normalize(base + 1e-4), normalize(uPatBase + 1e-4)) < 0.9985) return vec4(base, 0.0);
	float k = length(base) / max(length(uPatBase), 1e-3);   // 어두운 덧판은 무늬도 같이 어둡게
	if (uPat < 1.5) {
		float w = p.y * 11.0 + abs(p.x) * 5.0 + pn3(p * 5.0) * 2.6;
		return vec4(fract(w * 0.5) < 0.36 ? uPatA * k : base, 0.0);
	} else if (uPat < 2.5) {
		float a = pn3(p * 6.5 + 3.0), b = pn3(p * 6.5 + 19.0);
		return vec4(a > 0.56 ? uPatA * k : (b > 0.6 ? uPatB * k : base), 0.0);
	} else if (uPat < 3.5) {
		vec3 g = p * 7.0, c = floor(g), f = fract(g);
		float r = ph3(c), ln = r < 0.5 ? abs(f.y - 0.5) : abs((r < 0.75 ? f.x : f.z) - 0.5);
		float on = step(ln, 0.13) * step(0.2, r);
		float run = 0.35 + 0.65 * smoothstep(0.75, 1.0, sin((p.y * 2.2 - uTime * 0.9 + r * 0.25) * 6.283) * 0.5 + 0.5);
		return vec4(mix(base, uPatA, on), on * run * 0.85);
	} else if (uPat < 4.5) {
		float d = abs(pn3(p * 5.5) - 0.5) + abs(pn3(p * 11.0 + 7.0) - 0.5) * 0.3;
		float hot = 1.0 - smoothstep(0.05, 0.13, d), pulse = 0.72 + 0.28 * sin(uTime * 2.4 + p.y * 5.0);
		return vec4(mix(base, mix(uPatA, uPatB, smoothstep(0.55, 1.0, hot)), step(0.25, hot)), step(0.25, hot) * pulse * 0.9);
	} else if (uPat < 5.5) {
		float h = dot(n, vd) * 1.1 + n.x * 0.35 + p.y * 0.45 + uTime * 0.07;
		h = floor(h * 14.0) / 14.0;
		vec3 rb = 0.62 + 0.38 * cos(6.283 * (h + vec3(0.0, 0.33, 0.67)));
		return vec4(rb * k, 0.12);
	}
	float neb = pn3(p * 3.2 + vec3(0.0, uTime * 0.05, 0.0)), st = ph3(floor(p * 17.0));
	float tw = step(0.965, st) * (0.55 + 0.45 * sin(uTime * 3.0 + st * 900.0));
	vec3 c = neb > 0.6 ? uPatA : (neb > 0.45 ? mix(base, uPatA, 0.45) : base);
	return vec4(mix(c * k, uPatB, tw), max(tw, neb > 0.6 ? 0.25 : 0.0));
}
#endif

void vertex(){
	vec4 w = MODEL_MATRIX * vec4(VERTEX, 1.0);
	mat3 M = mat3(MODEL_MATRIX);
	vFlip = determinant(M) < 0.0 ? -1.0 : 1.0;
#ifdef INSTANCED
	vWNormal = normalize(M * NORMAL);
	vColor = CUSTOM0.rgb * COLOR.rgb;
	vEmis = max(uEmissive, COLOR.a);
#else
	vLocal = VERTEX;
	vWNormal = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	vColor = CUSTOM0.rgb;
	vEmis = uEmissive;
#endif
	vWorld = w.xyz;
	vDepth = -(VIEW_MATRIX * w).z;
}

void fragment(){
	if (CAMERA_VISIBLE_LAYERS == 2u) { // 그림자맵: 빛 카메라에서 잰 거리 (1~160 을 20비트로)
		int z = int(clamp((vDepth - 1.0) / 159.0, 0.0, 1.0) * 1048575.0);
		ALBEDO = raw(vec3(float(z >> 10), float(z & 1023), 0.0) / 1023.0);
		ALPHA = 1.0; ALPHA_HASH_SCALE = 1.0;
	} else {
		if (uOpacity < 1.0 && uOpacity < bayer4(vec2(FRAGCOORD.x, VIEWPORT_SIZE.y - FRAGCOORD.y))) discard; // 디더링 투명
		vec3 base = uMatColor * vColor;
		vec3 n = normalize(vWNormal);
		if (dot(n, uViewDir) * vFlip < 0.0) n = -n; // 뒷면
		vec3 col; float emis, ol = uOutline;
		if (uRim > 0.0) {
			float edge = 1.0 - abs(dot(n, uViewDir));
			float a = pow(edge, 4.5) * 1.8 * uRim;
			if (a < bayer4(vec2(FRAGCOORD.x, VIEWPORT_SIZE.y - FRAGCOORD.y))) discard;
			float day = clamp(dot(n, uSunDir) * 1.4 + 0.35, 0.08, 1.0);
			col = base * day; emis = 0.25 * day; ol = 0.0;
		} else {
			emis = vEmis;
#ifndef INSTANCED
			if (uPat > 0.5) { vec4 pq = paintPattern(base, vLocal, n, uViewDir); base = pq.rgb; emis = max(emis, pq.a); }
#endif
			vec3 lit = shade(base, n, vWorld);
			if (uGloss > 0.0) {
				float sp = max(dot(n, normalize(uSunDir + uViewDir)), 0.0);
				float sh = dot(n, uSunDir) > 0.0 ? shadowAt(vWorld, dot(n, uSunDir)) : 0.0;
				lit += (uSunColor * 0.8 + 0.12) * (sp > 0.975 ? 0.42 : (sp > 0.9 ? 0.14 : 0.0)) * uGloss * mix(0.35, 1.0, sh) * (0.35 + base * 0.65);
				float rimL = 1.0 - max(dot(n, uViewDir), 0.0);
				lit += (uSkyAmb * 0.9 + 0.06) * smoothstep(0.55, 0.8, rimL) * max(n.y * 0.6 + 0.5, 0.0) * uGloss * (0.3 + base * 0.7);
			}
			lit = mix(lit, base * 1.15, emis);
			col = applyFog(lit, vDepth);
		}
		vec3 rgb; float a;
		pack_pixel(col, emis, (VIEW_MATRIX * vec4(n, 0.0)).xy, ol, rgb, a);
		ALBEDO = rgb; ALPHA = a; ALPHA_HASH_SCALE = 1.0;
	}
}
