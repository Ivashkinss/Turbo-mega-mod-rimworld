#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 2) in vec4 inColor; // @vertex Color optional @default = vec4(0.0, 0.0, 0.0, 0.0)
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 optional @default = vec4(0.0, 0.0, 0.0, 0.0)

layout(push_constant) uniform Push { mat4 modelMatrix; } push;

layout(location = 1) out vec2 vUv;
layout(location = 2) out vec2 vWerte;
layout(location = 3) out float vTiefe;

layout(set = 0, binding = 0) uniform VertexUniforms
{
    mat4 ViewProj;
} uVertex;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _CastVect;
    vec4 _WR_Wetter;
} uMaterial;

const float Hoehe = 4.7560977;
const float Spanne = 0.2;

void main()
{
    gl_Position = uVertex.ViewProj * push.modelMatrix * vec4(inPosition.x, Hoehe, inPosition.z, 1.0);
    vec4 oben = uVertex.ViewProj * push.modelMatrix * vec4(inPosition.x, Hoehe + Spanne, inPosition.z, 1.0);
    vTiefe = oben.z / oben.w - gl_Position.z / gl_Position.w;
    vUv = inUv0.xy * uMaterial._MainTex_ST.zw + uMaterial._MainTex_ST.xy;
    vWerte = vec2(inColor.g, inColor.r > 0.6 ? 1.0 : 0.0);
}
