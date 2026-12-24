// 한 번의 렌더로 색, 발광, 법선, 외곽선 표시를 모두 남기기 위한 묶음.
// RGBA16F 한 칸은 0~2047 정수를 정확히 담는다 (채널당 11비트, 합 44비트):
//   R = 빨강 8 | 발광 위 3,  G = 초록 8 | 법선x 위 3,  B = 파랑 8 | 법선y 위 3,  A = 발광 아래 2 | 법선x 아래 4 | 법선y 아래 4 | 외곽선 1
// 알파에도 값을 싣는데, ALPHA 만 쓰면 반투명으로 분류되어 정렬 대상이 된다. ALPHA_HASH_SCALE 을 함께 쓰면 불투명 단계에 남으면서 알파가 그대로 저장된다.
// Godot 호환 렌더러는 ALBEDO 를 다항식으로 선형화했다가 출력 직전에 sRGB 로 되돌린다. 그 둘을 합친 함수의 역함수를 미리 걸어 두면 (raw)
// 써 넣은 값이 그대로 나온다. 뉴턴법 3번이면 오차 0.0005 이하.
vec3 raw(vec3 v){
	vec3 L = pow((max(v, vec3(0.0)) + 0.055) / 1.055, vec3(2.4));
	vec3 c = min(min(pow(L / 0.305306011, vec3(1.0 / 3.0)), sqrt(L / 0.682171111)), L / 0.012522878);
	for (int i = 0; i < 3; i++) c -= (c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878) - L) / (c * (c * 0.915918033 + 1.364342222) + 0.012522878);
	return c;
}
int q(float v, float n){ return int(clamp(v, 0.0, 1.0) * n + 0.5); }
void pack_pixel(vec3 col, float emis, vec2 nv, float outline, out vec3 rgb, out float a){
	int e = q(emis, 31.0), nx = q(nv.x * 0.5 + 0.5, 126.0), ny = q(nv.y * 0.5 + 0.5, 126.0);
	// +0.25: 실수 16비트로 줄일 때 버림을 하는 GPU 와 반올림을 하는 GPU 모두에서 floor 하면 같은 정수가 나온다
	rgb = raw(vec3(0.25) + vec3(float(q(col.r, 255.0) * 8 + (e >> 2)), float(q(col.g, 255.0) * 8 + (nx >> 4)), float(q(col.b, 255.0) * 8 + (ny >> 4))));
	a = 0.25 + float((e & 3) * 512 + (nx & 15) * 32 + (ny & 15) * 2 + (outline > 0.5 ? 1 : 0));
}
void unpack_pixel(vec4 p, out vec3 col, out float emis, out vec3 n, out float outline){
	ivec4 v = ivec4(p);
	col = vec3(float(v.r >> 3), float(v.g >> 3), float(v.b >> 3)) / 255.0;
	emis = float((v.r & 7) * 4 + (v.a >> 9)) / 31.0;
	vec2 nv = vec2(float((v.g & 7) * 16 + ((v.a >> 5) & 15)), float((v.b & 7) * 16 + ((v.a >> 1) & 15))) / 126.0 * 2.0 - 1.0;
	n = vec3(nv, sqrt(max(0.0, 1.0 - dot(nv, nv))));
	outline = float(v.a & 1);
}
const float BAYER_M[16] = float[16](0.,8.,2.,10.,12.,4.,14.,6.,3.,11.,1.,9.,15.,7.,13.,5.);
float bayer4(vec2 p){
	ivec2 i = ivec2(mod(p, 4.0));
	return (BAYER_M[i.x + i.y * 4] + 0.5) / 16.0;
}
