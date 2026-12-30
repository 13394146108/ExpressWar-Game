// 暗色渐变天空盒：顶部近黑冷蓝 → 中部暗冷灰蓝 → 地平线暗冷灰。
// 用于 GameBridge 快递站项目的暗色氛围环境。
Shader "GameBridge/DarkGradientSkybox"
{
    Properties
    {
        _TopColor    ("Top Color",    Color) = (0.01, 0.012, 0.03, 1)
        _MiddleColor ("Middle Color", Color) = (0.025, 0.03, 0.045, 1)
        _BottomColor ("Bottom Color", Color) = (0.05, 0.06, 0.08, 1)
        _Exposure    ("Exposure",     Range(0, 8)) = 1
        _HorizonFade ("Horizon Fade", Range(0, 2)) = 0.6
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
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float4 _TopColor;
            float4 _MiddleColor;
            float4 _BottomColor;
            float  _Exposure;
            float  _HorizonFade;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                // 用世界方向 Y 轴做上下渐变
                float t = saturate(i.dir.y * _HorizonFade + 0.5);
                // 三段混合：底部 -> 中部 -> 顶部
                float3 col;
                if (t < 0.5)
                {
                    col = lerp(_BottomColor.rgb, _MiddleColor.rgb, t * 2.0);
                }
                else
                {
                    col = lerp(_MiddleColor.rgb, _TopColor.rgb, (t - 0.5) * 2.0);
                }
                col *= _Exposure;
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
