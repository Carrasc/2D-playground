// Slowly drifting fog in a few dithered steps. "Follow camera" makes it a parallax sheet as wide as any screen.
Shader "Bamboo/Mist"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Fog colour", Color) = (0.5,0.47,0.58,1)
        _Density ("Density", Range(0,1)) = 0.5
        _Scale ("Cloud size x, y", Vector) = (0.09, 0.32, 0, 0)
        _Drift ("Drift units per second", Float) = 0.25
        [Toggle] _Screen ("Follow camera", Float) = 0
        _Follow ("Parallax (1 = glued to camera)", Range(0,1)) = 0.8
        _Band ("Bottom, top from camera centre", Vector) = (-9, -1, 0, 0)
        _BandHigh ("Same, camera at the top of the level", Vector) = (-9, -5, 0, 0)
        _Range ("Lowest, highest camera height", Vector) = (8.4375, 51.5625, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "PixelLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float4 _Scale, _Band, _BandHigh, _Range; float _Density, _Drift, _Screen, _Follow;
            CBUFFER_END
            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct vary { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 pos : TEXCOORD1; };
            vary vert(appdata v)
            {
                vary o; UNITY_SETUP_INSTANCE_ID(v); o.uv = v.uv; o.color = v.color * unity_SpriteColor;
                float2 w = TransformObjectToWorld(v.vertex).xy;
                o.pos = w;
                if (_Screen > 0.5)
                {
                    float2 cam = _WorldSpaceCameraPos.xy;
                    float4 band = lerp(_Band, _BandHigh, saturate((cam.y - _Range.x) / (_Range.y - _Range.x)));
                    w = cam + float2((o.uv.x - 0.5) * (unity_OrthoParams.x * 2.0 + 2.0), lerp(band.x, band.y, o.uv.y));
                    o.pos = float2(w.x - cam.x * _Follow, w.y - cam.y - band.x);
                }
                o.vertex = mul(UNITY_MATRIX_VP, float4(w, 0, 1));
                return o;
            }
            half4 frag(vary i) : SV_Target
            {
                float2 p = Snap(i.pos);
                float2 q = p * _Scale.xy + float2(_Time.y * _Drift * _Scale.x, 0);
                float n = Noise(q + 100.0) * 0.62 + Noise(q * 2.3 + float2(-_Time.y * _Drift * 0.06, 31.0)) * 0.38;
                float h = smoothstep(0.0, 0.14, i.uv.y) * (1.0 - i.uv.y);                      // thick low down, gone at the top
                if (_Screen > 0.5) h = smoothstep(1.0, 0.45, i.uv.y);
                float ends = _Screen > 0.5 ? 1.0 : smoothstep(0.0, 0.12, i.uv.x) * smoothstep(1.0, 0.88, i.uv.x);
                float a = saturate(h * ends * (0.25 + 1.5 * smoothstep(0.28, 0.78, n))) * _Density;
                a = Steps(a, 7.0, Bayer(p * PPU * 0.5));
                return half4(_Color.rgb * i.color.rgb, saturate(a * _BL_Tune.z * i.color.a));
            }
            ENDHLSL
        }
    }
}
