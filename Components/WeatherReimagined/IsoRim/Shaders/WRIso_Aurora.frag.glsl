#version 450

layout(location = 0) in vec4 vColor;
layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _WRIso_Aurora;
    vec4 _WRIso_AuroraTon;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;

float streu(vec2 p)
{
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float rauschen(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = streu(i);
    float b = streu(i + vec2(1.0, 0.0));
    float c = streu(i + vec2(0.0, 1.0));
    float d = streu(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void main()
{
    float staerke = uMaterial._WRIso_Aurora.y;
    if (staerke < 0.002)
    {
        discard;
    }
    float t = uMaterial._WRIso_Aurora.x;
    float v = vUv.y;
    float id = vColor.r * 8.0;
    float hoch = smoothstep(0.1, 1.0, v);
    float u = vUv.x + hoch * 3.0 * (rauschen(vec2(vUv.x * 0.13 + id * 7.0, t * 0.22 + v * 1.3)) - 0.5);
    float strahl = 0.65 * rauschen(vec2(u * 1.7 + t * 0.12, id * 17.0)) + 0.35 * rauschen(vec2(u * 0.4 - t * 0.05, id * 5.0 + 3.0));
    float huelle = smoothstep(0.25, 0.7, rauschen(vec2(u * 0.035 + t * 0.01, id * 9.1 + t * 0.004)));
    float unten = smoothstep(0.0, 0.05, v);
    float oben = 1.0 - smoothstep(0.75, 1.0, v);
    float hoehe = exp(-v * (1.2 + 3.5 * (1.0 - strahl)));
    float flackern = 1.0 - hoch * 0.65 * rauschen(vec2(vUv.x * 0.7 + id * 3.0, t * 1.3 - v * 2.5));
    float licht = unten * oben * hoehe * (0.25 + 1.4 * strahl * strahl) * huelle * flackern;
    vec3 ton = uMaterial._WRIso_AuroraTon.rgb;
    vec3 zweit = mix(ton.brg, vec3(0.8, 0.2, 1.0), 0.5);
    vec3 farbe = mix(ton, zweit, smoothstep(0.15, 0.8, v) * uMaterial._WRIso_Aurora.z);
    float maske = texture(_MainTex, vec2(0.5, 0.5)).a;
    outColor = vec4(farbe * (licht * staerke * maske), 1.0);
}
