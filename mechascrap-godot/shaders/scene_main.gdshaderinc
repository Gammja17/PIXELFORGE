// 장면 전체가 함께 쓰는 값 (Renderer.cs 가 매 프레임 채운다). 전투 화면은 g_, 아이콘 렌더는 t_
global uniform vec3 g_sun_dir;
#define uSunDir g_sun_dir
global uniform vec3 g_sun_color;
#define uSunColor g_sun_color
global uniform vec3 g_sky_amb;
#define uSkyAmb g_sky_amb
global uniform vec3 g_ground_amb;
#define uGroundAmb g_ground_amb
global uniform vec3 g_fog_color;
#define uFogColor g_fog_color
global uniform vec2 g_fog;
#define uFog g_fog
global uniform vec3 g_view_dir;
#define uViewDir g_view_dir
global uniform vec4 g_light_x;
#define uLightX g_light_x
global uniform vec4 g_light_y;
#define uLightY g_light_y
global uniform vec4 g_light_z;
#define uLightZ g_light_z
global uniform float g_time;
#define uTime g_time
global uniform float g_clouds;
#define uClouds g_clouds
global uniform int g_point_count;
#define uPointCount g_point_count
global uniform vec3 g_part_light;
#define uPartLight g_part_light
global uniform float g_part_px;
#define uPx g_part_px
global uniform vec4 g_pp0;
#define uPP0 g_pp0
global uniform vec4 g_pc0;
#define uPC0 g_pc0
global uniform vec4 g_pp1;
#define uPP1 g_pp1
global uniform vec4 g_pc1;
#define uPC1 g_pc1
global uniform vec4 g_pp2;
#define uPP2 g_pp2
global uniform vec4 g_pc2;
#define uPC2 g_pc2
global uniform vec4 g_pp3;
#define uPP3 g_pp3
global uniform vec4 g_pc3;
#define uPC3 g_pc3
global uniform vec4 g_pp4;
#define uPP4 g_pp4
global uniform vec4 g_pc4;
#define uPC4 g_pc4
global uniform vec4 g_pp5;
#define uPP5 g_pp5
global uniform vec4 g_pc5;
#define uPC5 g_pc5
global uniform vec4 g_pp6;
#define uPP6 g_pp6
global uniform vec4 g_pc6;
#define uPC6 g_pc6
global uniform vec4 g_pp7;
#define uPP7 g_pp7
global uniform vec4 g_pc7;
#define uPC7 g_pc7
