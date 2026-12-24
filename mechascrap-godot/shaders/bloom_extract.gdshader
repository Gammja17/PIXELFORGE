shader_type canvas_item;
render_mode unshaded, blend_disabled;
// 발광 성분 추출 (색 * 발광량). 절반 크기라 원본처럼 가장 가까운 한 칸을 읽는다
#include "res://shaders/unpack2d.gdshaderinc"
uniform sampler2D uColor : filter_nearest, repeat_disable;
void fragment(){
	ivec2 s = textureSize(uColor, 0);
	ivec2 p = clamp(ivec2(UV * vec2(s)) - ivec2(0, 1), ivec2(0), s - 1); // 원본은 아래에서 위로 센다
	vec4 c = color_emis(ivec3(texelFetch(uColor, p, 0).rgb));
	COLOR = vec4(c.rgb * c.a, 1.0);
}
