#version 450

layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _WRIso_Fall;
    vec4 _WRIso_Sturm;
    vec4 _WRIso_FallFarbe;
    vec4 _WRIso_Karte;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _WRIso_Dach;

float streu(vec2 p)
{
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float ringe(vec2 w, float t, float masse, float takt, float menge, float nr)
{
    vec2 p = w * masse + nr * 7.3;
    vec2 zelle = floor(p);
    vec2 f = fract(p);
    float z1 = streu(zelle + nr * 19.0);
    float lauf = t * takt + z1 * 9.0;
    float runde = floor(lauf);
    float phase = fract(lauf);
    if (streu(zelle + runde * 0.71 + 9.0) > menge)
    {
        return 0.0;
    }
    vec2 mitte = 0.28 + 0.44 * vec2(streu(zelle + runde * 1.31), streu(zelle.yx + runde * 2.17 + 5.0));
    float abstand = length(f - mitte);
    float radius = 0.04 + 0.2 * phase;
    float ring = 1.0 - smoothstep(0.0, 0.03, abs(abstand - radius));
    float tropfen = (1.0 - smoothstep(0.0, 0.05, abstand)) * (1.0 - smoothstep(0.0, 0.25, phase));
    float aus = 1.0 - phase;
    return max(ring * aus * aus, tropfen);
}

void main()
{
    float regen = uMaterial._WRIso_Sturm.z;
    if (regen < 0.01)
    {
        discard;
    }
    float frei = texture(_WRIso_Dach, vec2(vUv.x, 1.0 - vUv.y)).a;
    vec2 w = vUv * uMaterial._WRIso_Karte.xy;
    float t = uMaterial._WRIso_Fall.x;
    float menge = clamp(0.3 + 0.3 * regen, 0.2, 0.9);
    float a = ringe(w, t, 2.3, 1.7, menge, 1.0);
    a = max(a, 0.8 * ringe(w, t, 3.4, 2.3, menge, 2.0));
    a *= frei * clamp(regen * 3.0, 0.0, 1.0) * 0.5;
    if (a < 0.01)
    {
        discard;
    }
    vec3 farbe = mix(uMaterial._WRIso_FallFarbe.rgb, vec3(1.0), 0.25) * uMaterial._WRIso_FallFarbe.w;
    outColor = vec4(farbe, a);
}
