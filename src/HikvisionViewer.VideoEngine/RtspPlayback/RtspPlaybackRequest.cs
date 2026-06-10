namespace HikvisionViewer.VideoEngine.RtspPlayback;

public sealed class RtspPlaybackRequest
{
    public required string RtspUri { get; init; }

    public required bool IsArchivePlayback { get; init; }
}
