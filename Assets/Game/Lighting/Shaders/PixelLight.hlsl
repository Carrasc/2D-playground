// Shared by all lighting shaders. Everything is computed on the art-pixel grid (32 per unit) and in a few dithered steps,
// so light looks painted rather than smooth. The values come from LevelLighting.cs; without it everything is neutral.
#ifndef PIXEL_LIGHT_INCLUDED
#define PIXEL_LIGHT_INCLUDED
#define PPU 32.0
TEXTURE2D(_BL_AmbientMap); SAMPLER(sampler_BL_AmbientMap);
TEXTURE2D(_BL_LampMap); SAMPLER(sampler_BL_LampMap);
float4 _BL_Map;    // 1/width, 1/height of the level, ready flag
float4 _BL_Tune;   // ambient, lamps, fog, rays

float2 Snap(float2 w) { return (floor(w * PPU) + 0.5) / PPU; }

float Bayer(float2 cell)
{
    float2 p = fmod(floor(cell) + 40000.0, 4.0);
    float2 a = fmod(p, 2.0), b = floor(p * 0.5);
    float lo = a.x * 2.0 + a.y * 3.0 - a.x * a.y * 4.0;
    float hi = b.x * 2.0 + b.y * 3.0 - b.x * b.y * 4.0;
    return (lo * 4.0 + hi + 0.5) / 16.0;
}

// Reduces brightness to n steps and keeps the hue; mixes neighbouring steps only close to their border
float Steps(float v, float n, float bayer) { return floor(v * n + 0.5 + (bayer - 0.5) * 0.3) / n; }
float3 StepsColor(float3 c, float n, float bayer)
{
    float m = max(c.r, max(c.g, c.b));
    return c * (Steps(m, n, bayer) / max(m, 0.001));
}

float Hash21(float2 p) { p = frac(p * float2(0.1031, 0.1130)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + 1), f.x), f.y);
}

float Flicker(float phase)
{
    float t = _Time.y * 1.7 + phase * 37.0;
    return 0.94 + 0.05 * sin(t) + 0.035 * sin(t * 2.7 + 1.3) - 0.05 * step(0.93, Noise(float2(t * 1.9, phase * 91.0)));
}

void LevelLight(float2 world, out float3 ambient, out float3 lamp)
{
    float2 w = Snap(world);
    float b = Bayer(w * PPU * 0.5);   // 2x2 pixel dither clusters
    float2 uv = w * _BL_Map.xy;
    float4 l = SAMPLE_TEXTURE2D(_BL_LampMap, sampler_BL_LampMap, uv);
    ambient = StepsColor(SAMPLE_TEXTURE2D(_BL_AmbientMap, sampler_BL_AmbientMap, uv).rgb * 2.0, 9.0, b) * _BL_Tune.x;
    lamp = StepsColor(l.rgb * Flicker(l.a), 9.0, b) * _BL_Tune.y;
    ambient = lerp(1.0, ambient, _BL_Map.z);
    lamp *= _BL_Map.z;
}
#endif
