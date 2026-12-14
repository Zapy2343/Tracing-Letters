Shader "UI/Lesson Letter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Letter sprite", 2D) = "white" {}
        _Bevel ("Edge width", Range(0, 0.03)) = 0.014
        _Highlight ("Edge highlight", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Bevel;
            half _Highlight;

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Interpolator
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Interpolator vert(Vertex v)
            {
                Interpolator o;
                o.position = UnityObjectToClipPos(v.position);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Interpolator i) : SV_Target
            {
                // The tracing sprites have patterns. Use their silhouettes and the
                // editable Image tint to keep small lesson symbols readable.
                float2 offset = float2(-0.55, 1) * _Bevel;
                half alpha = tex2D(_MainTex, i.uv).a;
                half light = 1 - tex2D(_MainTex, i.uv + offset).a;
                half shade = 1 - tex2D(_MainTex, i.uv - offset).a;
                half3 color = i.color.rgb * (0.72 + 0.38 * i.uv.y);
                color = lerp(color, half3(1, 1, 1), light * _Highlight);
                return half4(color * (1 - 0.24 * shade), alpha * i.color.a);
            }
            ENDCG
        }
    }
}
