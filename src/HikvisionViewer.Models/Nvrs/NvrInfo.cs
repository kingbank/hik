namespace HikvisionViewer.Models.Nvrs;

public sealed class NvrInfo
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string IpAddress { get; init; }

    public int HttpPort { get; init; }

    public bool UseHttps { get; init; }

    public int RtspPort { get; init; }
}
