// Experiment (ShaderBranchingExperiment): a keyword tested with if (KEYWORD) in both stages.
// Draws a full-screen triangle: red = keyword seen in the fragment stage, green = keyword seen in the vertex stage.
Shader "Hidden/ScatterExperiment/BranchIf"
{
    SubShader
    {
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ SCATTER_EXP_FEATURE

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float green : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((vertexID << 1) & 2, vertexID & 2);
                output.positionCS = float4(uv * 2.0 - 1.0, 0.0, 1.0);
                output.green = 0.0;
                if (SCATTER_EXP_FEATURE)
                {
                    output.green = 1.0;
                }

                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float red = 0.0;
                if (SCATTER_EXP_FEATURE)
                {
                    red = 1.0;
                }

                return float4(red, input.green, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
