namespace Shop.Payments;

/// <summary>Configuration keys used by the payment module. Values come from appsettings.json.</summary>
public static class SettingKeys
{
    /// <summary>Gateway base URL.</summary>
    public const string GatewayBaseUrl = "Payments:Gateway:BaseUrl";

    /// <summary>Per-request gateway timeout, in milliseconds.</summary>
    public const string GatewayTimeoutMs = "Payments:Gateway:TimeoutMs"; // #SEE:X2

    /// <summary>Maximum attempts for a gateway call, including the first one.</summary>
    public const string GatewayMaxAttempts = "Payments:Gateway:MaxAttempts";

    /// <summary>Shared secret used to sign webhook payloads.</summary>
    public const string WebhookSecret = "Payments:Webhook:Secret";

    /// <summary>Days after purchase during which a refund is allowed.</summary>
    public const string RefundWindowDays = "Payments:Refund:WindowDays";
}

/// <summary>Read-only access to configuration. Returns null when a key is not configured.</summary>
public interface ISettings
{
    string? Get(string key);
}
