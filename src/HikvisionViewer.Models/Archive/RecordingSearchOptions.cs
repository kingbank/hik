using HikvisionViewer.Models.Cameras;
using HikvisionViewer.Models.Nvrs;

namespace HikvisionViewer.Models.Archive;

public sealed class RecordingSearchOptions
{
    public required NvrConnectionOptions Nvr { get; init; }

    public required CameraInfo Camera { get; init; }

    public required DateTimeOffset StartTime { get; init; }

    public required DateTimeOffset EndTime { get; init; }

    public int MaxResults { get; init; } = 100;
}
