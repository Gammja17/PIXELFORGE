shader_type canvas_item;
render_mode unshaded, blend_disabled;
// 최종 업스케일: 저해상도 이미지를 정수 배율 + 서브픽셀 오프셋으로 화면에 그린다
uniform sampler2D uImage : filter_nearest, repeat_disable;
uniform float uScale = 3.0;
uniform vec2 uOffset;         // 여백 + 서브픽셀 (원본은 아래가 0 이라 y 를 뒤집어 계산)
uniform vec2 uCanvas;         // 캔버스 디바이스 픽셀
void fragment(){
	vec2 low = vec2(textureSize(uImage, 0));
	vec2 p = vec2(UV.x * uCanvas.x, (1.0 - UV.y) * uCanvas.y);
	p = (floor(p) + 0.5) / uScale + uOffset;
	COLOR = vec4(texelFetch(uImage, ivec2(int(p.x), int(low.y - p.y)), 0).rgb, 1.0);
}
