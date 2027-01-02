// SPDX-License-Identifier: GPL-3.0-only
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif

namespace SteelStructureSuite.Services.Dsl;

/// <summary>
/// Parameterized industrial access platform + vertical ladder module contract.
/// Parity with workbench/workbench/industrial_platform.py (KEY = "IndustrialPlatformLadder").
/// </summary>
public sealed record DslIndustrialPlatformLadderSpec
{
#if NET8_0_OR_GREATER
    [JsonPropertyName("deckWidthMm")]
#endif
    public double DeckWidthMm { get; init; } = 1200.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("deckDepthMm")]
#endif
    public double DeckDepthMm { get; init; } = 850.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("deckElevationMm")]
#endif
    public double DeckElevationMm { get; init; } = 3000.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("deckThicknessMm")]
#endif
    public double DeckThicknessMm { get; init; } = 12.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("handrailHeightMm")]
#endif
    public double HandrailHeightMm { get; init; } = 1050.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("railDiameterMm")]
#endif
    public double RailDiameterMm { get; init; } = 38.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("kickHeightMm")]
#endif
    public double KickHeightMm { get; init; } = 100.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("kickThicknessMm")]
#endif
    public double KickThicknessMm { get; init; } = 6.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("ladderWidthMm")]
#endif
    public double LadderWidthMm { get; init; } = 400.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("ladderOffsetXmm")]
#endif
    public double LadderOffsetXmm { get; init; } = 0.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("ladderRunoutYmm")]
#endif
    public double LadderRunoutYmm { get; init; } = 45.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("rungSpacingMm")]
#endif
    public double RungSpacingMm { get; init; } = 290.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("rungDiameterMm")]
#endif
    public double RungDiameterMm { get; init; } = 20.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("includeCage")]
#endif
    public bool IncludeCage { get; init; } = false;
#if NET8_0_OR_GREATER
    [JsonPropertyName("cageStartHeightMm")]
#endif
    public double CageStartHeightMm { get; init; } = 2200.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("cageRadiusMm")]
#endif
    public double CageRadiusMm { get; init; } = 380.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("kneeCount")]
#endif
    public int KneeCount { get; init; } = 2;
#if NET8_0_OR_GREATER
    [JsonPropertyName("kneeDepthMm")]
#endif
    public double KneeDepthMm { get; init; } = 320.0;
#if NET8_0_OR_GREATER
    [JsonPropertyName("role")]
#endif
    public string Role { get; init; } = "platform";
#if NET8_0_OR_GREATER
    [JsonPropertyName("sourceId")]
#endif
    public string? SourceId { get; init; }
}
