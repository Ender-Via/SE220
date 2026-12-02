// Shader toàn màn hình cho Full Screen Pass Renderer Feature (Renderer2D).
// Làm xám mọi thứ ngoài các vùng hồi màu (SRS FR-NAR-02). Logic nằm trong ColorRestore.hlsl.
// UI Screen Space - Overlay vẽ sau pass này nên không bị xám.
Shader "Woodcutter/ColorRestoreFullscreen"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Blend Off Cull Off

        Pass
        {
            Name "ColorRestore"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "ColorRestore.hlsl"

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                // Point để giữ nét pixel art
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                col.rgb = CR_Apply(col.rgb, CR_ScreenUVToWorld(uv));
                return col;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
