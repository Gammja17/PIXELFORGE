shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled, ambient_light_disabled;
#define INSTANCED
#include "res://shaders/scene_thumb.gdshaderinc"
#include "res://shaders/mesh_body.gdshaderinc"
