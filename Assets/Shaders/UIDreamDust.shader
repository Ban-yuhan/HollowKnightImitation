// 시작 화면용: 흐릿한 먼지 알갱이가 천천히 떠다니는 전체 화면 UI 셰이더
Shader "UI/DreamDust"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.78, 0.9, 1, 1)
        _Intensity ("Intensity", Range(0, 3)) = 1
        _Speed ("Speed", Range(0, 3)) = 1
        _Density ("Density", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define LAYERS 6

            fixed4 _Color;
            float _Intensity, _Speed, _Density;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            float4 hash42(float2 p)
            {
                float4 q = frac(p.xyxy * float4(0.1031, 0.1030, 0.0973, 0.1099));
                q += dot(q, q.wzxy + 33.33);
                return frac((q.xxyz + q.yzzw) * q.zywx);
            }

            float dustLayer(float2 uv, float depth, float seed, float t)
            {
                // depth 0 = 멀고 작은 알갱이, 1 = 가깝고 크게 흐려진 알갱이
                float2 p = uv * lerp(13.0, 2.5, depth);
                p += t * float2(0.03 * sin(seed * 2.4), -0.07); // 천천히 떠오름
                p += 0.4 * float2(sin(t * 0.17 + seed * 1.7), cos(t * 0.13 + seed * 2.3)) + seed * 7.3;

                float2 cell = floor(p);
                float4 h = hash42(cell + seed * 57.0);

                // 중심 이동폭 + 반지름 < 0.5 이므로 이웃 칸을 검사하지 않아도 잘리지 않는다
                float radius = lerp(0.08, 0.3, h.z * h.z);
                float2 wander = float2(sin(t * (0.15 + 0.25 * h.x) + h.y * 6.28), cos(t * (0.12 + 0.25 * h.y) + h.x * 6.28));
                float2 center = 0.5 + wander * (0.48 - radius);

                float d = saturate(1.0 - length(frac(p) - center) / radius);
                float glow = d * d * d;
                float twinkle = 0.55 + 0.45 * sin(t * (0.5 + h.w) + h.z * 40.0);
                return glow * twinkle * step(h.w, _Density) * lerp(0.6, 0.16, depth);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                uv.x *= _ScreenParams.x / _ScreenParams.y;
                float t = _Time.y * _Speed;

                float sum = 0;
                for (int k = 0; k < LAYERS; k++)
                    sum += dustLayer(uv, k / (LAYERS - 1.0), k + 1.0, t);

                return fixed4(i.color.rgb * (sum * _Intensity * i.color.a), 0);
            }
            ENDCG
        }
    }
}
