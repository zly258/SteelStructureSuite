// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json.Serialization;

namespace SteelStructureSuite.Services.Dsl;

/// <summary>
/// Parameterized industrial access platform + vertical ladder module contract.
/// Parity with workbench/workbench/industrial_platform.py (KEY = "IndustrialPlatformLadder").
/// </summary>
public sealed record DslIndustrialPlatformLadderSpec
{
    [JsonPropertyName("deckWidthMm")] public double DeckWidthMm { get; init; } = 1200.0;
    [JsonPropertyName("deckDepthMm")] public double DeckDepthMm { get; init; } = 850.0;
    [JsonPropertyName("deckElevationMm")] public double DeckElevationMm { get; init; } = 3000.0;
    [JsonPropertyName("deckThicknessMm")] public double DeckThicknessMm { get; init; } = 12.0;
    [JsonPropertyName("handrailHeightMm")] public double HandrailHeightMm { get; init; } = 1050.0;
    [JsonPropertyName("railDiameterMm")] public double RailDiameterMm { get; init; } = 38.0;
    [JsonPropertyName("kickHeightMm")] public double KickHeightMm { get; init; } = 100.0;
    [JsonPropertyName("kickThicknessMm")] public double KickThicknessMm { get; init; } = 6.0;
    [JsonPropertyName("ladderWidthMm")] public double LadderWidthMm { get; init; } = 400.0;
    [JsonPropertyName("ladderOffsetXmm")] public double LadderOffsetXmm { get; init; } = 0.0;
    [JsonPropertyName("ladderRunoutYmm")] public double LadderRunoutYmm { get; init; } = 45.0;
    [JsonPropertyName("rungSpacingMm")] public double RungSpacingMm { get; init; } = 290.0;
    [JsonPropertyName("rungDiameterMm")] public double RungDiameterMm { get; init; } = 20.0;
    [JsonPropertyName("includeCage")] public bool IncludeCage { get; init; } = false;
    [JsonPropertyName("cageStartHeightMm")] public double CageStartHeightMm { get; init; } = 2200.0;
    [JsonPropertyName("cageRadiusMm")] public double CageRadiusMm { get; init; } = 380.0;
    [JsonPropertyName("kneeCount")] public int KneeCount { get; init; } = 2;
    [JsonPropertyName("kneeDepthMm")] public double KneeDepthMm { get; init; } = 320.0;
    [JsonPropertyName("role")] public string Role { get; init; } = "platform";
    [JsonPropertyName("sourceId")] public string? SourceId { get; init; }
}
