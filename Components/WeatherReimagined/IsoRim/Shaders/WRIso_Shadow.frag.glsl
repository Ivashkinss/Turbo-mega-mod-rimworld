#version 450

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _WRIso_Schatten;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    float maske = texture(_MainTex, vec2(0.5, 0.5)).a;
    outColor = vec4(mix(vec3(1.0), uMaterial._WRIso_Schatten.rgb, maske), 1.0);
}
