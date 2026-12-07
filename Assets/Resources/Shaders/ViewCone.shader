// Amber's view cone: a faint, chunky-dithered tint that is cut off at the room's walls and ceiling.
// Driven by Assets/FuckedUpLightCone.cs, which feeds it the room bounds and the cone's origin.
Shader "GoodSoup/View Cone" {
  Properties {
    _Color("Color", Color) = (1, 0.95, 0.6, 1)
    _Opacity("Opacity", Range(0, 1)) = 0.28
    _Coverage("Dither Coverage", Range(0, 1)) = 0.5
    _PixelSize("Dither Pixel Size", Float) = 3
    _FadeStart("Fade Start (0-1 along cone)", Range(0, 1)) = 0.35
    _EndCoverage("Coverage At Far End", Range(0, 1)) = 0.15
    _EdgeSoftness("Clip Edge Fade (world units)", Float) = 0.6
  }

  SubShader {
    Tags {
      "Queue" = "Transparent"
      "RenderType" = "Transparent"
      "IgnoreProjector" = "True"
    }

    Pass {
      Name "ViewCone"
      Cull Back
      ZWrite Off
      ZTest LEqual
      Blend SrcAlpha OneMinusSrcAlpha

      CGPROGRAM
      #include "UnityCG.cginc"

      #pragma vertex vert
      #pragma fragment frag

      struct appdata {
        float4 vertex : POSITION;
      };

      struct v2f {
        float4 position : SV_POSITION;
        float3 worldPos : TEXCOORD0;
      };

      fixed4 _Color;
      float _Opacity, _Coverage, _PixelSize, _FadeStart, _EndCoverage, _EdgeSoftness;
      // Set from script.
      float3 _ClipMin, _ClipMax, _ConeOrigin;
      float _ConeLength;

      v2f vert(appdata input) {
        v2f output;
        output.position = UnityObjectToClipPos(input.vertex);
        output.worldPos = mul(unity_ObjectToWorld, input.vertex).xyz;
        return output;
      }

      // 4x4 ordered dither threshold in [0, 1), without array lookups.
      float bayer2(float2 a) {
        a = floor(a);
        return frac(a.x / 2.0 + a.y * a.y * 0.75);
      }
      float bayer4(float2 a) {
        return bayer2(0.5 * a) * 0.25 + bayer2(a);
      }

      fixed4 frag(v2f input) : SV_Target {
        // Distance inside the room box (negative = outside): cut the cone at walls and ceiling.
        float3 inside = min(input.worldPos - _ClipMin, _ClipMax - input.worldPos);
        float nearest = min(inside.x, min(inside.y, inside.z));
        clip(nearest);

        // Thin out towards the far end and just before the walls so it never ends in a hard slab.
        float along = saturate(distance(input.worldPos, _ConeOrigin) / max(_ConeLength, 0.001));
        float coverage = lerp(_Coverage, _EndCoverage, smoothstep(_FadeStart, 1.0, along));
        coverage *= saturate(nearest / max(_EdgeSoftness, 0.001));

        // Screen-door dither on chunky pixels so it sits with the pixel art.
        float2 block = floor(input.position.xy / max(_PixelSize, 1.0));
        clip(coverage - bayer4(block) - 0.001);

        return fixed4(_Color.rgb, _Opacity);
      }
      ENDCG
    }
  }
}
