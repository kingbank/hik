namespace HikvisionViewer.VideoEngine.RtspPlayback;

public sealed class VideoFrame
{
    public VideoFrame(byte[] pixels, int width, int height, int stride, long sequenceNumber)
    {
        Pixels = pixels;
        Width = width;
        Height = height;
        Stride = stride;
        SequenceNumber = sequenceNumber;
    }

    public byte[] Pixels { get; }

    public int Width { get; }

    public int Height { get; }

    public int Stride { get; }

    public long SequenceNumber { get; }
}
