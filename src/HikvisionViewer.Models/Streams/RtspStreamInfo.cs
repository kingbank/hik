namespace HikvisionViewer.Models.Streams;

public sealed class RtspStreamInfo
{
    public required string Url { get; init; }

    public required int ChannelNumber { get; init; }

    public required StreamType StreamType { get; init; }

    public required string AuthenticationScheme { get; init; }

    public string? SourceName { get; init; }
}
