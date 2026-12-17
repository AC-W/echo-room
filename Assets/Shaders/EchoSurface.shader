// Every surface is pure black until a sound reaches it.
// Each sound is a sphere that expands from where it was made (mouth, feet, bump point)
// out to a maximum radius set by its volume. A bright wavefront sweeps across surfaces;
// behind it the room's contours (edges, silhouettes, a faint grid) glow, cooling from
// white-cyan to deep blue as they fade.
Shader "Echo/Surface"
{
    Properties
    {
        _EchoColor ("Echo Color", Color) = (0.6, 0.85, 1, 1)
        _EchoReach ("Hears sounds this many times further", Float) = 1
        _EchoGlow ("Solid glow (for tiny objects)", Float) = 0
        _EchoStealth ("Not lit by its own (monster-made) sounds", Float) = 0
        _MainTex ("Pixel texture (imported models)", 2D) = "white" {}
        _UseTex ("Use the pixel texture", Float) = 0
        _Cull ("Cull (0 off: leaf cards seen from both sides, 2 back)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull [_Cull]
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            #define MAX_SOUNDS 96

            // Set from C# (EchoGame)
            float4 _SoundPos[MAX_SOUNDS];    // xyz = origin, w = start time
            float4 _SoundParams[MAX_SOUNDS]; // x = max radius, y = intensity (0 = unused), z = wave speed (negative = no occlusion), w = lifetime
            float _EchoNow;
            float4 _EchoColor;
            float _EchoReach, _EchoGlow, _EchoStealth;
            // Imported pixel-art models: their texture (point-sampled, greyscale) gives the lit surface its detail,
            // and transparent texels (leaf cut-outs) are holes
            sampler2D _MainTex;
            float _UseTex;

            // Occlusion: one distance cubemap per sound slot, rendered from the sound's origin.
            // A surface only hears a sound if nothing is between it and the origin.
            UNITY_DECLARE_TEXCUBEARRAY(_SoundDepth);
            float _EchoOcclusion;      // 1 = use _SoundDepth
            float _EchoDistancePass;   // 1 while C# renders a distance cubemap
            float4 _EchoProbePos;
            // Outdoors (the meadow): faint moonlight, a warmer palette, and haze toward the night sky
            float _EchoAmbient, _EchoCozy;

            // Raindrop splashes (meadow): every drop that lands lights a small patch where it hit
            #define MAX_DROPS 256
            float4 _RainDrops[MAX_DROPS];     // xyz = where it landed, w = when
            float4 _RainDropParams;           // x = radius, y = intensity, z = lifetime
            float _RainActive;                // 0 = skip the loop (no rain / not in the meadow)
            #define MOON_DIR normalize(float3(0.45, 0.42, -0.62))
            #define NIGHT_SKY float3(0.02, 0.025, 0.055)
            #define DEPTH_SCALE 50.0

            struct v2f
            {
                float4 pos  : SV_POSITION;
                float3 wpos : TEXCOORD0;
                float3 wn   : TEXCOORD1;
                float2 uv   : TEXCOORD2;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos  = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.wn   = UnityObjectToWorldNormal(v.normal);
                o.uv   = v.texcoord.xy;
                return o;
            }

            float gridLine (float coord, float spacing, float widthPx)
            {
                float c = coord / spacing;
                float f = abs(frac(c - 0.5) - 0.5);
                float w = max(fwidth(c), 1e-5);
                return 1 - smoothstep(0, w * widthPx, f);
            }

            float4 frag (v2f i) : SV_Target
            {
                float4 tex = float4(1, 1, 1, 1);
                if (_UseTex > 0.5)
                {
                    tex = tex2D(_MainTex, i.uv);
                    clip(tex.a - 0.5);   // cut-outs: also holes for sound occlusion
                }
                if (_EchoDistancePass > 0.5)
                    return float4(distance(i.wpos, _EchoProbePos.xyz) / DEPTH_SCALE, 0, 0, 1);

                float3 nrm = normalize(i.wn);
                float3 lookupPos = i.wpos + nrm * 0.04; // normal offset against self-occlusion

                float reveal = 0;   // lingering visibility of contours
                float front  = 0;   // the moving wavefront

                [loop]
                for (int k = 0; k < MAX_SOUNDS; k++)
                {
                    float4 p = _SoundParams[k];
                    if (p.y <= 0) continue;
                    // Sounds the monster makes are tagged by +100 on their intensity; it isn't lit by them
                    if (p.y > 50) { if (_EchoStealth > 0.5) continue; p.y -= 100; }
                    float4 s = _SoundPos[k];
                    float age = _EchoNow - s.w;
                    bool occl = p.z > 0;
                    p.z = abs(p.z);
                    // Sensitive surfaces (the little balls) hear sounds from further away and for longer
                    p.x *= _EchoReach;
                    p.w *= lerp(1, _EchoReach, 0.5);
                    if (age < 0 || age > p.w + p.x / p.z) continue;

                    float d = distance(i.wpos, s.xyz);
                    if (d > p.x) continue;

                    // Blocked surfaces still get a faint share (sound bends around edges),
                    // so table tops etc. are dimly visible from a sound on the floor.
                    float heard = 1;
                    if (_EchoOcclusion > 0.5 && occl)
                    {
                        float3 toPix = lookupPos - s.xyz;
                        float stored = UNITY_SAMPLE_TEXCUBEARRAY_LOD(_SoundDepth, float4(toPix, k), 0).r * DEPTH_SCALE;
                        float behind = length(toPix) - (stored + 0.05 + 0.03 * stored);
                        // Just behind an edge (table top seen from the floor) -> partly heard;
                        // well behind a wall (the next room) -> silent.
                        heard = 1 - saturate(behind / 0.35);
                        heard *= heard;
                        if (heard <= 0.001) continue;
                    }

                    // The reveal spreads outward at the sound's speed (no visible ring): each spot
                    // fades in softly when the sound reaches it, then fades out over the lifetime.
                    float localAge = age - d / p.z;
                    if (localAge < 0) continue;
                    // (sensitive surfaces stay bright almost to the edge of their extended reach)
                    float reach  = 1 - smoothstep(p.x * lerp(0.45, 0.8, saturate(_EchoReach - 1)), p.x, d);
                    float fadeIn = smoothstep(0, 0.35, localAge);
                    float life   = 1 - localAge / p.w;
                    if (life <= 0) continue;
                    life = life * life;

                    reveal += fadeIn * reach * life * p.y * heard;
                }

                if (_RainActive > 0.5)
                {
                    [loop]
                    for (int r = 0; r < MAX_DROPS; r++)
                    {
                        float4 dp = _RainDrops[r];
                        float dage = _EchoNow - dp.w;
                        if (dage < 0 || dage > _RainDropParams.z) continue;
                        float dd = distance(i.wpos, dp.xyz);
                        if (dd > _RainDropParams.x) continue;
                        float near = 1 - dd / _RainDropParams.x;
                        float fade = 1 - dage / _RainDropParams.z;
                        reveal += near * near * fade * fade * _RainDropParams.y;
                    }
                }

                if (reveal <= 0.002 && front <= 0.002 && _EchoAmbient <= 0) return float4(0, 0, 0, 1);
                reveal *= 1 + _EchoGlow * 1.6;   // tiny glowing objects (the balls) shine brighter
                reveal = min(reveal, 1.5);
                front  = min(front, 1.5);

                float3 n = normalize(i.wn);
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);

                // Face edges (primitive UVs run 0..1 per face) -> object outlines
                float2 fw = max(fwidth(i.uv), 1e-5);
                float2 e2 = min(i.uv, 1 - i.uv) / fw;
                float edge = _UseTex > 0.5 ? 0 : 1 - smoothstep(1.0, 2.5, min(e2.x, e2.y));   // (atlas UVs: no face edges)

                // Silhouettes of round shapes
                float rim = pow(1 - saturate(abs(dot(n, v))), 5) * 0.6;

                float lines = max(max(edge, rim), _EchoGlow);

                // Fresh echoes are white-cyan, fading ones cool to deep blue
                float heat = saturate(reveal);
                float3 deep  = _EchoColor.rgb * lerp(float3(0.25, 0.45, 0.9), float3(0.5, 0.45, 0.42), _EchoCozy);
                float3 fresh = lerp(_EchoColor.rgb, lerp(float3(1, 1, 1), float3(1, 0.9, 0.75), _EchoCozy), 0.35);
                float3 tint  = lerp(deep, fresh, heat * heat);

                // No grid: revealed surfaces glow softly (a little brighter at glancing angles, for shape),
                // and edges / silhouettes stand out on top
                float fill = 0.2 + 0.12 * (1 - saturate(abs(dot(n, v))));
                if (_UseTex > 0.5) fill = 0.06 + 0.75 * dot(tex.rgb, float3(0.299, 0.587, 0.114));   // the pixel texture is the detail
                float3 col = tint * reveal * (lines * 0.85 + fill)
                           + fresh * front * (0.18 + lines * 0.9);

                if (_EchoAmbient > 0)
                {
                    // Moonlight: soft light from the moon's side, fading out with distance into the night haze
                    float dist = distance(i.wpos, _WorldSpaceCameraPos);
                    float lambert = 0.3 + 0.7 * saturate(dot(n, MOON_DIR));
                    float3 moonCol = _EchoColor.rgb * float3(0.6, 0.66, 0.9);
                    col += moonCol * _EchoAmbient * lambert * (1 + _EchoGlow * 1.5) * (1 + rim)
                         * (1 - smoothstep(25, 70, dist))
                         * (_UseTex > 0.5 ? 1.4 * dot(tex.rgb, float3(0.299, 0.587, 0.114)) : 1);
                    col = lerp(col, NIGHT_SKY, smoothstep(20, 70, dist) * _EchoCozy);
                }
                // No colour anywhere: everything is shades of grey
                float g = dot(col, float3(0.299, 0.587, 0.114));
                return float4(g, g, g, 1);
            }
            ENDCG
        }
    }
}
