// Interaction outline (QA: replaces the hover circles). Inverted hull: the mesh is drawn again, back faces only,
// pushed out along its (smoothed) normals by a width that grows with the distance to the camera, so the rim keeps a
// constant angular thickness for the human (1:1) and the hatchling (1:20). Additive-ish soft glow, no depth write,
// depth-tested (hidden behind other objects), Single Pass Instanced / multiview ready. One extra draw per object,
// and only a handful of objects are ever highlighted at once (Highlighter).
Shader "SameShore/Outline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.84, 0.55, 0.8)
        _Width ("Angular width (rad)", Float) = 0.0045
        _MinWidth ("Min width (m)", Float) = 0.0004
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+30" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _MinWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half rim : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(v.normalOS));
                float dist = distance(GetCameraPositionWS(), posWS);
                posWS += nWS * max(_MinWidth * 0.05, dist * _Width);
                o.positionCS = TransformWorldToHClip(posWS);
                float3 viewDir = normalize(GetCameraPositionWS() - posWS);
                o.rim = (half)saturate(1.0 - abs(dot(nWS, viewDir)));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = _Color;
                c.a *= lerp(0.55h, 1.0h, i.rim);
                return c;
            }
            ENDHLSL
        }
    }
}
