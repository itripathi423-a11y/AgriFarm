// Task 7: simple stylized water for URP. World-space ripples (no textures needed), fresnel sky tint,
// sun glint, soft vertex swell on large surfaces. Transparent, receives fog.
Shader "AgriFarm/Stylized Water"
{
    Properties
    {
        _ShallowColor ("Shallow", Color) = (0.32, 0.62, 0.62, 0.72)
        _DeepColor ("Deep", Color) = (0.08, 0.27, 0.36, 0.9)
        _SkyColor ("Sky reflection", Color) = (0.7, 0.82, 0.92, 1)
        _RippleScale ("Ripple scale", Float) = 0.6
        _RippleSpeed ("Ripple speed", Float) = 0.6
        _Flow ("Flow direction (xz) and speed (w)", Vector) = (1, 0, 0.3, 0.25)
        _Glint ("Sun glint", Range(0, 4)) = 1.4
        _Swell ("Vertex swell (m)", Float) = 0.03
        _FoamColor ("Foam", Color) = (0.92, 0.96, 0.97, 1)
        _Foam ("Foam amount", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _SkyColor, _FoamColor;
                float _RippleScale, _RippleSpeed, _Glint, _Swell, _Foam;
                float4 _Flow;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float2 hash2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453) * 2 - 1; }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(dot(hash2(i), f), dot(hash2(i + float2(1, 0)), f - float2(1, 0)), u.x),
                            lerp(dot(hash2(i + float2(0, 1)), f - float2(0, 1)), dot(hash2(i + 1), f - 1), u.x), u.y);
            }
            float waves(float2 p, float t)
            {
                float2 flow = _Flow.xy * _Flow.w * t;
                return noise(p * _RippleScale + flow + t * 0.21 * _RippleSpeed) * 0.6
                     + noise(p * _RippleScale * 2.3 - flow * 1.3 - t * 0.37 * _RippleSpeed) * 0.3
                     + noise(p * _RippleScale * 5.1 + float2(t, -t) * 0.6 * _RippleSpeed) * 0.1;
            }

            Varyings vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v); UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                if (n.y > 0.5) ws.y += sin(ws.x * 0.35 + _Time.y * 1.1) * cos(ws.z * 0.3 + _Time.y * 0.8) * _Swell;
                o.positionWS = ws; o.normalWS = n; o.uv = v.uv;
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                float e = 0.15;
                float h = waves(p, t), hx = waves(p + float2(e, 0), t), hz = waves(p + float2(0, e), t);
                float3 n = normalize(i.normalWS);
                if (n.y > 0.5) n = normalize(float3(-(hx - h) / e * 0.35, 1, -(hz - h) / e * 0.35));

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(1 - saturate(dot(n, v)), 4);
                half4 col = lerp(_DeepColor, _ShallowColor, saturate(h * 1.6 + 0.5));
                col.rgb = lerp(col.rgb, _SkyColor.rgb, fres * 0.65);

                Light sun = GetMainLight();
                float3 hv = normalize(sun.direction + v);
                float spec = pow(saturate(dot(n, hv)), 180) * _Glint;
                col.rgb += spec * sun.color;
                col.rgb *= lerp(0.55, 1.0, saturate(sun.direction.y + 0.2)) * (0.6 + 0.4 * sun.color.r);

                // foam: crests of the ripples and near the box edges (UV border)
                float2 b = min(i.uv, 1 - i.uv);
                float edge = 1 - smoothstep(0.0, 0.06, min(b.x, b.y));
                float crest = smoothstep(0.32, 0.45, h);
                col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate((crest * 0.5 + edge * 0.6) * _Foam));
                col.a = saturate(col.a + fres * 0.2 + spec);

                col.rgb = MixFog(col.rgb, i.fog);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
