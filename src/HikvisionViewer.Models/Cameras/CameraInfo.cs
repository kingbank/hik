using HikvisionViewer.Models.Nvrs;
using HikvisionViewer.Models.Streams;

namespace HikvisionViewer.Models.Cameras;

public sealed class CameraInfo
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required int ChannelIndex { get; init; }

    public required bool IsEnabled { get; init; }

    public required NvrInfo Nvr { get; init; }

    public required RtspStreamInfo Stream { get; init; }
}
