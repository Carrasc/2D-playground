// Additive light drawn in dithered steps: a round glow, or a shaft that travels along the sprite's downward axis
Shader "Bamboo/Light Shape"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Light colour", Color) = (1,1,1,1)
        [Toggle] _Shaft ("Shaft instead of glow", Float) = 0
        _Strength ("Strength", Range(0,1)) = 0.3
        _Levels ("Steps", Range(2,12)) = 5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane" }
        Cull Off ZWrite Off
        Blend One One
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "PixelLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Shaft, _Strength, _Levels;
            CBUFFER_END
            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct vary { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            vary vert(appdata v)
            {
                vary o; UNITY_SETUP_INSTANCE_ID(v);
                o.vertex = TransformObjectToHClip(v.vertex); o.world = TransformObjectToWorld(v.vertex).xy;
                o.uv = v.uv; o.color = v.color * unity_SpriteColor;
                return o;
            }
            half4 frag(vary i) : SV_Target
            {
                // move the sample to the centre of its art pixel
                float2 w = Snap(i.world), d = w - i.world;
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float wx = ddx(i.world.x), wy = ddy(i.world.y);
                float2 uv = i.uv + dx * (d.x / (abs(wx) < 1e-6 ? 1e-6 : wx)) + dy * (d.y / (abs(wy) < 1e-6 ? 1e-6 : wy));
                float b = Bayer(w * PPU * 0.5), v;
                if (_Shaft > 0.5)
                {
                    float seed = i.color.r * 17.0, t = _Time.y * 0.05;
                    float along = 1.0 - uv.y;
                    float across = uv.x + (Noise(float2(uv.x * 3.0 + seed, 2.0)) - 0.5) * 0.06;
                    float beams = 0.45 + 0.75 * smoothstep(0.25, 0.75, Noise(float2(across * 5.0 + seed, seed + t)));
                    v = beams * smoothstep(0.0, 0.18, uv.x) * smoothstep(1.0, 0.82, uv.x) * smoothstep(0.0, 0.32, along + (Noise(float2(uv.x * 4.0 + seed, 7.0)) - 0.5) * 0.22) * smoothstep(1.0, 0.25, along);
                    v *= 0.92 + 0.08 * sin(_Time.y * 0.6 + seed);
                }
                else
                {
                    v = saturate(1.0 - length(uv - 0.5) * 2.0);
                    v = v * v * Flicker(i.color.r);
                }
                v = floor(v * _Levels + (b - 0.5) * 0.45 + 0.5) / _Levels;
                return half4(_Color.rgb * (v * _Strength * i.color.a * (_Shaft > 0.5 ? _BL_Tune.w : _BL_Tune.y) * _BL_Map.z), 0);
            }
            ENDHLSL
        }
    }
}
