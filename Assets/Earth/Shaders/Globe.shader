// The globe: every pixel looks up its cell number in the id map and the colour of that cell in the palette.
// Look (docs/assets/graphics-ref/design: stylized low-poly planet): natural biome colours with a light owner tint,
// turquoise shallows into deep blue, faceted shading, cream country borders, gold outline on the selected country.
// Direction rule = Earth.Geo.GeoMath.FromDirection (Y is the north pole). Mesh UVs are not used, so there is no seam.
// Biome colours come from the Koppen climate shares (_BiomeA/_BiomeB, data/earth/biomes.gz). The region slab's copy of
// the material (_Detail = 1) also lays the climate's ground picture on the slab plane.
Shader "Earth/Globe"
{
    Properties
    {
        [NoScaleOffset] _IdMap ("Cell id map (R16, row 0 = north)", 2D) = "black" {}
        [NoScaleOffset] _Palette ("Cell colours (pixel 0 = ocean)", 2D) = "white" {}
        [NoScaleOffset] _LandMask ("Soft land mask (R = coast, G = shallow band)", 2D) = "black" {}
        _Unowned ("Palette colour of unowned land", Color) = (0.79, 0.76, 0.66, 1)
        _OwnerTint ("How much the owner colour covers the natural colour", Range(0, 1)) = 0.4
        _BandBoost ("Extra owner colour along its own borders", Range(0, 1)) = 0.4
        _Plain ("Natural ground only: no owner colour, borders or selection (region stage surroundings)", Float) = 0
        [NoScaleOffset] _BiomeA ("Climate shares Forest, Grass, Savanna, Steppe", 2D) = "black" {}
        [NoScaleOffset] _BiomeB ("Climate shares Desert, Tundra, Ice", 2D) = "black" {}
        _Detail ("Ground pictures on the slab plane (region stage only)", Float) = 0
        [NoScaleOffset] _GroundGrass ("Ground: grass", 2D) = "white" {}
        [NoScaleOffset] _GroundDryGrass ("Ground: dry grass", 2D) = "white" {}
        [NoScaleOffset] _GroundSand ("Ground: sand", 2D) = "white" {}
        [NoScaleOffset] _GroundTundra ("Ground: tundra", 2D) = "white" {}
        [NoScaleOffset] _GroundSnow ("Ground: snow", 2D) = "white" {}
        _GroundTile ("Ground picture size (globe units on the slab plane)", Float) = 0.01
        _GroundTint ("How much the climate colour covers the picture", Range(0, 1)) = 0.35
        _GroundCentre ("Slab plane: where it touches the globe", Vector) = (0, 1, 0, 0)
        _GroundEast ("Slab plane: east", Vector) = (1, 0, 0, 0)
        _GroundNorth ("Slab plane: north", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Globe"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_IdMap);
            TEXTURE2D(_Palette);
            TEXTURE2D(_LandMask);
            SAMPLER(sampler_LandMask);
            TEXTURE2D(_BiomeA);
            SAMPLER(sampler_BiomeA);
            TEXTURE2D(_BiomeB);
            TEXTURE2D(_GroundGrass);
            SAMPLER(sampler_GroundGrass); // shared by the five ground pictures
            TEXTURE2D(_GroundDryGrass);
            TEXTURE2D(_GroundSand);
            TEXTURE2D(_GroundTundra);
            TEXTURE2D(_GroundSnow);
            float _Detail;
            float _GroundTile;
            float _GroundTint;
            float4 _GroundCentre;
            float4 _GroundEast;
            float4 _GroundNorth;
            float4 _Unowned;
            float _OwnerTint;
            float _Plain;
            float _BandBoost;
            float4 _IdMap_TexelSize; // z = width, w = height

            // The colour comes from the direction in uv0, not from the position, so a flat region slab
            // (RegionSlab) can be drawn with the same look as the globe under it.
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 direction : TEXCOORD0;
                float3 normal : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionOS = input.direction;
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            // sRGB 0..255 to the linear colour space the project renders in.
            float3 Srgb(float r, float g, float b)
            {
                return SRGBToLinear(float3(r, g, b) / 255.0);
            }

            float3 Hash33(float3 p)
            {
                p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453);
            }

            // Voronoi facets on the sphere: the random 0..1 shade of the facet this direction falls in.
            float Facet(float3 d, float scale)
            {
                float3 p = d * scale;
                float3 i = floor(p);
                float3 f = frac(p);
                float best = 8.0;
                float shade = 0.0;
                for (int z = -1; z <= 1; z++)
                {
                    for (int y = -1; y <= 1; y++)
                    {
                        for (int x = -1; x <= 1; x++)
                        {
                            float3 g = float3(x, y, z);
                            float3 o = Hash33(i + g);
                            float3 r = g + o - f;
                            float dist = dot(r, r);
                            if (dist < best)
                            {
                                best = dist;
                                shade = o.x;
                            }
                        }
                    }
                }

                return shade;
            }

            float Hash12(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Smooth 0..1 value noise.
            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), f.x), lerp(Hash12(i + float2(0, 1)), Hash12(i + 1.0), f.x), f.y);
            }

            float3 SteppeColour()
            {
                return Srgb(170, 176, 104);
            }

            // Climate shares, order Forest, Grass, Savanna, Steppe | Desert, Tundra, Ice (as the file bytes).
            void Shares(float2 uv, out float4 a, out float3 b)
            {
                a = SAMPLE_TEXTURE2D_LOD(_BiomeA, sampler_BiomeA, uv, 0);
                b = SAMPLE_TEXTURE2D_LOD(_BiomeB, sampler_BiomeA, uv, 0).rgb;
            }

            float3 Biome(float4 a, float3 b)
            {
                float total = dot(a, 1.0) + dot(b, 1.0); // 1 everywhere (biomes.gz pixels sum to 255)
                float3 c = a.x * Srgb(62, 142, 47) + a.y * Srgb(125, 184, 58) + a.z * Srgb(190, 186, 80) + a.w * SteppeColour()
                    + b.x * Srgb(226, 176, 96) + b.y * Srgb(168, 172, 120) + b.z * Srgb(246, 248, 252);
                return c / total;
            }

            // A ground picture read at two scales, blended by low-frequency noise so its repeat does not show as a grid.
            float3 Picture(TEXTURE2D_PARAM(tex, smp), float2 g, float2 dx, float2 dy, float blend)
            {
                float3 near = SAMPLE_TEXTURE2D_GRAD(tex, smp, g, dx, dy).rgb;
                float3 far = SAMPLE_TEXTURE2D_GRAD(tex, smp, g * 0.37 + 0.5, dx * 0.37, dy * 0.37).rgb;
                return lerp(near, far, blend);
            }

            // The climates' ground pictures mixed by their shares (a picture whose shares are under 0.01 is not read).
            // Forest uses the grass picture darker; steppe the dry grass picture tinted toward its colour.
            float3 GroundPictures(float4 a, float3 b, float2 g, float2 dx, float2 dy)
            {
                float blend = smoothstep(0.3, 0.7, Noise(g * 0.13));
                float3 sum = 0.0;
                float used = 0.0;
                if (a.x + a.y > 0.01)
                {
                    sum += (a.x * 0.75 + a.y) * Picture(TEXTURE2D_ARGS(_GroundGrass, sampler_GroundGrass), g, dx, dy, blend);
                    used += a.x + a.y;
                }

                if (a.z + a.w > 0.01)
                {
                    float3 dry = Picture(TEXTURE2D_ARGS(_GroundDryGrass, sampler_GroundGrass), g, dx, dy, blend);
                    sum += a.z * dry + a.w * lerp(dry, SteppeColour(), 0.5);
                    used += a.z + a.w;
                }

                if (b.x > 0.01) { sum += b.x * Picture(TEXTURE2D_ARGS(_GroundSand, sampler_GroundGrass), g, dx, dy, blend); used += b.x; }
                if (b.y > 0.01) { sum += b.y * Picture(TEXTURE2D_ARGS(_GroundTundra, sampler_GroundGrass), g, dx, dy, blend); used += b.y; }
                if (b.z > 0.01) { sum += b.z * Picture(TEXTURE2D_ARGS(_GroundSnow, sampler_GroundGrass), g, dx, dy, blend); used += b.z; }
                return sum / used; // some share is at least 1/7
            }

            int CellAt(int x, int y)
            {
                int width = (int)_IdMap_TexelSize.z;
                int height = (int)_IdMap_TexelSize.w;
                x = (x + width) % width;          // wraps across longitude +-180
                y = clamp(y, 0, height - 1);
                return (int)round(LOAD_TEXTURE2D_LOD(_IdMap, int2(x, y), 0).r * 65535.0);
            }

            float3 CellColour(int cell)
            {
                return LOAD_TEXTURE2D_LOD(_Palette, int2(cell, 0), 0).rgb;
            }

            bool Owned(float3 colour)
            {
                return distance(colour, _Unowned.rgb) > 0.02;
            }

            // The palette alpha of the selected country's regions is lowered (GlobeView.Highlight).
            bool Selected(int cell)
            {
                return LOAD_TEXTURE2D_LOD(_Palette, int2(cell, 0), 0).a < 0.7;
            }

            // Distance in texels to the nearest border with another owner (up to 12), by probing eight directions.
            float BorderDistance(int x, int y, int cell, float3 owner, bool owned)
            {
                float nearest = 12.0;
                const int2 dirs[8] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1), int2(1, 1), int2(-1, -1), int2(1, -1), int2(-1, 1) };
                for (int k = 0; k < 8; k++)
                {
                    for (int r = 3; r <= 12; r += 3)
                    {
                        int other = CellAt(x + dirs[k].x * r, y + dirs[k].y * r);
                        if (other == 0 || other == cell)
                        {
                            continue;
                        }

                        float3 otherColour = CellColour(other);
                        if (Owned(otherColour) != owned || (owned && distance(otherColour, owner) > 0.001))
                        {
                            nearest = min(nearest, r);
                            break;
                        }
                    }
                }

                return nearest;
            }

            // The nearest land cell, for pixels the smoothed coast pulls over former water.
            int NearestLand(int x, int y)
            {
                for (int r = 2; r <= 14; r += 3)
                {
                    int c;
                    c = CellAt(x + r, y); if (c != 0) return c;
                    c = CellAt(x - r, y); if (c != 0) return c;
                    c = CellAt(x, y + r); if (c != 0) return c;
                    c = CellAt(x, y - r); if (c != 0) return c;
                    c = CellAt(x + r, y + r); if (c != 0) return c;
                    c = CellAt(x - r, y - r); if (c != 0) return c;
                    c = CellAt(x + r, y - r); if (c != 0) return c;
                    c = CellAt(x - r, y + r); if (c != 0) return c;
                }

                return 0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.directionOS);
                float lat = asin(clamp(d.y, -1.0, 1.0));
                float lon = atan2(d.z, d.x);
                int x = (int)floor((lon / TWO_PI + 0.5) * _IdMap_TexelSize.z);
                int y = (int)floor((0.5 - lat / PI) * _IdMap_TexelSize.w);

                float2 uv = float2(lon / TWO_PI + 0.5, 0.5 - lat / PI);

                // Ground picture coordinates on the slab plane; gradients taken here, outside any branch.
                float3 plane = d / dot(d, _GroundCentre.xyz);
                float2 g = float2(dot(plane, _GroundEast.xyz), dot(plane, _GroundNorth.xyz)) / _GroundTile;
                float2 gdx = ddx(g);
                float2 gdy = ddy(g);
                float2 mask = SAMPLE_TEXTURE2D_LOD(_LandMask, sampler_LandMask, uv, 0).rg;
                float edge = 0.04; // fixed width: derivatives jump at the longitude seam
                float land = smoothstep(0.5 - edge, 0.5 + edge, mask.r);

                // Water: turquoise shallows into deep blue, faint facets, a thin shadow where the land stands.
                float3 water = lerp(Srgb(27, 78, 160), Srgb(52, 204, 204), smoothstep(0.03, 0.46, mask.g));
                water *= 0.93 + 0.14 * Facet(d, 11.0);
                water *= 1.0 - 0.3 * smoothstep(0.28, 0.5, mask.r);

                int cell = CellAt(x, y);
                if (cell == 0 && land > 0.0)
                {
                    cell = NearestLand(x, y);
                }

                float3 colour = water;
                if (cell != 0)
                {
                    float3 owner = CellColour(cell);
                    bool owned = Owned(owner) && _Plain < 0.5;
                    float4 sharesA;
                    float3 sharesB;
                    Shares(uv, sharesA, sharesB);
                    float3 ground = Biome(sharesA, sharesB);
                    if (_Detail > 0.5)
                    {
                        ground = lerp(GroundPictures(sharesA, sharesB, g, gdx, gdy), ground, _GroundTint);
                    }

                    ground *= 0.88 + 0.24 * Facet(d, 26.0);
                    if (owned)
                    {
                        // Strongest right at a border with another owner, fading over about 12 texels inward.
                        float band = 1.0 - smoothstep(0.0, 12.0, BorderDistance(x, y, cell, owner, owned));
                        ground = lerp(ground, owner, saturate(_OwnerTint + _BandBoost * band));
                    }

                    bool selected = Selected(cell) && _Plain < 0.5;
                    if (selected)
                    {
                        ground = lerp(ground, Srgb(255, 214, 120), 0.12);
                    }

                    // Cell lines are faint, country (colour) borders are cream, the selected country is outlined in gold.
                    float cellLine = 0.0;
                    float countryLine = 0.0;
                    float goldLine = 0.0;
                    const int2 steps[4] = { int2(1, 0), int2(-1, 0), int2(0, 1), int2(0, -1) };
                    for (int k = 0; k < 4 && _Plain < 0.5; k++)
                    {
                        for (int r = 1; r <= 2; r++)
                        {
                            int other = CellAt(x + steps[k].x * r, y + steps[k].y * r);
                            if (other == cell || other == 0)
                            {
                                continue;
                            }

                            float3 otherColour = CellColour(other);
                            if (Selected(other) != selected)
                            {
                                goldLine = 1.0;
                            }
                            else if (r == 1)
                            {
                                bool differs = Owned(otherColour) != owned || (owned && distance(otherColour, owner) > 0.001);
                                countryLine = differs ? 1.0 : countryLine;
                                cellLine = 1.0;
                            }
                        }
                    }

                    ground = lerp(ground, ground * (owned ? 0.95 : 0.9), cellLine);
                    ground = lerp(ground, Srgb(250, 241, 214), 0.8 * countryLine);
                    ground = lerp(ground, Srgb(255, 200, 70), goldLine);

                    // The land stands above the sea: a light cliff edge along the coast.
                    ground = lerp(ground, Srgb(250, 244, 226), 0.35 * (1.0 - smoothstep(0.5, 0.66, mask.r)));
                    colour = lerp(water, ground, land);
                }

                float3 normal = normalize(input.normalWS);
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                float lambert = saturate(dot(normal, normalize(float3(0.4, 0.6, -0.7))));
                float rim = pow(1.0 - saturate(dot(normal, view)), 3.0);
                colour = colour * (0.55 + 0.55 * lambert) + Srgb(110, 190, 255) * rim * 0.6;
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
}
