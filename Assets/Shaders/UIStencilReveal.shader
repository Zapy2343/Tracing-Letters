Shader "UI/StencilReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _GuideRevealMap ("Guide Reveal Map", 2D) = "white" {}
        [HideInInspector] _GuideSpriteUV ("Guide Sprite UV Bounds", Vector) = (0,0,1,1)
        [HideInInspector] _GuideProgress ("Guide Progress", Float) = 1
        _StencilRef ("Stencil Ref", Int) = 1

        _StencilComp ("Stencil Comparison", Float) = 3 // Equal (3)
        _StencilOp ("Stencil Operation", Float) = 0 // Keep (0)
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15 // RGBA (15)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_StencilRef]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            sampler2D _MainTex;
            sampler2D _GuideRevealMap;
            float4 _GuideRevealMap_TexelSize;
            float4 _GuideSpriteUV;
            float _GuideProgress;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = IN.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            float GuidePositionAt(float2 cell)
            {
                float2 uv = (cell + 0.5) * _GuideRevealMap_TexelSize.xy;
                float2 bytes = floor(tex2D(_GuideRevealMap, uv).rg * 255.0 + 0.5);
                return dot(bytes, float2(256.0, 1.0)) / 65535.0;
            }

            // Positions are packed in two bytes, so blend the four nearest cells
            // here instead of with texture filtering. This keeps the fill edge smooth.
            float GuidePosition(float2 uv)
            {
                float2 position = uv * _GuideRevealMap_TexelSize.zw - 0.5;
                float2 cell = floor(position);
                float2 blend = position - cell;
                float bottom = lerp(GuidePositionAt(cell), GuidePositionAt(cell + float2(1.0, 0.0)), blend.x);
                float top = lerp(GuidePositionAt(cell + float2(0.0, 1.0)), GuidePositionAt(cell + 1.0), blend.x);
                return lerp(bottom, top, blend.y);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                if (_GuideProgress < 1.0)
                {
                    float2 guideUV = (IN.texcoord - _GuideSpriteUV.xy) /
                        (_GuideSpriteUV.zw - _GuideSpriteUV.xy);
                    clip(_GuideProgress - GuidePosition(guideUV));
                }
                half4 color = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd) * IN.color;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
