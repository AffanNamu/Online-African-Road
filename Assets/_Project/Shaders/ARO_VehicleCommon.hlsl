// The light of a vehicle, shared by ARO/Vehicle (bodywork and cabin) and ARO/VehicleGlass. The project shades in the gamma colour space; a car lit that way looks like plastic, so these shaders square the
// colours, light them as light adds up in the world, and take the root at the end. The surroundings a car reflects are worked out, not photographed: the sky of the hour (set by VehicleSky), a line of
// houses that slides past as the car moves, and the road. That is what makes paint and glass read as real, and it costs a phone a few instructions instead of a cube map.
#ifndef ARO_VEHICLE_COMMON
#define ARO_VEHICLE_COMMON

float4 _AroSkyZenith, _AroSkyMid, _AroSkyHorizon, _AroGround;     // display-referred, as TimeOfDay sets the sky (w of _AroGround: how much of a street stands around, 0 in the Garage)

// Where a point of a vehicle lies on the screen, reckoned from the eye. A map is up to 20 km wide, and there a place in the world is only known to a millimetre: two pieces that lie closer than that came through each other in slivers
// (the leather of a steering wheel, the picture on the tablet). So only the way from the eye to the point is turned, and the eye's own place is added once, the same for every point. `nearer`: metres towards the eye.
float4 ClipFromEye(float3 at, float nearer)
{
    float4x4 m = GetObjectToWorldMatrix(); float3 eye = GetCameraPositionWS(), way = mul((float3x3)m, at) + (m._m03_m13_m23 - eye); way *= 1.0 - nearer / max(0.05, length(way));
    return mul(GetWorldToHClipMatrix(), float4(eye, 1.0)) + mul(GetWorldToHClipMatrix(), float4(way, 0.0));
}

float3 Lin(float3 c) { return c * c; }
float3 Shown(float3 c) { c = c / (1.0 + max(0.0, max(c.r, max(c.g, c.b)) - 0.9) * 0.55); return sqrt(max(c, 0.0)); }      // a soft shoulder: a hot highlight does not burn to a flat patch

float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

// What a ray leaving `p` in direction `d` meets, linear light. `rough` 0 is a mirror, 1 a matt surface that sees everything at once.
float3 Surroundings(float3 d, float rough, float3 p)
{
    float soft = 0.015 + rough * 0.75;
    float up = saturate(d.y);
    float3 sky = lerp(_AroSkyHorizon.rgb, _AroSkyMid.rgb, smoothstep(0.0, 0.30, up));
    sky = lerp(sky, _AroSkyZenith.rgb, smoothstep(0.25, 0.95, up));
    float sharp = saturate(1.0 - rough * 2.2) * _AroGround.w;
    if (sharp > 0.0)
    {
        float2 flat2 = d.xz / max(length(d.xz), 0.05);
        float cloud = Noise((p.xz * 0.02 + d.xz / (up + 0.18)) * 1.7);
        sky += (cloud - 0.45) * 0.16 * sharp * smoothstep(0.05, 0.3, up) * _AroSkyMid.rgb;
        float2 wall = p.xz + flat2 * 15.0;                          // the houses stand about fifteen metres away
        float along = wall.x * 0.11 + wall.y * 0.13;
        float roof = 0.07 + 0.17 * Hash(float2(floor(along), 3.0)) * step(0.22, Hash(float2(floor(along), 9.0)));
        float inHouse = smoothstep(roof + soft * 0.6, roof - soft * 0.6, d.y);
        float3 house = _AroSkyHorizon.rgb * lerp(0.42, 0.74, Hash(float2(floor(along), 5.0)));
        sky = lerp(sky, house, inHouse * sharp * 0.85);
    }
    float3 road = _AroGround.rgb;
    return Lin(lerp(road, sky, smoothstep(-soft, soft * 0.6, d.y)));
}

// A blue sky in red lacquer turns it pink on a screen, which an eye on the street corrects for: the reflection keeps its light and gives up half its colour.
float3 White(float3 c) { return lerp(dot(c, float3(0.3, 0.59, 0.11)).xxx, c, 0.45); }

float Fresnel(float ndv) { float a = 1.0 - ndv; float b = a * a; return b * b * a; }

// GGX highlight, clamped: a phone's 16-bit floats and a mirror-smooth surface do not go together.
float Highlight(float3 n, float3 v, float3 l, float rough)
{
    float3 h = SafeNormalize(l + v); float nh = saturate(dot(n, h)), lh = saturate(dot(l, h)); float a = max(rough * rough, 0.0025), a2 = a * a;
    float q = nh * nh * (a2 - 1.0) + 1.0; return min(a2 / (q * q * max(0.1, lh * lh) * (rough * 4.0 + 2.0)), 60.0);
}
#endif
