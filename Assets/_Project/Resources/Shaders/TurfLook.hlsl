// What the ground looks like at one point, before lighting. Shared by Turf.shader and the browser preview in
// Tools/turf_preview, so keep it to plain math that reads the same in HLSL and GLSL (float2, lerp, frac, saturate).
// The includer defines TURF_FIELD(uv), TURF_FIELD_LOD(uv, lod), TURF_BLADE(uv) and TURF_NOISE(uv).
//
// p         yards: x across from the middle, y (the world's z) up the field from the home goal line
// uvField   the painted field: rgb = grass, end zone and logo colors, a = how much white paint
// toCam     unit vector from the ground to the camera
// texel     painted-field texels per screen pixel (below 1 when the camera is close)
// yardsPx   yards per screen pixel, for soft stripe edges
void TurfLook(float2 p, float2 uvField, float3 toCam, float texel, float yardsPx, out float3 albedo, out float3 normal, out float smoothness)
{
    float4 field = TURF_FIELD(uvField);
    // the same blades at two sizes, turned so the repeats never line up
    float4 fine = TURF_BLADE(p * 1.25);
    float4 tuft = TURF_BLADE(float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.31 + 0.37);
    float4 n = TURF_NOISE(p * 0.0165 + _FieldHalf.w);
    float4 n2 = TURF_NOISE(p.yx * 0.083 + 0.19 + _FieldHalf.w * 1.7);
    float inside = step(abs(p.x), _FieldHalf.x) * step(-10.0, p.y) * step(p.y, 110.0);
    float play = inside * step(0.0, p.y) * step(p.y, 100.0);

    float3 c = field.rgb;
    // grass reads as olive, not as paint: pull only the greens back
    float green = saturate((c.g - max(c.r, c.b)) * 9.0) * (1.0 - step(0.5, field.a));
    c = lerp(c, dot(c, float3(0.3, 0.6, 0.1)) * float3(0.68, 1.16, 0.34), green * 0.72);
    float blade = (fine.r - 0.5) * 1.5 + (tuft.r - 0.5) * 0.75;

    // mowing: blades lie away from the mower, so a stripe is light seen from one end and dark from the other
    float q = frac(p.y * 0.1 + 0.25);
    float stripe = clamp((0.25 - abs(q - 0.5)) * 10.0 / max(yardsPx, 0.16) + (tuft.r - 0.5) * 1.5, -1.0, 1.0);
    float r = frac(p.x / 10.66 + 0.25);
    float cross_ = clamp((0.25 - abs(r - 0.5)) * 10.66 / max(yardsPx, 0.16), -1.0, 1.0);
    float along = toCam.z / max(length(toCam.xz), 0.05) * saturate(1.4 - toCam.y);
    c *= 1.0 + inside * (stripe * _Mow.x * (0.55 + 0.45 * abs(along)) + cross_ * _Mow.y);

    // patches of thicker, thinner and drier grass
    c *= 1.0 + (n.r - 0.5) * _Patch + (n2.r - 0.5) * _Patch * 0.7;
    c = lerp(c, c * float3(1.35, 1.12, 0.75), saturate((n.g - 0.45) * 1.6 + (fine.g - 0.4) * 0.8) * _Patch * 0.9);
    // blade shadow and highlight
    c *= max(0.25, 1.0 + blade * _Blade);

    // wear between the hashes, worst at midfield: thin dry grass, then bare soil
    float lane = saturate(1.0 - abs(p.x) / (_FieldHalf.y + 4.0));
    float mid = saturate(1.0 - abs(p.y - 50.0) / 62.0);
    float wear = play * lane * (0.4 + 0.6 * mid) * saturate(n2.g * 2.4 - 0.75) * _Wear;
    float thin = saturate(wear * 1.5 + (tuft.r - 0.5) * 0.5 * step(0.001, wear));
    float soil = smoothstep(0.55, 0.85, wear + (fine.r - 0.5) * 0.55 + (tuft.r - 0.5) * 0.35);
    c = lerp(c, float3(0.25, 0.27, 0.11) * (1.0 + blade * 0.5), thin * 0.38);
    c = lerp(c, float3(0.19, 0.135, 0.08) * (1.0 + blade * 0.35), soil * 0.7);

    // white paint sits on the blades: close up its edge breaks along them, far away it stays a clean line
    float crisp = saturate(1.0 - texel);
    float paint = lerp(field.a, smoothstep(0.32, 0.68, field.a + (fine.r - 0.5) * 0.5 * step(0.02, field.a)), crisp);
    paint *= 1.0 - 0.45 * soil - 0.15 * thin;
    c = lerp(c, float3(0.86, 0.87, 0.85) * (1.0 + blade * 0.22), paint);

    // the shadow a canopy throws on the field
    float shade = smoothstep(0.0, 1.0, saturate((p.x - _FieldHalf.z) * 0.25 + 0.5));
    c = lerp(c, c * float3(0.5, 0.53, 0.64), shade);

    float bump = _Bump;
    smoothness = 0.06 + 0.04 * fine.r;

    // rain: wet grass is darker and shines; water stands where the ground is low, most of all where it is worn
    float pool = _Wet * smoothstep(0.58, 0.82, n2.b + wear * 0.3 + (tuft.r - 0.5) * 0.1) * (1.0 - 0.6 * paint);
    c *= 1.0 - _Wet * (0.26 - 0.12 * paint);
    c = lerp(c, c * float3(0.8, 0.82, 0.84), pool);
    smoothness = lerp(smoothness, 0.42 + 0.08 * fine.r, _Wet);
    smoothness = lerp(smoothness, 0.7, pool);
    bump *= (1.0 - 0.45 * _Wet) * (1.0 - 0.9 * pool);

    // snow: it lies in patches with grass showing through; the crew keeps the lines, hashes, numbers and
    // end zones swept, and it is gray enough for white jerseys to stand out
    float d5 = abs(p.y - floor(p.y * 0.2 + 0.5) * 5.0);
    float swept = max(play * (1.0 - smoothstep(0.1, 0.8, d5 + (n2.r - 0.5) * 0.7)), saturate(TURF_FIELD_LOD(uvField, 3.0).a * 2.5));
    float lie = _Snow + (n.r - 0.5) * 0.9 + (n2.g - 0.5) * 0.9 + (tuft.r - 0.5) * 0.35 + (fine.r - 0.5) * 0.2;
    lie -= swept * 0.45 + (inside - play) * 0.3 + play * lane * 0.22;
    float snow = smoothstep(0.3, 1.05, lie) * step(0.001, _Snow);
    c = lerp(c, float3(0.26, 0.28, 0.315) * (1.0 + (tuft.r - 0.5) * 0.3 + (fine.r - 0.5) * 0.12), snow * 0.85);
    smoothness = lerp(smoothness, 0.22, snow);
    bump *= 1.0 - 0.6 * snow;

    float2 slope = (fine.ba - 0.5) * 1.3 + (tuft.ba - 0.5) * 0.9;
    normal = normalize(float3(slope.x * bump, 1.0, slope.y * bump));
    albedo = saturate(c);
}

// How much of the gray sky a wet field throws back, added after lighting: faint underfoot, stronger toward the far end,
// most where water stands. Plain gray on purpose: real reflections put the stands' reds in the puddles.
float TurfSheen(float3 toCam, float smoothness)
{
    float graze = pow(1.0 - saturate(toCam.y), 3.0);
    float water = saturate((smoothness - 0.40) * 3.3);
    return _Wet * graze * (0.28 + 0.60 * water);
}
