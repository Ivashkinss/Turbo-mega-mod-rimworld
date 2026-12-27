#version 450

layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _WR_Eis;
    float _WR_EisModus; // @default = 0.0
    vec4 _WR_Snow;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _WR_EisMaske;
layout(set = 2, binding = 3) uniform sampler2D _WR_SnowTex; // @default = black
layout(set = 2, binding = 4) uniform sampler2D _WR_EisSchnee;
layout(set = 2, binding = 5) uniform sampler2D _WR_EisSchneeMakro;
layout(set = 2, binding = 6) uniform sampler2D _WR_EisSchneeZusatz;

float streu(vec2 p)
{
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float rausch(vec2 p)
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

vec4 karte(vec2 w)
{
    vec2 groesse = uMaterial._WR_Eis.xy;
    return texture(_WR_EisMaske, vec2(w.x / groesse.x, 1.0 - w.y / groesse.y));
}

void main()
{
    vec2 w = vUv * uMaterial._WR_Eis.xy;
    vec2 zug = vec2(rausch(w * 0.33), rausch(w * 0.33 + 31.7)) - 0.5;
    vec2 fein = vec2(rausch(w * 1.4 + 5.0), rausch(w * 1.4 + 77.0)) - 0.5;
    vec2 weit = vec2(rausch(w * 0.13 + 9.0), rausch(w * 0.13 + 53.0)) - 0.5;
    vec2 v = w + weit * 2.6 + zug * 1.3 + fein * 0.3;
    vec4 summe = vec4(0.0);
    for (int x = -1; x <= 1; x++)
    {
        for (int z = -1; z <= 1; z++)
        {
            summe += karte(v + vec2(float(x), float(z)) * 0.75);
        }
    }
    summe /= 9.0;
    float m = summe.r;
    float nass = smoothstep(0.35, 0.6, karte(w).b);
    float decke = smoothstep(0.1, 0.2, m) * nass;
    bool oben = uMaterial._WR_EisModus > 0.5;
    if (decke < (oben ? 0.5 : 0.01))
    {
        discard;
    }
    vec3 farbe = texture(_MainTex, w * uMaterial._WR_Eis.z).rgb;
    if (uMaterial._Color.a < 0.99)
    {
        outColor = vec4(mix(vec3(0.3, 0.52, 0.62), farbe, 0.2) * uMaterial._Color.rgb, decke);
        return;
    }
    farbe *= mix(vec3(1.0), vec3(0.8, 0.87, 0.94), summe.g);
    float rand = 1.0 - smoothstep(0.24, 0.55, m);
    farbe = mix(farbe, vec3(0.93, 0.96, 0.98), rand * (0.3 + 0.25 * rausch(w * 3.1)));
    if (oben)
    {
        if (uMaterial._WR_Snow.y > 0.0)
        {
            float schnee = clamp(uMaterial._WR_Snow.x * texture(_WR_SnowTex, vec2(w.x * uMaterial._WR_Snow.y, 1.0 - w.y * uMaterial._WR_Snow.z)).r, 0.0, 1.0);
            farbe = mix(farbe, vec3(0.92, 0.94, 0.97), schnee);
        }
        outColor = vec4(farbe, 1.0);
        return;
    }
    float eisA = decke * mix(0.82, 1.0, smoothstep(0.24, 0.5, m));
    float tiefe = clamp(summe.a / max(m, 0.2), 0.0, 1.0);
    if (tiefe > 0.01)
    {
        vec2 uv = w / 16.0;
        uv.y = -uv.y;
        vec4 haupt = texture(_WR_EisSchnee, uv) * texture(_WR_EisSchneeMakro, uv / 4.0);
        float zusatz = texture(_WR_EisSchneeZusatz, uv / 2.0).r * 0.333 + texture(_WR_EisSchneeZusatz, uv).g * 0.333 + texture(_WR_EisSchneeZusatz, uv * 8.0).b * 0.333;
        float sa = haupt.a * tiefe;
        float stufe = zusatz * 0.4 + sa * 0.6;
        float mul = stufe > 0.65 ? 1.0 : (stufe > 0.4 ? 0.9 : (stufe > 0.18 ? 0.75 : 0.6));
        sa = clamp(sa * mul, 0.0, 1.0);
        farbe = mix(farbe, haupt.rgb, sa);
        eisA = mix(eisA, decke, sa);
    }
    outColor = vec4(farbe, eisA);
}
