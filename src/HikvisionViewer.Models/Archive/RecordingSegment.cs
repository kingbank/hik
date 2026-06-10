using HikvisionViewer.Models.Cameras;
using HikvisionViewer.Models.Nvrs;

namespace HikvisionViewer.Models.Archive;

public sealed class RecordingSegment
{
    public required string Id { get; init; }

    public required NvrInfo Nvr { get; init; }

    public required CameraInfo Camera { get; init; }

    public required DateTimeOffset StartTime { get; init; }

    public required DateTimeOffset EndTime { get; init; }

    public required string PlaybackUri { get; init; }

    public string? SourceId { get; init; }

    public string? MetadataDescriptor { get; init; }

    public TimeSpan Duration => EndTime - StartTime;
}
