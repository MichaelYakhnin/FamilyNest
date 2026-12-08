namespace FamilyNest.Infrastructure.Retention;

public sealed class DataRetentionOptions
{
    public const string SectionName = "DataRetention";

    /// <summary>Days of location history and place events to keep.</summary>
    public int LocationHistoryDays { get; set; } = 30;
}
