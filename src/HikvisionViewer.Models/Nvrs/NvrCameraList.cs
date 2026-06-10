using HikvisionViewer.Models.Cameras;

namespace HikvisionViewer.Models.Nvrs;

public sealed class NvrCameraList
{
    public required NvrInfo Nvr { get; init; }

    public required IReadOnlyList<CameraInfo> Cameras { get; init; }
}
