// Normal sprite with a thin outline and a brightness boost, so dark enemies stand out from a dark level.
Shader "Game/SpriteOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _OutlineColor ("Outline colour", Color) = (1,0.35,0.5,1)
        _Brightness ("Brightness", Range(1, 3)) = 1.4
        _Width ("Outline width in pixels", Range(1, 3)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                half _Brightness;
                half _Width;
            CBUFFER_END

            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                v.vertex = UnityFlipSprite(v.vertex, unity_SpriteProps.xy);
                o.pos = TransformObjectToHClip(v.vertex);
                o.uv = v.uv;
                o.color = v.color * unity_SpriteColor;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float2 size;
                _MainTex.GetDimensions(size.x, size.y);
                float2 t = _Width / size;
                half around = max(max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(t.x, 0)).a, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(t.x, 0)).a),
                                   max(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, t.y)).a, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(0, t.y)).a));
                half3 rgb = c.a > 0.5 ? saturate(c.rgb * _Brightness) * i.color.rgb : _OutlineColor.rgb;
                half a = c.a > 0.5 ? 1 : step(0.5, around) * _OutlineColor.a;
                a *= i.color.a;
                return half4(rgb * a, a);
            }
            ENDHLSL
        }
    }
}
