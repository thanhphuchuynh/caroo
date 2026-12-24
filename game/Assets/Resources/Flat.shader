Shader "Caro5D/Flat" {
  SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" }
    Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha  Cull Off  ZWrite Off
    Pass {
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #include "UnityCG.cginc"
      struct v { float4 p : POSITION; fixed4 c : COLOR; };
      struct f { float4 p : SV_POSITION; fixed4 c : COLOR; };
      f vert(v i) { f o; o.p = UnityObjectToClipPos(i.p); o.c = i.c; return o; }
      fixed4 frag(f i) : SV_Target { return i.c; }
      ENDCG
    }
  }
}
