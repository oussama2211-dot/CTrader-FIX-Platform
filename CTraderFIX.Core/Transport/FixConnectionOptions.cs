namespace CTraderFIX.Core.Transport;

public sealed class FixConnectionOptions
{
    public string Host { get; init; } = "demo.cfixapi.com";
    public int Port { get; init; } = 5211;

    public required string SenderCompId { get; init; }
    public string TargetCompId { get; init; } = "CSERVER";
    public string TargetSubId { get; init; } = "QUOTE";
    public string SenderSubId { get; init; } = "QUOTE";

    public required string Username { get; init; }
    public required string Password { get; init; }

    public int HeartbeatSeconds { get; init; } = 30;
}
