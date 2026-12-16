Shader "Acheron/UltimateRadialWave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture", 2D) = "white" {}
        _WaveCenter ("Center", Vector) = (0.5,0.5,0,0)
        _Aspect ("Aspect", Float) = 1.77778
        _Radius ("Radius", Float) = 0
        _Feather ("Feather", Float) = 0.012
        _RingWidth ("Ring width", Float) = 0.009
        _Strength ("Strength", Range(0,1)) = 0
        _RingStrength ("Ring strength", Range(0,1)) = 0
        _RingColor ("Ring color", Color) = (1,0.12,0.23,1)
        _Shatter ("Shatter progress", Range(0,1)) = 0
        _Impact ("Single impact flash", Range(0,1)) = 0
        _Burst ("Radial burst", Range(0,1)) = 0
        _FractureCenter ("Fracture center", Vector) = (0.5,0.5,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            // Global texture set by URP's Renderer2D. Do not expose as a material property.
            sampler2D _CameraSortingLayerTexture;
            float4 _WaveCenter, _RingColor;
            float _Aspect, _Radius, _Feather, _RingWidth, _Strength, _RingStrength;
            float _Shatter, _Impact, _Burst;
            float4 _FractureCenter;

            // Deterministic sites, fixed in screen space. No animated random noise.
            float2 hash22(float2 p)
            {
                float2 h = float2(dot(p, float2(127.1,311.7)), dot(p,float2(269.5,183.3)));
                return frac(sin(h) * 43758.5453);
            }
            float hash12(float2 p) { return hash22(p).x; }

            // Nearest and second-nearest cells: irregular glass-shaped faces.
            // Jitter is limited so the 3x3 neighborhood is sufficient for the nearest site.
            void cells(float2 p, out float2 site, out float2 cellId, out float gap)
            {
                float2 baseId = floor(p);
                float nearest = 1e6, second = 1e6;
                site = p; cellId = baseId;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 id = baseId + float2(x,y);
                    float2 s = id + 0.18 + hash22(id) * 0.64;
                    float2 v = s - p;
                    float dd = dot(v,v);
                    if (dd < nearest) { second = nearest; nearest = dd; site = s; cellId = id; }
                    else { second = min(second,dd); }
                }
                gap = max(0.0,sqrt(second) - sqrt(nearest));
            }
            half3 selectiveGray(half3 src)
            {
                half high = max(src.r, max(src.g, src.b));
                half low = min(src.r, min(src.g, src.b));
                half saturation = (high - low) / max(high, 0.0001);
                half hue = (src.g - src.b) / max(high - low, 0.0001);
                half keep = step(max(src.g, src.b), src.r) * (1.0 - smoothstep(0.25, 0.63, abs(hue))) * smoothstep(0.23, 0.55, saturation);
                half lum = dot(src, half3(0.2126, 0.7152, 0.0722));
                return lerp(lum.xxx, src, keep);
            }
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float4 screen : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                float2 delta = (uv - _WaveCenter.xy) * float2(_Aspect, 1);
                float d = length(delta);
                float mask = (1.0 - smoothstep(_Radius - _Feather, _Radius + _Feather, d)) * _Strength;
                float ring = (1.0 - smoothstep(_RingWidth * 0.25, _RingWidth * 2.0, abs(d - _Radius))) * _RingStrength;
                float2 sampleUV = uv;
                float edge = 0.0;
                float2 q = (uv - _FractureCenter.xy) * float2(_Aspect,1);
                float dist = length(q);
                if (_Shatter > 0.0001)
                {
                    // Work in aspect-correct coordinates so faces are not stretched.
                    // Open progressively wider gaps; reveal the live, unmodified world below.
                    const float density = 5.2;
                    float2 site, id;
                    float gap;
                    cells(q * density, site, id, gap);
                    float r = hash12(id + float2(41.2,9.7));
                    float delay = saturate(length(site / density) * 0.28 + r * 0.25);
                    float local = saturate((_Shatter - delay * 0.48) / (1.0 - delay * 0.48));
                    float opening = local * 0.62;
                    float face = smoothstep(opening, opening + 0.045, gap);
                    float remaining = 1.0 - smoothstep(0.30 + r * 0.16, 0.80 + r * 0.18, local);
                    mask *= face * remaining;
                    float2 direction = site / max(length(site),0.01);
                    // Offset only the captured image within each face; a lightweight
                    // approximation of fragments moving outward, not physical mesh shards.
                    sampleUV = saturate(uv - direction * local * (0.035 + r * 0.065) / float2(_Aspect,1));
                    edge = (1.0 - smoothstep(0.018,0.095,abs(gap-opening)))
                        * smoothstep(0.0,0.08,local) * (1.0 - smoothstep(0.45,0.94,local))
                        * face * 0.54;
                }
                half3 src = tex2D(_CameraSortingLayerTexture, sampleUV).rgb;
                half3 gray = selectiveGray(src);
                // Straight-alpha composition in premultiplied arithmetic.
                float a = ring + mask * (1.0 - ring);
                half3 premul = gray * mask * (1.0 - ring) + _RingColor.rgb * ring;
                premul = lerp(premul, half3(1.0,0.15,0.18), edge);
                a = edge + a * (1.0 - edge);

                // One short, bounded impact pulse and restrained radial streaks.
                // No alternating black/white or full-screen strobe.
                float streak = 0.0;
                if (_Burst > 0.0001 && dist > 0.0001)
                {
                    float angle = atan2(q.y,q.x);
                    float sector = (angle + 3.14159265) * 4.4563384; // 28 rays
                    float rayId = floor(sector);
                    float rayNoise = hash12(float2(rayId,71.0));
                    float ray = 1.0 - smoothstep(0.018,0.11 + rayNoise * 0.06,abs(frac(sector)-0.5));
                    float radial = smoothstep(0.09,0.24,dist) * (1.0 - smoothstep(0.62,1.28,dist));
                    streak = ray * radial * _Burst * (0.18 + rayNoise * 0.22);
                }
                premul = lerp(premul, half3(1.0,0.19,0.22), streak);
                a = streak + a * (1.0 - streak);
                float pulse = _Impact * (0.14 + 0.18 * (1.0-smoothstep(0.0,0.78,dist)));
                premul = lerp(premul, half3(1.0,0.74,0.70), pulse);
                a = pulse + a * (1.0 - pulse);
                clip(a - 0.0001);
                return half4(premul / max(a,0.0001), saturate(a));
            }
            ENDCG
        }
    }
    Fallback Off
}
