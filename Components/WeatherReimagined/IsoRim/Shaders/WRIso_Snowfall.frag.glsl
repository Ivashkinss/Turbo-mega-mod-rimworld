#version 450

layout(location = 1) in vec2 vUv;

layout(location = 0) out vec4 outColor;

layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color;      // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _WRIso_Fall;
    vec4 _WRIso_FallAnker;
    vec4 _WRIso_Sturm;
    vec4 _WRIso_FallFarbe;
    vec4 _WRIso_Boden;
    vec4 _WRIso_BodenU;
    vec4 _WRIso_BodenH;
    vec4 _IsoFloorGlow;
} uMaterial;

layout(set = 2, binding = 1) uniform sampler2D _MainTex;
layout(set = 2, binding = 2) uniform sampler2D _WRIso_Dach;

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

float schicht(vec2 q, vec2 d, float t, float feld, float tempo, float par, float menge, float weich, float nr)
{
    float streck = uMaterial._WRIso_FallAnker.w;
    vec2 r0 = (q - uMaterial._WRIso_FallAnker.xy * par) / (uMaterial._WRIso_Fall.z * feld);
    vec2 p = vec2(dot(r0, vec2(-d.y, d.x)), dot(r0, d) / streck);
    p.y -= uMaterial._WRIso_Sturm.x * tempo / (feld * streck);
    p.x += nr * 13.7;
    vec2 zelle = floor(p);
    vec2 f = fract(p);
    float z1 = streu(zelle + nr * 31.0);
    if (z1 > menge)
    {
        return 0.0;
    }
    float z2 = streu(zelle.yx + 7.3 + nr);
    float z3 = streu(zelle + 91.7);
    float gross = mix(1.2, 0.8, clamp((streck - 1.0) / 2.5, 0.0, 1.0));
    float r = (0.11 + 0.1 * z2) * gross;
    vec2 mitte = vec2(0.3 + 0.4 * z2, 0.3 + 0.4 * z3);
    mitte.x += 0.07 * sin(t * (0.7 + z2) + z1 * 40.0);
    mitte.y += 0.03 * sin(t * (0.5 + z3) + z2 * 23.0);
    float a = length(f - mitte) / r;
    float kern = 1.0 - smoothstep(weich, 1.0, a);
    return kern * kern * (0.65 + 0.35 * z3);
}

float strich(vec2 q, vec2 d, float feld, float tempo, float par, float menge, float nr)
{
    float quer = 0.22;
    float lang = 2.4;
    vec2 r0 = (q - uMaterial._WRIso_FallAnker.xy * par) / (uMaterial._WRIso_Fall.z * feld);
    vec2 p = vec2(dot(r0, vec2(-d.y, d.x)) / quer, dot(r0, d) / lang);
    p.y -= uMaterial._WRIso_Sturm.w * tempo / (feld * lang);
    p.x += nr * 17.3;
    vec2 zelle = floor(p);
    vec2 f = fract(p);
    float z1 = streu(zelle + nr * 53.0);
    if (z1 > menge)
    {
        return 0.0;
    }
    float z2 = streu(zelle.yx + 3.1 + nr);
    float z3 = streu(zelle + 47.9);
    float breite = max(0.1, 0.0011 / (uMaterial._WRIso_Fall.z * feld * quer));
    float seite = 1.0 - smoothstep(breite * 0.4, breite, abs(f.x - (0.2 + 0.6 * z2)));
    float laengs = smoothstep(0.05, 0.6, f.y) * (1.0 - smoothstep(0.88, 1.0, f.y));
    return seite * laengs * (0.45 + 0.55 * z3);
}

void main()
{
    float schnee = uMaterial._WRIso_Fall.y;
    float regen = uMaterial._WRIso_Sturm.z;
    float dunst = uMaterial._WRIso_Sturm.y;
    if (schnee < 0.01 && regen < 0.01 && dunst < 0.01)
    {
        discard;
    }
    float t = uMaterial._WRIso_Fall.x;
    float hell = uMaterial._WRIso_FallFarbe.w;
    vec2 q = vec2(vUv.x * uMaterial._WRIso_Fall.w, vUv.y);
    float a = 0.0;
    float frei = 1.0;
    if (uMaterial._WRIso_Boden.z > 0.0)
    {
        vec2 boden = uMaterial._WRIso_Boden.xy + vUv.x * uMaterial._WRIso_BodenU.xy + vUv.y * uMaterial._WRIso_BodenU.zw;
        vec4 fg = uMaterial._IsoFloorGlow;
        int oben = (fg.x > 0.5 && fg.y > 0.0 && fg.z > 0.5) ? int(clamp(fg.w - 1.0, 0.0, fg.x) + 0.5) : 0;
        float hoehe = fg.y > 0.0 ? fg.y : 1.0;
        bool fertig = false;
        for (int k = 16; k >= 0; k--)
        {
            if (k > oben || fertig)
            {
                continue;
            }
            float vorher = -1.0;
            for (int s = 0; s <= 4; s++)
            {
                vec2 p = boden + (float(k + 1) - float(s) * 0.25) * hoehe * uMaterial._WRIso_BodenH.xy;
                if (k > 0 && (p.y < 0.0 || p.y >= fg.z))
                {
                    continue;
                }
                p.y += float(k) * fg.z;
                vec4 zelle = texture(_WRIso_Dach, vec2(p.x * uMaterial._WRIso_Boden.z, 1.0 - p.y * uMaterial._WRIso_Boden.w));
                bool mauer = zelle.b > 0.25 && zelle.b < 0.75;
                if (s == 0 && zelle.a < 0.5)
                {
                    frei = 0.0;
                    fertig = true;
                    break;
                }
                if (s < 4 && mauer)
                {
                    frei = vorher >= 0.0 ? vorher : zelle.a;
                    fertig = true;
                    break;
                }
                if (s == 4 && (k == 0 || zelle.b > 0.25 || zelle.a < 0.5))
                {
                    frei = zelle.a;
                    fertig = true;
                    break;
                }
                vorher = zelle.a;
            }
        }
    }
    vec2 d = normalize(vec2(-uMaterial._WRIso_FallAnker.z, -1.0));
    if (schnee >= 0.01)
    {
        float menge = clamp(schnee, 0.05, 0.95);
        a = 0.5 * schicht(q, d, t, 0.28, 1.0, 0.9, menge, 0.35, 1.0);
        a = max(a, 0.62 * schicht(q, d, t, 0.4, 1.4, 1.0, menge, 0.3, 2.0));
        a = max(a, 0.75 * schicht(q, d, t, 0.58, 1.9, 1.25, menge, 0.25, 3.0));
        a = max(a, 0.85 * schicht(q, d, t, 0.85, 2.5, 1.55, menge * 0.9, 0.2, 4.0));
        a = max(a, 0.5 * schicht(q, d, t, 1.5, 3.3, 2.0, menge * 0.45, 0.0, 5.0));
        a *= clamp(schnee * 4.0, 0.0, 1.0) * frei;
    }
    if (dunst >= 0.01)
    {
        vec2 w = vec2(dot(q, vec2(-d.y, d.x)), dot(q, d));
        float zug = uMaterial._WRIso_Sturm.x * uMaterial._WRIso_Fall.z;
        float zieh = clamp((uMaterial._WRIso_FallAnker.w - 1.0) / 2.0, 0.0, 1.0);
        vec2 mass = mix(vec2(2.2, 1.8), vec2(5.0, 1.2), zieh);
        float n = rausch(vec2(w.x * mass.x, w.y * mass.y - zug * 1.6)) * 0.6 + rausch(vec2(w.x * mass.x * 2.2 + 7.0, w.y * mass.y * 2.2 - zug * 2.6)) * 0.4;
        float schleier = dunst * (0.45 + 0.75 * n);
        a = a + schleier * (1.0 - a);
    }
    vec3 farbe = vec3(0.96, 0.98, 1.0) * hell;
    if (regen >= 0.01)
    {
        vec2 dr = normalize(vec2(0.25, -1.0));
        float menge = clamp(0.25 + 0.4 * regen, 0.2, 0.95);
        float b = 0.45 * strich(q, dr, 0.5, 1.0, 0.9, menge, 1.0);
        b = max(b, 0.6 * strich(q, dr, 0.8, 1.5, 1.1, menge, 2.0));
        b = max(b, 0.75 * strich(q, dr, 1.3, 2.2, 1.5, menge * 0.7, 3.0));
        if (regen > 1.0)
        {
            b = max(b, 0.6 * strich(q, dr, 0.65, 1.25, 1.0, menge, 4.0));
            b = max(b, 0.7 * strich(q, dr, 1.05, 1.9, 1.3, menge * 0.8, 5.0));
        }
        b *= clamp(regen * 3.0, 0.0, 1.0) * 0.8 * frei;
        vec3 nass = uMaterial._WRIso_FallFarbe.rgb * hell;
        farbe = mix(nass, farbe, a / max(a + b, 0.0001));
        a = max(a, b);
    }
    float maske = texture(_MainTex, vec2(0.5, 0.5)).a;
    outColor = vec4(farbe, a * maske);
}
