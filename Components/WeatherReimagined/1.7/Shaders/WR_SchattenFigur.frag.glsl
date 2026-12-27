#version 450

layout(location = 1) in vec2 vUv;
layout(location = 2) in vec2 vWerte;
layout(location = 3) in float vTiefe;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _CastVect;
    vec4 _WR_Wetter;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;

void main()
{
    float a = texture(_MainTex, vUv).a;
    float deckung = 1.0;
    if (vWerte.y > 0.5)
    {
        if (a < 0.03)
        {
            discard;
        }
        deckung = a;
    }
    else if (a < 0.5)
    {
        discard;
    }
    vec3 ton = max(max(uMaterial._WR_Wetter.y, uMaterial._WR_Wetter.z), uMaterial._WR_Wetter.w) > 0.0 ? uMaterial._WR_Wetter.yzw : vec3(0.42);
    ton = mix(vec3(0.42), ton, uMaterial._Color.b);
    vec3 d = ton * (vWerte.x * deckung * (1.0 - clamp(uMaterial._WR_Wetter.x, 0.0, 1.0) * uMaterial._Color.b));
    float staerkste = max(d.r, max(d.g, d.b));
    if (staerkste < 0.004)
    {
        discard;
    }
    gl_FragDepth = gl_FragCoord.z + vTiefe * (clamp(staerkste, 0.0, 0.9) + 0.02 * uMaterial._Color.g);
    outColor = vec4(vec3(1.0) - d, 1.0);
}
