Shader "GoodSoup/Even Room Walls"
{
    Properties
    {
        _BaseColor ("Paint", Color) = (1, 1, 1, 1)
        _BaseMap ("Surface Artwork", 2D) = "white" {}
        _Wear ("Paint Wear", Range(0, 1)) = 0.5
        _FloorY ("Room Floor Height", Float) = 0
        _RentalRepairs ("Rental Repairs", Range(0, 1)) = 0
        _FaceShade ("Face Shading", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Even wall light"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Wear;
                float _FloorY;
                float _RentalRepairs;
                float _FaceShade;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }
            float PaintHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }
            float PaintNoise(float2 p)
            {
                float2 id = floor(p);
                float2 xy = frac(p);
                xy = xy * xy * (3 - 2 * xy);
                return lerp(lerp(PaintHash(id), PaintHash(id + float2(1, 0)), xy.x),
                    lerp(PaintHash(id + float2(0, 1)), PaintHash(id + 1), xy.x), xy.y);
            }
            float PaintWear(float2 uv)
            {
                // Use the same approximately four-centimetre grid as the room's props.
                float2 pixel = floor(uv * 25) / 25;
                float roller = PaintNoise(pixel * float2(2.7, .66)) - .5;
                float stipple = PaintHash(floor(pixel * 25 + .1)) - .5;
                float2 section = pixel / float2(.84, .64);
                float2 id = floor(section);
                float2 spot = frac(section) - float2(.25 + .45 * PaintHash(id + 7), .25 + .45 * PaintHash(id + 19));
                float patch = (1 - smoothstep(.50, .96, length(spot * float2(4, 5)))) * step(.59, PaintHash(id + 13));
                float nearFloor = 1 - smoothstep(.07, .78, uv.y);
                float scuff = smoothstep(.63, .80, PaintNoise(pixel * float2(10, 19))) * nearFloor;
                return .10 * roller + .058 * stipple + .052 * patch - .16 * scuff - .033 * nearFloor;
            }            float RentalRepairs(float2 uv)
            {
                float2 pixel = floor(uv * 24) / 24;
                float2 cell = pixel / float2(1.54, 1.22);
                float2 id = floor(cell);
                float2 center = float2(.24 + .48 * PaintHash(id + 21), .30 + .35 * PaintHash(id + 16));
                float2 d = abs(frac(cell) - center);
                float repaired = (1 - smoothstep(.78, 1.04, max(d.x * 4.7, d.y * 7.2))) * step(.65, PaintHash(id + 12));
                float nail = (1 - smoothstep(.022, .042, length(d * float2(1.1, 1.35)))) * step(.68, PaintHash(id + 22));
                float overspray = (1 - smoothstep(.084, .17, pixel.y + .045 * PaintNoise(pixel * 7))) * smoothstep(-.08, .025, pixel.y);
                return .073 * repaired - .14 * nail + .055 * overspray;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                // Keep one consistent value on each wall plane. Room spotlights still shade
                // the furniture, characters and floor through their existing materials.
                half planeLight = .80h + .20h * abs(normal.x) + .10h * max(normal.y, 0);
                float horizontal = abs(normal.x) > abs(normal.z) ? input.positionWS.z : input.positionWS.x;
                float2 wallUV = float2(horizontal, input.positionWS.y - _FloorY);
                float wear = _Wear * PaintWear(wallUV) + _RentalRepairs * RentalRepairs(wallUV);
                float surfaceLight = lerp(1, planeLight, _FaceShade) + wear;
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb * surfaceLight, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
    }
}


