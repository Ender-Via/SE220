Shader "Woodcutter/Boss2/Ash"
{
 Properties {
    [PerRendererData] _MainTex ("Sprite",2D)="white"{}
    _Edge ("Embers",Color)=(.5,.9,1,1)
    _Cut ("Dissolve",Float)=0
    _Power ("Power",Float)=1
    _Flash ("Hit",Float)=0
 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True"}
  Cull Off Lighting Off ZWrite Off
  Blend One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct app {float4 v:POSITION; float2 uv:TEXCOORD0;fixed4 c:COLOR;};
   struct data {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float2 q:TEXCOORD1;fixed4 c:COLOR;};
   sampler2D _MainTex;
   float _Cut,_Power,_Flash;
   float4 _Edge;
   float4x4 _WorldToRig;
   data vert(app a) {
    data o;o.p=UnityObjectToClipPos(a.v);o.uv=a.uv;o.c=a.c;
    o.q=mul(_WorldToRig,mul(unity_ObjectToWorld,a.v)).xy*32;
    return o;
   }
   float rand2(float2 p) {
    float3 v=frac(float3(p.xyx)*float3(.1031,.103,.0973));v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
   }
   fixed4 frag(data i):SV_Target {
    fixed4 col=tex2D(_MainTex,i.uv)*i.c;
    clip(col.a-.001);
    float2 p=floor(i.q);
    float scatter=.10*rand2(p)+.16*rand2(floor(p/3))+.10*rand2(floor(p/7));
    float radius=saturate(length((p-float2(1,66))*float2(.0059,.0063)));
    float v=.63*(1-radius)+scatter-_Cut;
    clip(v);
    float l=dot(col.rgb,float3(.26,.54,.20));
    col.rgb=lerp(float3(.028,.042,.082)+l*float3(.19,.26,.39),col.rgb,_Power);
    col.rgb*=1-.93*(1-_Power)*(1-smoothstep(9,23,length(p-float2(1,60))));
    col.rgb=lerp(col.rgb,_Edge.rgb,saturate((.048-v)*23)*.92);
    col.rgb=lerp(col.rgb,float3(.89,.99,1),_Flash);
    col.rgb*=col.a;return col;
   }
   ENDCG
  }
 }
}
