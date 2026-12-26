// The marks of a crash: up to six dents pressed into the bodywork (VehicleDamageLook says where). Shared by the passes of ARO/Vehicle, so the shadow and the depth follow the dented body.
#ifndef ARO_VEHICLE_DENTS
#define ARO_VEHICLE_DENTS

float DentNoise(float3 p) { return sin(p.x * 17.0 + 1.3 * sin(p.y * 13.0)) * sin(p.y * 19.0 + 1.7 * sin(p.z * 11.0)) * sin(p.z * 15.0 + 1.1 * sin(p.x * 23.0)); }

// `at`: middle of the blow (vehicle space) and its reach; `push`: the way the sheet went and how deep (metres). The dent is widest on the skin and reaches little into the vehicle, so the cabin behind it stays whole.
void OneDent(float4 at, float4 push, float3 p0, inout float3 p, inout float3 n, inout float scar)
{
    float3 d = p0 - at.xyz; float along = dot(d, push.xyz); float3 side = d - push.xyz * along; float r = length(side);
    float f = saturate(1.0 - (r + max(along, 0.0) * 1.5 + max(-along, 0.0) * 0.6) / at.w); if (f <= 0.0) return;
    float s = f * f * (3.0 - 2.0 * f), folds = DentNoise(p0 * 1.6), fine = DentNoise(p0 * 4.3 + 2.0);
    p += push.xyz * push.w * s * (0.80 + 0.45 * folds + 0.14 * fine);                 // along the blow only: what lies on the sheet (a badge, the letters of the plate) goes with it
    float3 out1 = r > 0.001 ? side / r : 0.0; float hurt = saturate(push.w / 0.12);
    n = normalize(n + out1 * (6.0 * f * (1.0 - f)) * push.w / at.w * 1.4 + float3(cos(p0.y * 31.0 + folds * 4.0), sin(p0.x * 27.0 + p0.z * 19.0), cos(p0.x * 23.0 - p0.y * 17.0)) * 0.42 * s * hurt);
    scar = max(scar, smoothstep(0.25, 0.85, f) * hurt);
}

#define ARO_DENTS(p, n, scar) \
    if (_DentCount > 0.5) { float3 p0 = p; OneDent(_DentAt0, _DentPush0, p0, p, n, scar); \
        if (_DentCount > 1.5) OneDent(_DentAt1, _DentPush1, p0, p, n, scar); if (_DentCount > 2.5) OneDent(_DentAt2, _DentPush2, p0, p, n, scar); if (_DentCount > 3.5) OneDent(_DentAt3, _DentPush3, p0, p, n, scar); \
        if (_DentCount > 4.5) OneDent(_DentAt4, _DentPush4, p0, p, n, scar); if (_DentCount > 5.5) OneDent(_DentAt5, _DentPush5, p0, p, n, scar); }
#endif
