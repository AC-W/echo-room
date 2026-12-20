// Sound paints a short crest and a longer, warped afterimage on the surfaces it reaches.
Shader "Echo/Surface"
{
    Properties
    {
        [HideInInspector] _ScanSlot ("Scan slot", Float) = 0
        [HideInInspector] _Capture ("Capture", Float) = 0
        _EchoColor ("Echo Color", Color) = (0.6, 0.85, 1, 1)
        _EchoReach ("Hears sounds this many times further", Float) = 1
        _WetTile ("Rain on tile", Float) = 0
        [HideInInspector] _Tenant ("Tenant", Float) = 0
        [HideInInspector] _Coat ("Cat coat", Float) = 0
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
            float _EchoBlackout, _ScanSlot, _Capture;
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "UnityCG.cginc"
            #include "Tenant.cginc"
            float _Tenant, _Coat;

            #define MAX_SOUNDS 96

            // Set from C# (EchoGame)
            float4 _SoundPos[MAX_SOUNDS];    // xyz = origin, w = start time
            float4 _SoundParams[MAX_SOUNDS]; // x = max radius, y = intensity (0 = unused), z = wave speed (negative = no occlusion), w = lifetime
            float _SoundCurl[MAX_SOUNDS];
            float _EchoNow;
            float4 _EchoColor;
            float _EchoReach, _EchoGlow, _EchoStealth, _WetTile;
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

            // Soft interference lines bending around the origin of the strongest return.
            // World-space phase keeps a fading impression fixed when the listener turns.
            float ripples(float3 q, float pixel, float tension)
            {
                float r = length(q);
                float3 u = q / max(.04,r);
                float2 spun = float2(u.x*u.x-u.z*u.z,2*u.x*u.z);
                float curl = spun.x*sin(1.8*r + u.y*4) + spun.y*cos(1.8*r + u.y*4);
                float fold = sin(3.7*q.x + 2.1*q.y + sin(q.z*4)) * cos(q.z*2 - q.y*2);
                float phase = r*5.6 + (.28 + tension*.56)*curl + .16*fold + .06*sin(q.y*9+q.x*6);
                float bandDistance = abs(frac(phase+.5)-.5);
                float width = clamp(pixel*3.3,.012,.45);
                float fine = 1-smoothstep(.012-width,.034+width,bandDistance);
                return (fine*.72 + .28*exp2(-bandDistance*12)) * (1-smoothstep(.14,.45,width));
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

                // Only the sound probe sees the live mesh. Never let its moving
                // depth silhouette cut a hole through an earlier impression.
                clip(_ScanSlot + .5);
                if (_EchoBlackout >= 1) return float4(0,0,0,1);
                float3 nrm = normalize(i.wn);
                if (_Capture > 0)
                {
                    float3 view = normalize(_WorldSpaceCameraPos - i.wpos);
                    float contour = pow(1 - saturate(abs(dot(view,nrm))), 2.3);
                    float sheen = pow(saturate(dot(nrm,normalize(view+float3(.6,.8,-.2)))),15);
                    float g = _Capture * (.084 + .68*contour + .75*sheen + .14*abs(nrm.y));
                    return float4(g.xxx,1);
                }
                float3 lookupPos = i.wpos + nrm * 0.04; // normal offset against self-occlusion

                float strongest = 0, curlAmount = 0;
                float3 source = 0;
                float pixel = max(length(ddx(i.wpos)),length(ddy(i.wpos)));
                float reveal = 0;   // lingering visibility of contours
                float front  = 0;   // the moving wavefront

                int first = max(0, (int)_ScanSlot - 1);
                int endSlot = _ScanSlot > 0 ? first + 1 : MAX_SOUNDS;
                [loop]
                for (int k = first; k < endSlot; k++)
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

                    float localAge = age - d / p.z;
                    if (localAge < 0 || localAge >= p.w) continue;
                    float reach = 1 - smoothstep(p.x * lerp(.45,.8,saturate(_EchoReach-1)), p.x, d);
                    float life = 1 - localAge / p.w;
                    float energy = reach * p.y * heard * life * life;
                    if (energy > strongest) { strongest = energy; source = s.xyz; curlAmount = _SoundCurl[k]; }
                    // The strongest arrival wins so overlapping voices cannot flood the room.
                    float crest = smoothstep(0,.024,localAge) * (1 - smoothstep(.024,.115,localAge));
                    float tail = 1 - smoothstep(0,.05,abs(localAge-.165));
                    front = max(front, (crest + .24*tail) * energy);
                    reveal += smoothstep(0,.09,localAge) * energy;
                }

                if (_RainActive > 0.5 && _ScanSlot == 0)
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

                if (_ScanSlot > 0) clip(max(reveal, front) - .002);
                if (reveal <= 0.002 && front <= 0.002 && _EchoAmbient <= 0) return float4(0, 0, 0, 1);
                reveal *= 1 + _EchoGlow * 1.6;   // tiny glowing objects (the balls) shine brighter
                reveal = 1 - exp2(-1.9 * reveal);
                front  = min(front, 1.5);

                float3 n = normalize(i.wn);
                float3 v = normalize(_WorldSpaceCameraPos - i.wpos);

                // Face edges (primitive UVs run 0..1 per face) -> object outlines
                float2 fw = max(fwidth(i.uv), 1e-5);
                float2 e2 = min(i.uv, 1 - i.uv) / fw;
                float edge = _UseTex > 0.5 ? 0 : 1 - smoothstep(.35, 1.65, min(e2.x, e2.y));   // (atlas UVs: no face edges)

                float grazing = 1 - saturate(abs(dot(n,v)));
                float rim = grazing * grazing;
                float rings = ripples(i.wpos-source,pixel,curlAmount) * smoothstep(0,.08,strongest);
                float detail = _UseTex > .5 ? .45 + dot(tex.rgb,float3(.299,.587,.114)) : 1;
                float reflectance = clamp(dot(_EchoColor.rgb,float3(.299,.587,.114)),.32,1);
                float contour = max(max(edge, rim * .74), _EchoGlow);
                float memory = reveal * (.049 + .08*grazing + contour*.88 + rings*.43*reveal);
                float arrival = front * (.16 + .78*rings + .53*contour);
                float3 col = (memory + arrival) * reflectance * detail;
                // The balcony reflects only a sound that has reached it. Keep
                // the ripple field fixed in world space as this return fades.
                if (_WetTile > .5 && n.y > .9)
                {
                    float2 q = i.wpos.xz;
                    float2 grid = abs(frac(q/.45+.5)-.5)*.45;
                    float grout = 1-smoothstep(.002,.006+pixel,min(grid.x,grid.y));
                    float pool = sin(q.x*2.3+sin(4*q.y))+.42*sin(13*q.y+q.x)+.21*sin(25*q.x+17*q.y);
                    float wet = smoothstep(-.44,.48,pool + .6*q.y-1);
                    float2 cell = floor(q*1.6);
                    float hash = frac(sin(dot(cell,float2(36.7,81.4)))*2753.4);
                    float radius = length(frac(q*1.6)-.5+.3*float2(hash-.5,frac(hash*17)-.5));
                    float band = abs(radius-(.13+.2*hash));
                    float drop = (1-smoothstep(.004,.021+pixel,min(band,abs(band-.054))))*step(.38,hash);
                    float glint = pow(abs(sin(q.x*4.2+sin(q.y*43+q.x*8)*.35)),16);
                    col += (.17*grout+wet*(.1+.21*glint+.49*drop))*(reveal+.7*front)*(1-smoothstep(.03,.15,pixel));
                }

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
                if (_Coat > .5)
                {
                    // Broken tabby bars and a fine lay of fur that travel with
                    // the frozen mesh. Neither can light up outside the return.
                    float3 p=mul(unity_WorldToObject,float4(i.wpos,1)).xyz;
                    if (_Coat>2.5) p.z*=.089;
                    float2 fur=float2(p.x+p.z*.34,p.y+p.z*.17);
                    float fibers=TenantNoise(float2(fur.x*1360,fur.y*162));
                    float bend=TenantNoise(fur*46);
                    bool felineFace=_Coat>1.5 && _Coat<2.5;
                    float phase=felineFace?abs(p.x)*319+p.y*47 : p.z*116+p.y*33;
                    float stripe=smoothstep(.35,.93,cos(phase+2*bend+.81*fibers));
                    float white=felineFace?smoothstep(.04,.07,p.z-.5*abs(p.x)) : 0;
                    float coat=.145+.19*fibers+.55*rim+.09*bend;
                    coat=lerp(coat*(1-.71*stripe),.6,white);
                    g=(reveal+front)*coat*.79+g*.29;
                }
                if (_Tenant > .5)
                {
                    float3 face=mul(unity_WorldToObject,float4(i.wpos,1)).xyz;
                    float shape=TenantSkin(face,.5+.31*abs(dot(n,v))+.17*rim,0);
                    g=(reveal+front)*shape*.86+g*.17;
                }
                return float4(g.xxx * (1 - _EchoBlackout), 1);
            }
            ENDCG
        }
    }
}
