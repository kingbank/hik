using HikvisionViewer.Models.Archive;

namespace HikvisionViewer.Services.NvrCommunication;

public interface IArchivePlaybackService
{
    Task<IReadOnlyList<RecordingSegment>> SearchRecordingsAsync(
        RecordingSearchOptions options,
        CancellationToken cancellationToken = default);
}
