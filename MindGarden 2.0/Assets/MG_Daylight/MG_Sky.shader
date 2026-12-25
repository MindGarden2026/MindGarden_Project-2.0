Shader "MindGarden/Daylight/Sky"
{
 Properties {
  _Clouds("Painted sky",2D)="white"{}
  _Drift("Cloud drift",Range(0,1))=1
 }
 SubShader{
  Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline"}
  Cull Off ZWrite Off
  Pass{
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
   CBUFFER_START(UnityPerMaterial)
    float _Drift;
   CBUFFER_END
   struct V {float4 pos:SV_POSITION; float4 uv:TEXCOORD0;};
   V vert(float3 p:POSITION){
    V o;o.pos=TransformObjectToHClip(p);
    o.uv=ComputeScreenPos(o.pos);return o;
   }
   half4 frag(V i):SV_Target{
    float2 uv=i.uv.xy/i.uv.w;
    float aspect=_ScreenParams.x/_ScreenParams.y/(9.0/16.0);
    uv=(uv-.5)*min(float2(aspect,1/aspect),1)+.5;
    float t=_Time.y*.057;
    float2 drift=float2(.021*sin(t+uv.y*3.1),.009*cos(t*.81+uv.x))*_Drift;
    uv=uv*.947+.0265+drift;
    return half4(SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).rgb,1);
   }
   ENDHLSL
  }
 }
}
