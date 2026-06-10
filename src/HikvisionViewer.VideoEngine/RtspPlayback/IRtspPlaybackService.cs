namespace HikvisionViewer.VideoEngine.RtspPlayback;

public interface IRtspPlaybackService : IAsyncDisposable
{
    event EventHandler<VideoFrameReadyEventArgs>? FrameReady;

    event EventHandler<RtspPlaybackStatusChangedEventArgs>? StatusChanged;

    bool IsPlaying { get; }

    Task PlayAsync(string rtspUri, CancellationToken cancellationToken = default);

    Task PlayLiveAsync(string liveRtspUri, CancellationToken cancellationToken = default);

    Task PlayArchiveAsync(string archiveRtspUri, CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);
}
