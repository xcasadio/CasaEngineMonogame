using CasaEngine.EditorServices.MaterialGraphs;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>The two surfaces of the proof of the unlit template, filled by hand as a graph would fill it.</summary>
internal static class MaterialSurfaceSamples
{
    private const string LinearWrap = "MinFilter = Linear; MagFilter = Linear; MipFilter = Linear; AddressU = Wrap; AddressV = Wrap;";

    internal static string Texture(string name, string sampling = LinearWrap)
        => $"Texture2D {name};\nsampler2D {name}Sampler = sampler_state {{ Texture = <{name}>; {sampling} }};\n";

    /// <summary>What <c>UnlitTexture.fx</c> shows: a texture times a tint.</summary>
    internal static MaterialSurfaceCode Unlit(MaterialSurfaceMode mode = MaterialSurfaceMode.Opaque, string sampling = LinearWrap)
        => new(
            mode,
            "float4 P_tint;\n" + Texture("P_texture", sampling),
            """
            float4 texel = tex2D(P_textureSampler, input.Uv);
            output.Color = texel.rgb * P_tint.rgb;
            output.Opacity = texel.a * P_tint.a;
            output.OpacityMask = output.Opacity;
            """);

    /// <summary>A heavy surface, about 30 nodes: an energy shield with two noises.</summary>
    internal static MaterialSurfaceCode Heavy(MaterialSurfaceMode mode = MaterialSurfaceMode.Transparent)
        => new(
            mode,
            "float4 P_color;\nfloat P_power;\nfloat2 P_speed;\n" + Texture("P_pattern"),
            """
            float facing = saturate(dot(input.NormalWS, input.ViewDirectionWS));
            float rim = pow(1.0f - facing, P_power);
            float2 drift = input.Time * P_speed;
            float2 slowUv = input.Uv + drift;
            float2 fastUv = input.Uv * 2.0f + drift * -1.7f;
            float noiseA = SurfaceNoise(slowUv * 6.0f);
            float noiseB = SurfaceNoise(fastUv * 9.0f);
            float4 pattern = tex2D(P_patternSampler, slowUv);
            float4 detail = tex2D(P_patternSampler, fastUv);
            float mixed = lerp(noiseA, noiseB, 0.5f);
            float cells = smoothstep(0.35f, 0.65f, mixed);
            float ridge = step(0.25f, pattern.r * detail.g);
            float energy = saturate(rim + cells * ridge);
            float3 tone = lerp(P_color.rgb * 0.25f, P_color.rgb, energy);
            output.Color = tone * (1.0f - rim * 0.3f) + pattern.rgb * 0.1f;
            output.Emissive = P_color.rgb * rim * 2.0f;
            output.Opacity = saturate(energy + rim) * P_color.a;
            output.OpacityMask = output.Opacity;
            """,
            UsesEmissive: true);
}
