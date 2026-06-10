namespace HikvisionViewer.VideoEngine.RtspPlayback;

public sealed class VideoFrameReadyEventArgs : EventArgs
{
    public VideoFrameReadyEventArgs(VideoFrame frame)
    {
        Frame = frame;
    }

    public VideoFrame Frame { get; }
}
