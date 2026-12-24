// 화면 전체 판: 깊이와 법선으로 외곽선/하이라이트를 판정해 색과 함께 다시 묶는다 (compositeFS 앞부분).
//   R = 빨강 8 | 발광 위 3,  G = 초록 8 | 발광 가운데 3,  B = 파랑 8 | 발광 아래 1 | 외곽선 2 (1 = 어둡게, 2 = 밝게)
#include "res://shaders/pack.gdshaderinc"
uniform sampler2D uScreen : hint_screen_texture, filter_nearest, repeat_disable;
uniform sampler2D uDepthTex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float uFar = 160.0;          // far - near (직교 카메라라 깊이가 선형)
uniform float uDoOutline = 1.0;
uniform float uDepthThresh = 0.45;   // 월드 단위. 이보다 깊이 차이가 크면 외곽선
void vertex(){ POSITION = vec4(VERTEX.xy * 2.0, 0.5, 1.0); }
void fragment(){
	ivec2 at = ivec2(FRAGCOORD.xy), hi = textureSize(uScreen, 0) - 1;
	float z = texelFetch(uDepthTex, at, 0).r;
	vec3 col; float emis = 0.0; int edge = 0;
	if (z <= 0.0) col = uFogColor;
	else {
		vec3 n; float ol;
		unpack_pixel(texelFetch(uScreen, at, 0), col, emis, n, ol);
		if (uDoOutline > 0.5 && ol > 0.5) {
			float d = -z * uFar, dEdge = 0.0, nEdge = 0.0;
			const ivec2 offs[4] = ivec2[4](ivec2(1, 0), ivec2(-1, 0), ivec2(0, 1), ivec2(0, -1));
			for (int i = 0; i < 4; i++) {
				ivec2 p = clamp(at + offs[i], ivec2(0), hi);
				float z2 = texelFetch(uDepthTex, p, 0).r, dd = -z2 * uFar - d;
				vec3 c2, n2 = vec3(0.0, 0.0, 1.0); float e2, ol2 = 0.0;
				if (z2 > 0.0) unpack_pixel(texelFetch(uScreen, p, 0), c2, e2, n2, ol2);
				// 1) 깊이 경계: 이웃이 훨씬 뒤에 있으면 나는 물체의 실루엣 → 어둡게
				dEdge = max(dEdge, step(uDepthThresh, dd));
				// 2) 법선 경계: 볼록한 모서리 한쪽에만 1픽셀 하이라이트 (이웃이 앞에 있으면 무시)
				float side = smoothstep(-0.01, 0.01, dot(n - n2, vec3(1.0)));
				nEdge += (1.0 - dot(n, n2)) * side * step(-0.1, dd) * ol2;
			}
			edge = dEdge > 0.0 ? 1 : (nEdge >= 0.32 ? 2 : 0);
		}
	}
	int e = q(emis, 127.0);
	ALBEDO = raw(vec3(0.25) + vec3(float(q(col.r, 255.0) * 8 + (e >> 4)), float(q(col.g, 255.0) * 8 + ((e >> 1) & 7)), float(q(col.b, 255.0) * 8 + (e & 1) * 4 + edge)));
}
