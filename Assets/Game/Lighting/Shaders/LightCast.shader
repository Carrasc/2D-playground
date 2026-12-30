// One level-sized sheet between the characters and the bricks. It tints whatever is behind it, so anything spawned at run time
// is lit without any set-up. It never darkens below _Floor.
Shader "Bamboo/Light Cast"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _AmbientEffect ("Ambient effect", Range(0,1)) = 0.3
        _LampGain ("Lamp effect", Range(0,1)) = 0.35
        _Floor ("Never darker than", Range(0,1)) = 0.88
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "PreviewType"="Plane" }
        Cull Off ZWrite Off
        Blend DstColor SrcColor
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "PixelLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _AmbientEffect, _LampGain, _Floor;
            CBUFFER_END
            struct appdata { float3 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct vary { float4 vertex : SV_POSITION; float2 world : TEXCOORD0; };
            vary vert(appdata v) { vary o; UNITY_SETUP_INSTANCE_ID(v); o.vertex = TransformObjectToHClip(v.vertex); o.world = TransformObjectToWorld(v.vertex).xy; return o; }
            half4 frag(vary i) : SV_Target
            {
                float3 amb, lamp; LevelLight(i.world, amb, lamp);
                // no dither here: this sheet also covers the sky, where a dot pattern would be noise
                amb = lerp(1.0, SAMPLE_TEXTURE2D(_BL_AmbientMap, sampler_BL_AmbientMap, Snap(i.world) * _BL_Map.xy).rgb * 2.0 * _BL_Tune.x, _BL_Map.z);
                amb = floor(amb * 40.0 + 0.5) / 40.0;
                float3 m = max(lerp(1.0, amb, _AmbientEffect), _Floor) + lamp * _LampGain;
                return half4(saturate(m * 0.5), 1);
            }
            ENDHLSL
        }
    }
}
