// The panoramic day sky (same result as Unity's Skybox/Panoramic, latitude-longitude, at _Overcast 0) with a closed cloud
// cover that can be blended in for rain and mist. One extra blurred lookup, no variants. Used by DayNightWeather.
Shader "BharatBus/WeatherSky"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.5, 0.5, 0.5, 0.5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        [NoScaleOffset] _MainTex ("Panorama (HDR)", 2D) = "grey" {}
        _Overcast ("Cloud cover", Range(0, 1)) = 0
        _Relief ("Structure left in the cloud cover", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; half4 _MainTex_HDR; half4 _Tint; half _Exposure, _Overcast, _Relief; float _Rotation;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (float4 v : POSITION)
            {
                v2f o; UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float a = _Rotation * UNITY_PI / 180.0, s, c; sincos(a, s, c);
                o.pos = UnityObjectToClipPos(float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z));
                o.dir = v.xyz; return o;
            }
            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float2 uv = float2(0.5 - atan2(d.z, d.x) * 0.5 / UNITY_PI, 1.0 - acos(d.y) / UNITY_PI);
                half3 c = DecodeHDR(tex2Dlod(_MainTex, float4(uv, 0, 0)), _MainTex_HDR);
                if (_Overcast > 0.001)
                {
                    // cover = the sky's own mean brightness, a little brighter towards the horizon, with soft blurred structure
                    half mean = Luminance(DecodeHDR(tex2Dlod(_MainTex, float4(0.5, 0.75, 0, 8)), _MainTex_HDR));
                    half soft = min(Luminance(DecodeHDR(tex2Dlod(_MainTex, float4(uv, 0, 4)), _MainTex_HDR)), mean * 2.0);
                    half deck = lerp(mean, soft, _Relief) * lerp(1.15, 0.8, saturate(d.y * 1.6));
                    c = lerp(c, deck * half3(0.96, 0.99, 1.04), _Overcast);
                }
                return half4(c * _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
