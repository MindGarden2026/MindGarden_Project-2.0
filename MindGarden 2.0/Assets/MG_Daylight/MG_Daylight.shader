Shader "MindGarden/Daylight/Meadow"
{
 Properties{
  [MainTexture] _BaseMap("Albedo",2D)="white"{}
  [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
  _LightMap("R shade G sun B contact",2D)="black"{}
  _Shade("Soft shade",Color)=(.57,.80,.79,1)
  _Strength("Shade strength",Range(0,1))=.9
  _Grass("Blade normals",Range(0,1))=0
  _Surface("Ground light",Range(0,1))=1
 }
 SubShader{
  Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
  Pass{
   Tags {"LightMode"="UniversalForward"}
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   #include "Assets/Shaders/MG_Day.hlsl"
   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);
   CBUFFER_START(UnityPerMaterial)
    half4 _BaseColor,_Shade;
    half _Grass,_Strength,_Surface;
   CBUFFER_END
   struct In {float3 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 col:COLOR;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;half3 n:TEXCOORD2;half blade:TEXCOORD3;};
   V vert(In v){
    V o;o.world=TransformObjectToWorld(v.p);o.p=TransformWorldToHClip(o.world);
    o.uv=v.uv;o.n=TransformObjectToWorldNormal(v.n);o.blade=v.col.r;return o;
   }
   half4 frag(V i):SV_Target{
    Light sun=GetMainLight();
    half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
    half3 mask=SAMPLE_TEXTURE2D(_LightMap,sampler_LightMap,i.world.xz/18+.5).rgb;
    half haze=SAMPLE_TEXTURE2D(_LightMap,sampler_LightMap,i.world.xz/22+.5+float2(.057*sin(_Time.y*.09),.018*cos(_Time.y*.063))).g;
    half3 n=normalize(lerp(i.n,half3(0,1,0),.87h*_Grass));
    half up=saturate(n.y);
    half nl=saturate(dot(n,sun.direction)*.65h+.35h);
    half3 bounce=lerp(half3(.30,.42,.44),half3(.41,.48,.50),up);
    half3 lit=bounce+sun.color*nl*.71h;
    half3 patch=lerp(half3(.68,.83,.88),half3(1.38,1.24,.96),mask.g*.76+haze*.24);
    half level=smoothstep(-.44h,-.03h,i.world.y)*_Surface;
    half shade=saturate(mask.r*1.14h*_Strength); half3 ground=lerp(patch,_Shade.rgb*half3(.54,.74,1.06),shade)*(1-.66h*mask.b);
    base*=lerp(1,lerp(half3(.56,.76,.52),half3(1.23,1.16,.97),i.blade),_Grass);
    half3 c=base*lit*lerp(half3(1,1,1),ground,level);
    c+=level*shade*half3(.012,.026,.078)*(1-mask.b);
    half3 v=GetWorldSpaceNormalizeViewDir(i.world);
    half edge=1-saturate(dot(n,v));
    c+=half3(.056,.058,.023)*edge*edge*nl*(1-_Grass);
    MGSnow(c,base,n.y,i.world,1);
    c=MGFog(MGDay(c,base,MGLamps(i.world,n)),i.world);
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}

