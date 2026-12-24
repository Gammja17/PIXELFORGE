// 장면 전체가 함께 쓰는 값 (Renderer.cs 가 매 프레임 채운다). 전투 화면은 g_, 아이콘 렌더는 t_
global uniform vec3 t_sun_dir;
#define uSunDir t_sun_dir
global uniform vec3 t_sun_color;
#define uSunColor t_sun_color
global uniform vec3 t_sky_amb;
#define uSkyAmb t_sky_amb
global uniform vec3 t_ground_amb;
#define uGroundAmb t_ground_amb
global uniform vec3 t_fog_color;
#define uFogColor t_fog_color
global uniform vec2 t_fog;
#define uFog t_fog
global uniform vec3 t_view_dir;
#define uViewDir t_view_dir
global uniform vec4 t_light_x;
#define uLightX t_light_x
global uniform vec4 t_light_y;
#define uLightY t_light_y
global uniform vec4 t_light_z;
#define uLightZ t_light_z
global uniform float t_time;
#define uTime t_time
global uniform float t_clouds;
#define uClouds t_clouds
global uniform int t_point_count;
#define uPointCount t_point_count
global uniform vec3 t_part_light;
#define uPartLight t_part_light
global uniform float t_part_px;
#define uPx t_part_px
global uniform vec4 t_pp0;
#define uPP0 t_pp0
global uniform vec4 t_pc0;
#define uPC0 t_pc0
global uniform vec4 t_pp1;
#define uPP1 t_pp1
global uniform vec4 t_pc1;
#define uPC1 t_pc1
global uniform vec4 t_pp2;
#define uPP2 t_pp2
global uniform vec4 t_pc2;
#define uPC2 t_pc2
global uniform vec4 t_pp3;
#define uPP3 t_pp3
global uniform vec4 t_pc3;
#define uPC3 t_pc3
global uniform vec4 t_pp4;
#define uPP4 t_pp4
global uniform vec4 t_pc4;
#define uPC4 t_pc4
global uniform vec4 t_pp5;
#define uPP5 t_pp5
global uniform vec4 t_pc5;
#define uPC5 t_pc5
global uniform vec4 t_pp6;
#define uPP6 t_pp6
global uniform vec4 t_pc6;
#define uPC6 t_pc6
global uniform vec4 t_pp7;
#define uPP7 t_pp7
global uniform vec4 t_pc7;
#define uPC7 t_pc7
