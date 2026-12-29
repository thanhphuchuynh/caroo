// Chalk. Shapes on the big board (the desk), and shapes on boards. A vertex on a board has the middle of that board as its position, and its place
// on the board (right, up, towards the viewer) in the first texture coordinate, with 1 in w. So all boards can stand up or
// lie down at once without new meshes.
Shader "Caro5D/Table" {
  Properties {
    _ZWrite ("Hide what is behind", Float) = 0
    _ZTest ("When to draw", Float) = 8
    _Alpha ("Alpha", Float) = 1
    _Nudge ("Closer to the viewer", Float) = 0
    _IsShadow ("Lie on the desk as a shadow", Float) = 0
    _IsWiped ("The big board, with the traces of the sponge", Float) = 0
    _Other ("Its colour where more chalk was left", Color) = (0, 0, 0, 1)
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
      float4 _BoardRight, _BoardUp, _BoardFront, _BoardShadow;
      fixed4 _Other;
      float _BoardLift, _Alpha, _Nudge, _IsShadow, _IsWiped;
      struct v { float4 p : POSITION; fixed4 c : COLOR; float4 t : TEXCOORD0; };
      struct f { float4 p : SV_POSITION; fixed4 c : COLOR; float2 t : TEXCOORD0; };
      float spot(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5); }
      float noise(float2 p) {
        float2 a = floor(p), b = p - a;
        b = b * b * (3 - 2 * b);
        return lerp(lerp(spot(a), spot(a + float2(1, 0)), b.x), lerp(spot(a + float2(0, 1)), spot(a + 1), b.x), b.y);
      }
      f vert(v i) {
        f o;
        float3 p = i.p.xyz + i.t.w * (_BoardRight.xyz * i.t.x + _BoardUp.xyz * i.t.y + _BoardFront.xyz * (i.t.z + _Nudge) + float3(0, _BoardLift, 0));
        if (_IsShadow > 0) p = float3(p.x + _BoardShadow.x * p.y, 0, p.z + _BoardShadow.y * p.y);
        o.p = UnityObjectToClipPos(p);
        o.t = i.t.w > 0 ? i.t.xy : p.xz;
        o.c = i.c;
        o.c.a *= _Alpha;
        return o;
      }
      fixed4 frag(f i) : SV_Target {
        float blur = max(fwidth(i.t.x), fwidth(i.t.y));
        if (_IsWiped == 0) {
          // Chalk is bright and leaves grains out, so that what is below shines through. Smaller than a pixel they would flicker.
          // Light and wide pale strips are not chalk.
          float bright = smoothstep(.42, .6, dot(i.c.rgb, float3(.3, .59, .11))) * step(.35, i.c.a);
          float grain = .55 * noise(i.t * 13) + .45 * noise(i.t * 29 + 7);
          i.c.a *= 1 - bright * saturate(1.7 - 22 * blur) * .75 * smoothstep(.52, .74, grain);
          return i.c;
        }

        // Wide traces of the sponge along the time, and fine ones that fade away before they are thinner than a pixel.
        float wide = .55 * noise(i.t * float2(.035, .07)) + .3 * noise(i.t * float2(.09, .21) + 5) + .15 * noise(i.t * float2(.2, .7) + 9);
        float fine = (noise(i.t * float2(.6, 5)) - .5) * saturate(1 - 3 * blur);
        return fixed4(lerp(i.c.rgb, _Other.rgb, saturate(1.7 * wide - .35 + .16 * fine)), i.c.a);
      }
      ENDCG
    }
  }
}
