// Multiplies what is already on screen by 2 x _Gain (0.5 leaves it unchanged).
Shader "CloudOps/ScreenBrightness"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Gain ("Gain", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend DstColor SrcColor, Zero One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half _Gain;

            float4 vert (float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            half4 frag () : SV_Target
            {
                return half4(_Gain, _Gain, _Gain, 1);
            }
            ENDCG
        }
    }
}
