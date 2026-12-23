// Bharat Bus Simulator (project-owned). Automotive glass for every vehicle: tint that deepens at shallow angles, Fresnel reflections
// of the zone probe or sky, sun glint, light dust. Both faces are drawn: seen from outside the far windows tint too, so a cabin never looks
// like a row of empty holes; seen from the driver's seat the same pane is clear with faint reflections.
// _BaseColor.a = opacity of one pane seen straight on (linear light), as in glTF, so vehicle packages keep their own tint.
// Target: URP 17 Forward, Android Vulkan/GLES3. One cubemap sample, no lights loop, no shadows; variants: fog only.
Shader "BharatBus/VehicleGlass"
{
    Properties
    {
        _BaseColor ("Tint (a = opacity of one pane)", Color) = (0.02, 0.025, 0.03, 0.6)
        _InsideOpacity ("Opacity seen from inside", Range(0, 1)) = 0.2
        _CabinShade ("Cabin shade seen from outside", Range(0, 1)) = 0.35
        _Smoothness ("Smoothness", Range(0, 1)) = 0.95
        _Reflect ("Reflection outside", Range(0, 2)) = 1
        _ReflectInside ("Reflection inside", Range(0, 1)) = 0.12
        _Dust ("Dust", Range(0, 0.3)) = 0.02
        [HideInInspector] _DriverView ("Seen from the driver's seat (thick panes)", Float) = 0
        [HideInInspector] _Surface ("Surface", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _InsideOpacity, _CabinShade, _Smoothness, _Reflect, _ReflectInside, _Dust, _DriverView, _Surface, _Cull;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; half fog : TEXCOORD2; half3 sky : TEXCOORD3; half3 ground : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.ws = TransformObjectToWorld(i.pos.xyz); o.pos = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.fog = ComputeFogFactor(o.pos.z);
                o.sky = SampleSH(half3(0, 1, 0)); o.ground = SampleSH(half3(0, -1, 0)); return o;
            }

            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half outside = front ? 1.0 - _DriverView : 0.0;
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws), n = normalize(i.n) * (front ? 1.0 : -1.0);
                half nv = saturate(dot(n, v));
                // path through the pane (refractive index 1.5): tint deepens at shallow angles
                half path = 1.0 / sqrt(1.0 - (1.0 - nv * nv) * 0.444);
                half clear = pow(max(1.0 - lerp(_InsideOpacity, _BaseColor.a, outside), 0.001), path);
                clear *= lerp(1.0, 1.0 - _CabinShade, outside);                  // roof and body keep a real cabin darker than the open air
                // both surfaces of the pane reflect: 8 % straight on, all of it at grazing angles
                half inv = 1.0 - nv, inv2 = inv * inv, fr = 0.08 + 0.92 * inv2 * inv2 * inv;
                half3 r = reflect(-v, n);
                half3 env = GlossyEnvironmentReflection(r, 1.0 - _Smoothness, 1.0);
                // the sky cubemap has no land: below the horizon the pane mirrors ground and slopes
                half land = smoothstep(0.03, -0.05, r.y - 0.05 * sin(atan2(r.x, r.z) * 5.0) * sin(atan2(r.x, r.z) * 2.0 + 1.0));
                env = lerp(env, i.sky * half3(0.20, 0.22, 0.17), land * 0.8);
                half k = lerp(_ReflectInside, _Reflect, outside) * fr;
                Light sun = GetMainLight();
                half glint = pow(saturate(dot(r, sun.direction)), 900.0) * 12.0 * outside * k;
                half dust = _Dust * lerp(0.3, 1.0, outside);
                half3 lit = i.sky * 0.6 + sun.color * saturate(dot(n, sun.direction)) * 0.35;
                half3 col = _BaseColor.rgb * lit * (1.0 - clear) + env * k + sun.color * glint + half3(0.62, 0.55, 0.45) * lit * dust;
                half a = 1.0 - clear * (1.0 - saturate(k)) * (1.0 - dust);
                col = lerp(unity_FogColor.rgb * a, col, ComputeFogIntensity(i.fog));
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
