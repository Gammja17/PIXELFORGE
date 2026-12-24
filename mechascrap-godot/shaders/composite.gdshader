shader_type canvas_item;
render_mode unshaded, blend_disabled;
// 합성: 외곽선 + 하이라이트 + 블룸 + 색보정
#include "res://shaders/unpack2d.gdshaderinc"
uniform sampler2D uColor : filter_nearest, repeat_disable;
uniform sampler2D uBloom : filter_linear, repeat_disable;
uniform float uOutlineDark = 0.5;   // 외곽선 픽셀 밝기 배율
uniform float uHighlight = 0.28;    // 볼록 모서리 하이라이트 세기
uniform float uBloomStrength = 1.3;
uniform float uSaturation = 1.12;
uniform float uContrast = 1.04;
uniform float uVignette = 0.22;
uniform vec3 uGrade = vec3(1.0);
void fragment(){
	ivec2 sz = textureSize(uColor, 0);
	ivec3 v = ivec3(texelFetch(uColor, min(ivec2(UV * vec2(sz)), sz - 1), 0).rgb);
	vec3 col = color_emis(v).rgb;
	int edge = v.b & 3;
	if (edge == 1) col *= uOutlineDark; else if (edge == 2) col *= 1.0 + uHighlight;
	col += texture(uBloom, UV).rgb * uBloomStrength;
	float l = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(vec3(l), col, uSaturation);
	col = (col - 0.5) * uContrast + 0.5;
	col *= uGrade;
	vec2 qv = UV - 0.5;
	col *= 1.0 - uVignette * dot(qv, qv) * 1.6;
	COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
