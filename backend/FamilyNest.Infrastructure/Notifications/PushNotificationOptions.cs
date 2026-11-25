namespace FamilyNest.Infrastructure.Notifications;

public sealed class PushNotificationOptions
{
    public const string SectionName = "Notifications";

    public bool Enabled { get; set; }
    public int LowBatteryThresholdPercent { get; set; } = 10;
    public FirebasePushOptions Fcm { get; set; } = new();
    public ApplePushOptions Apns { get; set; } = new();
}

public sealed class FirebasePushOptions
{
    public string ProjectId { get; set; } = string.Empty;
    public string ClientEmail { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
}

public sealed class ApplePushOptions
{
    public string TeamId { get; set; } = string.Empty;
    public string KeyId { get; set; } = string.Empty;
    public string BundleId { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;
    public bool UseSandbox { get; set; } = true;
}
