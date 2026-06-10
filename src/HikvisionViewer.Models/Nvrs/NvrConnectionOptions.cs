namespace HikvisionViewer.Models.Nvrs;

public sealed class NvrConnectionOptions
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string IpAddress { get; init; }

    public int HttpPort { get; init; } = 80;

    public bool UseHttps { get; init; }

    public int RtspPort { get; init; } = 554;

    public required string Username { get; init; }

    public required string Password { get; init; }
}
