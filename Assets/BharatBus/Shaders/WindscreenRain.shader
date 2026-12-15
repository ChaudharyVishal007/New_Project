// Bharat Bus Simulator, P1-05 (project-owned). Purpose: rain drops on the outside of the windscreen, seen from the driver's seat (BusWipers draws it in the cabin view
// only). UV is in metres on the glass (x across, y up the glass from its bottom edge).
// Each wiper sweeps theta(phase) = thetaMax * (1 - cos(2 pi phase)) / 2. For a pixel at angle a inside a blade's ring,
// the blade passed it at phase_up = acos(1 - 2a/thetaMax) / 2pi and phase_down = 1 - phase_up; the time since the most
// recent pass fades the drops back in over _Regrow seconds.
// Target: URP 17 Forward, Android Vulkan/GLES3. Budget: 1 texture sample, ~40 ALU per pixel, no keywords (1 variant),
// drawn only in the cabin view while it rains (one quad). Branch-free: ring/angle limits are step() masks.
Shader "BharatBus/WindscreenRain"
{
    Properties
    {
        _DropTex ("Drops (RGBA, tiling)", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.82, 0.86, 0.9, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.55
        _Wet ("Wet", Range(0, 1)) = 0
        _WiperPhase ("Wiper phase", Range(0, 1)) = 0
        _WiperActive ("Wiper active", Float) = 0
        _SinceStop ("Seconds since the wipers parked", Float) = 999
        _Regrow ("Regrow seconds", Float) = 1.6
        _Spindle0 ("Spindle 0 (uv m)", Vector) = (-0.94, 0.12, 0, 0)
        _Spindle1 ("Spindle 1 (uv m)", Vector) = (0.10, 0.12, 0, 0)
        _Reach ("Blade r min, r max, theta max (rad), period (s)", Vector) = (0.08, 0.92, 1.43, 1.25)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_DropTex); SAMPLER(sampler_DropTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _DropTex_ST;
                half4 _Tint;
                half _Opacity, _Wet, _WiperPhase, _WiperActive, _SinceStop, _Regrow;
                float4 _Spindle0, _Spindle1, _Reach;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }

            // seconds since a blade last wiped this point; a large value outside the blade's ring (branch-free)
            static const float kNeverWiped = 1e4;
            float SinceWipe(float2 p, float2 spindle)
            {
                float2 d = p - spindle;
                float r = length(d);
                float a = atan2(d.y, d.x);                              // 0 = parked (+x), up = +y
                float thetaMax = _Reach.z, period = _Reach.w;
                float inside = step(_Reach.x, r) * step(r, _Reach.y) * step(0.0, a) * step(a, thetaMax);
                float up = acos(clamp(1.0 - 2.0 * a / thetaMax, -1.0, 1.0)) / (2.0 * PI);   // blade reaches angle a going up
                float down = 1.0 - up;                                               // ... and coming back down
                float ph = _WiperPhase;
                // most recent pass in phase units: down if past it, else up if past it, else last cycle's down pass
                float last = lerp(lerp(down - 1.0, up, step(up, ph)), down, step(down, ph));
                float t = (ph - last) * period + (1.0 - step(0.5, _WiperActive)) * _SinceStop;
                return lerp(kNeverWiped, t, inside);
            }

            half4 frag(V i) : SV_Target
            {
                half4 drop = SAMPLE_TEXTURE2D(_DropTex, sampler_DropTex, i.uv * _DropTex_ST.xy + _DropTex_ST.zw);
                float since = min(SinceWipe(i.uv, _Spindle0.xy), SinceWipe(i.uv, _Spindle1.xy));
                half cover = saturate(since / max(0.05, _Regrow));
                half alpha = drop.a * _Opacity * _Wet * cover;
                return half4(drop.rgb * _Tint.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
