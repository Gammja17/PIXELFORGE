// 점 파티클. engine/shaders.js 의 particleVS/FS 이식. 정점 = 위치, CUSTOM0 = 색+발광, CUSTOM1 = 투명도+크기
#include "res://shaders/pack.gdshaderinc"
varying flat vec4 vCol;
varying flat vec2 vAS;
varying flat float vDepth;
void vertex(){
	vCol = CUSTOM0;
	vec4 w = MODEL_MATRIX * vec4(VERTEX, 1.0);
	vDepth = -(VIEW_MATRIX * w).z;
	POINT_SIZE = max(1.0, floor(CUSTOM1.y * uPx + 0.5));
	vAS = vec2(CUSTOM1.x, POINT_SIZE);
	POSITION = CUSTOM1.x <= 0.0 ? vec4(4.0, 4.0, 4.0, 1.0) : PROJECTION_MATRIX * VIEW_MATRIX * w;
}
void fragment(){
	if (vAS.x < bayer4(vec2(FRAGCOORD.x, VIEWPORT_SIZE.y - FRAGCOORD.y))) discard;
	if (vAS.y >= 3.0) { vec2 c = POINT_COORD - 0.5; if (dot(c, c) > 0.2) discard; }
	vec3 col = mix(vCol.rgb * uPartLight, vCol.rgb * 1.2, vCol.a);
	col = mix(col, uFogColor, smoothstep(uFog.x, uFog.y, vDepth));
	vec3 rgb; float a;
	pack_pixel(col, vCol.a, vec2(0.0), 0.0, rgb, a);
	ALBEDO = rgb; ALPHA = a; ALPHA_HASH_SCALE = 1.0;
}
