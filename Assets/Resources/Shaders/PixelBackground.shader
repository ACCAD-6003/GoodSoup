// Procedural, chunky-pixel backdrop drawn behind a room.
// Driven by Assets/Scripts/UI/PixelBackground.cs, which feeds it a per-room palette.
// It is drawn on a real quad parented to the room camera, just inside the far plane, and writes
// depth like any other opaque object so ProPixelizer's depth-based compositing leaves it alone.
Shader "GoodSoup/Pixel Background" {
  Properties {
    _ColA("Darkest", Color) = (0.16, 0.13, 0.24, 1)
    _ColB("Dark", Color) = (0.22, 0.18, 0.31, 1)
    _ColC("Mid", Color) = (0.29, 0.23, 0.38, 1)
    _ColD("Light", Color) = (0.37, 0.29, 0.45, 1)
    _MoteColor("Mote Color", Color) = (0.85, 0.78, 1, 1)
    _PixelRows("Pixel Rows", Float) = 150
    _FlowSpeed("Flow Speed", Float) = 1
    _MoteSpeed("Mote Speed", Float) = 5
    _MoteDensity("Mote Density", Range(0, 0.02)) = 0.003
    _Seed("Seed", Float) = 0
  }

  SubShader {
    Tags {
      "Queue" = "Background"
      "RenderType" = "Opaque"
      "IgnoreProjector" = "True"
    }

    // Keeps the quad in the camera depth texture when URP runs a depth prepass.
    Pass {
      Name "DepthOnly"
      Tags { "LightMode" = "DepthOnly" }
      Cull Off
      ZWrite On
      ColorMask 0

      CGPROGRAM
      #include "UnityCG.cginc"
      #pragma vertex vert
      #pragma fragment frag
      float4 vert(float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
      fixed4 frag() : SV_Target { return 0; }
      ENDCG
    }

    Pass {
      Name "PixelBackground"
      Tags { "LightMode" = "UniversalForward" }
      Cull Off
      ZTest LEqual
      ZWrite On

      CGPROGRAM
      #include "UnityCG.cginc"

      #pragma vertex vert
      #pragma fragment frag

      struct appdata {
        float4 vertex : POSITION;
        float2 uv : TEXCOORD0;
      };

      struct v2f {
        float4 position : SV_POSITION;
        float2 uv : TEXCOORD0;
      };

      fixed4 _ColA, _ColB, _ColC, _ColD, _MoteColor;
      float _PixelRows, _FlowSpeed, _MoteSpeed, _MoteDensity, _Seed;

      v2f vert(appdata input) {
        v2f output;
        output.position = UnityObjectToClipPos(input.vertex);
        output.uv = input.uv;
        return output;
      }

      float hash21(float2 p) {
        p = frac(p * float2(123.34, 456.21));
        p += dot(p, p + 45.32);
        return frac(p.x * p.y);
      }

      // Smooth value noise.
      float vnoise(float2 p) {
        float2 i = floor(p);
        float2 f = frac(p);
        f = f * f * (3.0 - 2.0 * f);
        float a = hash21(i);
        float b = hash21(i + float2(1, 0));
        float c = hash21(i + float2(0, 1));
        float d = hash21(i + float2(1, 1));
        return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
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
        float aspect = _ScreenParams.x / _ScreenParams.y;
        float2 res = float2(_PixelRows * aspect, _PixelRows);

        // Snap to the chunky pixel grid.
        float2 p = floor(input.uv * res);
        float2 q = p / _PixelRows + _Seed;
        float t = _Time.y * _FlowSpeed;

        // Slow drifting cloud field.
        float n = vnoise(q * 2.2 + float2(t * 0.050, -t * 0.030)) * 0.60
                + vnoise(q * 5.0 + float2(-t * 0.040, t * 0.060)) * 0.30
                + vnoise(q * 11.0 + float2(t * 0.070, t * 0.020)) * 0.10;

        // Darker towards the edges so the room stays the focus.
        float2 c = (p + 0.5) / res - 0.5;
        float vignette = 1.0 - dot(c, c) * 1.8;

        // Stretch the noise so all four bands get used.
        n = (n - 0.5) * 1.9 + 0.5;
        float v = saturate(n * 0.8 + vignette * 0.3 - 0.13);

        // Quantise into four palette bands with ordered dithering between them.
        float level = clamp(floor(v * 3.0 + bayer4(p)), 0.0, 3.0);
        fixed3 col = _ColA.rgb;
        col = lerp(col, _ColB.rgb, step(0.5, level));
        col = lerp(col, _ColC.rgb, step(1.5, level));
        col = lerp(col, _ColD.rgb, step(2.5, level));

        // Sparse twinkling motes drifting upwards one pixel at a time (two parallax layers).
        float mt = _Time.y * _MoteSpeed;
        float2 m1 = p + float2(floor(sin(p.y * 0.07 + mt * 0.05) * 2.0), -floor(mt));
        float h1 = hash21(m1 + 17.0 + _Seed);
        float star1 = step(1.0 - _MoteDensity, h1);
        float tw1 = 0.55 + 0.45 * sin(_Time.y * 2.5 + h1 * 9000.0);

        float2 m2 = p + float2(floor(sin(p.y * 0.05 - mt * 0.03) * 3.0), -floor(mt * 0.5));
        float h2 = hash21(m2 + 91.0 + _Seed);
        float star2 = step(1.0 - _MoteDensity * 0.7, h2);
        float tw2 = 0.5 + 0.5 * sin(_Time.y * 1.7 + h2 * 7000.0);

        col = lerp(col, _MoteColor.rgb, saturate(star1 * tw1 * 0.75 + star2 * tw2 * 0.35));

        return fixed4(col, 1.0);
      }
      ENDCG
    }
  }
}
