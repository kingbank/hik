using HikvisionViewer.Models.Nvrs;

namespace HikvisionViewer.Services.NvrCommunication;

public interface INvrConnectionService
{
    Task<IReadOnlyList<NvrCameraList>> GetCamerasAsync(
        IReadOnlyCollection<NvrConnectionOptions> nvrs,
        CancellationToken cancellationToken = default);
}
