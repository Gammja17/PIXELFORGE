// resolve 가 묶어 둔 그림 풀기
vec4 color_emis(ivec3 v){ return vec4(vec3(float(v.r >> 3), float(v.g >> 3), float(v.b >> 3)) / 255.0, float((v.r & 7) * 16 + (v.g & 7) * 2 + ((v.b >> 2) & 1)) / 127.0); }
