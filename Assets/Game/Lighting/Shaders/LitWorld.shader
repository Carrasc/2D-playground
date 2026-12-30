// Level art (bricks, back walls, props): lit by the baked light map
Shader "Bamboo/Lit World"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel snap (hides seams between tiles)", Float) = 0
        _AmbientEffect ("Ambient effect", Range(0,1)) = 1
        _LampGain ("Lamp brightening", Range(0,4)) = 1
        _LampColor ("Lamp colour on dark pixels", Range(0,1)) = 0.2
        _Variation ("Stone variation", Range(0,0.4)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "PixelLight.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _AmbientEffect, _LampGain, _LampColor, _Variation, PixelSnap;
            CBUFFER_END
            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct vary { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            vary vert(appdata v)
            {
                vary o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = UnityFlipSprite(v.vertex, unity_SpriteProps.xy);
                o.vertex = TransformObjectToHClip(p);
                if (PixelSnap > 0.5)    // Tile corners on whole screen pixels, or the next tile of the sheet shines through at the edges
                {
                    float2 pixel = round((o.vertex.xy / o.vertex.w * 0.5 + 0.5) * _ScreenParams.xy);     // Also right for odd screen sizes
                    o.vertex.xy = (pixel / _ScreenParams.xy * 2.0 - 1.0) * o.vertex.w;
                }
                o.world = TransformObjectToWorld(p).xy;
                o.uv = v.uv;
                o.color = v.color * _Color * unity_SpriteColor;
                return o;
            }
            half4 frag(vary i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                float3 amb, lamp; LevelLight(i.world, amb, lamp);
                float lum = dot(c.rgb, float3(0.3, 0.55, 0.15));
                float3 lit = c.rgb * (lerp(1.0, amb, _AmbientEffect) + lamp * _LampGain) + lamp * _LampColor * smoothstep(0.03, 0.45, lum);
                float2 g = floor(i.world * 8.0) / 8.0;    // blotches of 4 pixels hide the repeating wall pattern
                lit *= 1.0 + _Variation * (floor(Noise(g * 0.55) * 4.0) / 3.0 - 0.5);
                return half4(saturate(lit) * c.a, c.a);
            }
            ENDHLSL
        }
    }
}
