namespace HikvisionViewer.VideoEngine.RtspPlayback;

public sealed class RtspPlaybackStatusChangedEventArgs : EventArgs
{
    public RtspPlaybackStatusChangedEventArgs(RtspPlaybackStatus status, string? message = null)
    {
        Status = status;
        Message = message;
    }

    public RtspPlaybackStatus Status { get; }

    public string? Message { get; }
}
