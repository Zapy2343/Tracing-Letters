Shader "UI/TracingLetterShimmer"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _LetterUV ("Letter UV Bounds", Vector) = (0,0,1,1)
        [HideInInspector] _Sweep ("Sweep Position", Float) = -0.22
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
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
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 letterPosition : TEXCOORD1;
                half opacity : TEXCOORD2;
            };

            sampler2D _MainTex;
            float4 _LetterUV;
            float _Sweep;

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.letterPosition = (input.uv - _LetterUV.xy) * _LetterUV.zw;
                output.opacity = input.color.a;
                return output;
            }

            half4 frag(v2f input) : SV_Target
            {
                half silhouette = tex2D(_MainTex, input.uv).a;
                float distanceToBand = abs(dot(input.letterPosition, float2(0.72, 0.28)) - _Sweep);
                half halo = 1.0 - smoothstep(0.0, 0.22, distanceToBand);
                half core = 1.0 - smoothstep(0.0, 0.065, distanceToBand);
                half3 paleAqua = half3(0.63, 0.89, 0.99);
                half3 peach = half3(1.0, 0.88, 0.72);
                half3 pearl = half3(1.0, 0.98, 0.92);
                half3 tint = lerp(paleAqua, peach, saturate(input.letterPosition.x));
                return half4(lerp(tint, pearl, core), (halo * 0.23 + core * 0.34) * silhouette * input.opacity);
            }
            ENDCG
        }
    }
}
