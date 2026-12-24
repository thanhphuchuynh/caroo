// Shapes on the desk, and shapes on boards. A vertex on a board has the middle of that board as its position, and its place
// on the board (right, up, towards the viewer) in the first texture coordinate, with 1 in w. So all boards can stand up or
// lie down at once without new meshes.
Shader "Caro5D/Table" {
  Properties {
    _ZWrite ("Hide what is behind", Float) = 0
    _ZTest ("When to draw", Float) = 8
    _Alpha ("Alpha", Float) = 1
    _Nudge ("Closer to the viewer", Float) = 0
    _IsShadow ("Lie on the desk as a shadow", Float) = 0
    _Tile ("Size of the two-coloured squares, or 0", Vector) = (0, 0, 0, 0)
    _Other ("Their other colour", Color) = (0, 0, 0, 1)
    _Ref ("Stencil", Float) = 0
    _StencilComp ("Stencil comparison", Float) = 8
    _StencilPass ("Stencil operation", Float) = 0
  }
  SubShader {
    Tags { "Queue"="Transparent" "RenderType"="Transparent" }
    Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha  Cull Off  ZWrite [_ZWrite]  ZTest [_ZTest]
    Stencil { Ref [_Ref]  Comp [_StencilComp]  Pass [_StencilPass] }
    Pass {
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #include "UnityCG.cginc"
      float4 _BoardRight, _BoardUp, _BoardFront, _BoardShadow, _Tile;
      fixed4 _Other;
      float _BoardLift, _Alpha, _Nudge, _IsShadow;
      struct v { float4 p : POSITION; fixed4 c : COLOR; float4 t : TEXCOORD0; };
      struct f { float4 p : SV_POSITION; fixed4 c : COLOR; float2 t : TEXCOORD0; };
      f vert(v i) {
        f o;
        float3 p = i.p.xyz + i.t.w * (_BoardRight.xyz * i.t.x + _BoardUp.xyz * i.t.y + _BoardFront.xyz * (i.t.z + _Nudge) + float3(0, _BoardLift, 0));
        if (_IsShadow > 0) p = float3(p.x + _BoardShadow.x * p.y, 0, p.z + _BoardShadow.y * p.y);
        o.p = UnityObjectToClipPos(p);
        o.t = p.xz;
        o.c = i.c;
        o.c.a *= _Alpha;
        return o;
      }
      fixed4 frag(f i) : SV_Target {
        if (_Tile.x == 0) return i.c;
        float2 t = floor(i.t / _Tile.xy + .5);
        return fmod(abs(t.x + t.y), 2) < .5 ? i.c : _Other;
      }
      ENDCG
    }
  }
}
