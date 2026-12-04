Shader "Campus/DiagSplit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Cut ("Cut", Range(0,2)) = 0.5
        _Dir ("Direction", Float) = 1
        _Slope ("Slope", Float) = 1
        _Offset ("Offset", Float) = 0
        _GlowColor ("Glow Color", Color) = (0.7,0.9,1,1)
        _GlowWidth ("Glow Width", Range(0,0.6)) = 0.05
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Cut;
            float _Dir;
            float _Slope;
            float _Offset;
            fixed4 _GlowColor;
            float _GlowWidth;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 两侧各自平移（撕裂后滑开）
                uv.x += _Offset * _Dir;

                // 斜线方程：两侧共用同一条对角切线，避免 _Dir 翻转斜率导致互相垂直
                float s = uv.x + uv.y * _Slope;

                // 右半块保留 s >= _Cut，左半块保留 s <= _Cut
                float keep = _Dir > 0 ? step(_Cut, s) : step(s, _Cut);

                if (keep < 0.5) discard;

                // 移出画面的部分直接丢弃：之前用 saturate 会把边缘像素拉成长条
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) discard;

                fixed4 c = tex2D(_MainTex, uv) * i.color;

                // 裂缝边缘加一条蓝白辉光
                float edge = 1.0 - saturate(abs(s - _Cut) / max(0.0001, _GlowWidth));
                c.rgb += _GlowColor.rgb * edge * _GlowColor.a * 1.6;
                c.a = saturate(c.a + edge * _GlowColor.a);

                return c;
            }
            ENDCG
        }
    }
}
