namespace Auction.Infrastructure.Options;

public sealed class FeatureFlagsOptions
{
    public const string SectionName = "FeatureFlags";

    public bool EnableSlotMachine { get; set; } = true;
    public bool EnableBailout { get; set; } = true;
    public bool EnableBots { get; set; } = true;
}