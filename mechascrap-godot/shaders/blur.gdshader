shader_type canvas_item;
render_mode unshaded, blend_disabled;
uniform sampler2D uImage : filter_linear, repeat_disable;
uniform vec2 uDir;
void fragment(){
	const float w[5] = float[5](0.227, 0.194, 0.122, 0.054, 0.016);
	vec2 inv = 1.0 / vec2(textureSize(uImage, 0));
	vec3 s = texture(uImage, UV).rgb * w[0];
	for (int i = 1; i < 5; i++) {
		vec2 o2 = uDir * inv * float(i) * 1.5;
		s += (texture(uImage, UV + o2).rgb + texture(uImage, UV - o2).rgb) * w[i];
	}
	COLOR = vec4(s, 1.0);
}
