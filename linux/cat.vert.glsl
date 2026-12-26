// One triangle that covers the whole picture, the same trick the HLSL build uses with SV_VertexID.
#version 330 core

void main() {
    int i = gl_VertexID;
    vec2 p = vec2(float(i & 2), float((i << 1) & 2));
    gl_Position = vec4(p * 2 - 1, 0, 1);
}
