// Garage paint and seat covers: copies a bus texture and moves one band of colour (the paint, or the seat cloth) to another hue.
// Used once when the player chooses a colour (WorkshopColours); nothing extra runs while driving. HSV on display values.
Shader "Hidden/BharatBus/Recolour"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Band;      // centre, full, fade (degrees)
            float4 _Gate;      // saturation where the band starts and is full; z = 1: also cover the dark cloth inside _Region
            float4 _To;        // hue (degrees), saturation factor, value factor
            float4 _Region;    // uv min, uv max of the dark cloth
            float3 ToHsv(float3 c)
            {
                float4 k = float4(0, -1.0 / 3, 2.0 / 3, -1), p = lerp(float4(c.bg, k.wz), float4(c.gb, k.xy), step(c.b, c.g)), q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y); return float3(abs(q.z + (q.w - q.y) / (6 * d + 1e-6)), d / (q.x + 1e-6), q.x);
            }
            float3 ToRgb(float3 c) { float3 p = abs(frac(c.xxx + float3(1, 2.0 / 3, 1.0 / 3)) * 6 - 3); return c.z * lerp(1, saturate(p - 1), c.y); }
            float4 frag (v2f_img i) : SV_Target
            {
                float4 t = tex2D(_MainTex, i.uv);
                #ifndef UNITY_COLORSPACE_GAMMA
                float3 c = LinearToGammaSpace(t.rgb);
                #else
                float3 c = t.rgb;
                #endif
                float3 h = ToHsv(c); float d = abs(frac(h.x - _Band.x / 360 + 0.5) - 0.5) * 360;
                float w = (1 - saturate((d - _Band.y) / max(0.01, _Band.z - _Band.y))) * saturate((h.y - _Gate.x) / max(0.001, _Gate.y - _Gate.x));
                float3 o = lerp(c, ToRgb(float3(_To.x / 360, saturate(h.y * _To.y), saturate(h.z * _To.z))), w);
                if (_Gate.z > 0.5 && all(i.uv > _Region.xy) && all(i.uv < _Region.zw))
                {
                    // charcoal cloth: grey and dark, but not black gaps and not light plastic
                    float cloth = (1 - w) * (1 - saturate((h.y - 0.25) / 0.1)) * saturate((h.z - 0.03) / 0.04) * (1 - saturate((h.z - 0.27) / 0.05));
                    o = lerp(o, ToRgb(float3(_To.x / 360, saturate(0.78 * _To.y), saturate(h.z * 2.3 * _To.z))), cloth);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                o = GammaToLinearSpace(o);
                #endif
                return float4(o, t.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
