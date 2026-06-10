using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using HikvisionViewer.Models.Archive;
using HikvisionViewer.Models.Cameras;
using HikvisionViewer.Models.Nvrs;
using HikvisionViewer.Services.NvrCommunication;
using HikvisionViewer.UI.Views;
using HikvisionViewer.VideoEngine.RtspPlayback;

namespace HikvisionViewer.UI;

public partial class MainWindow : Window
{
    private readonly IArchivePlaybackService _archivePlaybackService;
    private readonly Dictionary<string, NvrConnectionOptions> _nvrOptionsById = new(StringComparer.OrdinalIgnoreCase);

    public MainWindow()
        : this(new HikvisionArchivePlaybackService())
    {
    }

    public MainWindow(IArchivePlaybackService archivePlaybackService)
    {
        _archivePlaybackService = archivePlaybackService;
        InitializeComponent();
        InitializeArchiveTimeline();
    }

    public void ShowNvrCameraLists(IEnumerable<NvrCameraList> nvrCameraLists)
    {
        NvrCameraTree.ItemsSource = nvrCameraLists;
    }

    public void SetNvrConnectionOptions(IEnumerable<NvrConnectionOptions> nvrOptions)
    {
        _nvrOptionsById.Clear();

        foreach (var options in nvrOptions)
        {
            _nvrOptionsById[options.Id] = options;
        }
    }

    public void ShowArchiveSegments(IEnumerable<RecordingSegment> segments)
    {
        ArchiveSegmentsList.ItemsSource = segments;
    }

    public async Task PlayLiveStreamsAsync(IEnumerable<CameraInfo> cameras, CancellationToken cancellationToken = default)
    {
        var tiles = new[] { VideoTile1, VideoTile2, VideoTile3, VideoTile4 };
        var cameraList = cameras.Take(tiles.Length).ToArray();

        for (var index = 0; index < tiles.Length; index++)
        {
            await tiles[index].StopAsync(cancellationToken);

            if (index >= cameraList.Length)
            {
                tiles[index].Title = $"Slot {index + 1}";
                continue;
            }

            tiles[index].Title = cameraList[index].Name;
            await tiles[index].PlayLiveAsync(cameraList[index].Stream.Url, cancellationToken);
        }
    }

    private void InitializeArchiveTimeline()
    {
        var today = DateTime.Today;
        ArchiveStartDate.SelectedDate = today;
        ArchiveEndDate.SelectedDate = today;
    }

    private async void LoadRecordingsButton_Click(object sender, RoutedEventArgs e)
    {
        var camera = GetSelectedCamera();

        if (camera is null)
        {
            SetStatus("Select a camera first.");
            return;
        }

        if (!_nvrOptionsById.TryGetValue(camera.Nvr.Id, out var nvrOptions))
        {
            SetStatus("NVR connection options are not configured.");
            return;
        }

        if (!TryReadTimelineRange(out var startTime, out var endTime))
        {
            SetStatus("Invalid date or time range.");
            return;
        }

        try
        {
            SetStatus("Loading recordings...");

            var segments = await _archivePlaybackService.SearchRecordingsAsync(
                new RecordingSearchOptions
                {
                    Nvr = nvrOptions,
                    Camera = camera,
                    StartTime = startTime,
                    EndTime = endTime
                });

            ShowArchiveSegments(segments);
            SetStatus($"Loaded {segments.Count} recording segment(s).");
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
    }

    private void NvrCameraTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (NvrCameraTree.SelectedItem is TreeViewItem { Tag: CameraInfo camera })
        {
            OpenFullscreen(camera.Name, camera.Stream.Url, isArchivePlayback: false);
            e.Handled = true;
            return;
        }

        if (NvrCameraTree.SelectedItem is CameraInfo selectedCamera)
        {
            OpenFullscreen(selectedCamera.Name, selectedCamera.Stream.Url, isArchivePlayback: false);
            e.Handled = true;
        }
    }

    private void VideoTile_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is VideoTile videoTile)
        {
            OpenFullscreen(videoTile.Title);
            e.Handled = true;
        }
    }

    private void ArchiveSegmentsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ArchiveSegmentsList.SelectedItem is RecordingSegment segment)
        {
            PlayArchiveSegment(segment);
        }
    }

    private void OpenFullscreen(string title)
    {
        OpenFullscreen(title, null, isArchivePlayback: false);
    }

    private void OpenFullscreen(string title, string? playbackUri, bool isArchivePlayback)
    {
        var window = new FullscreenVideoWindow
        {
            Owner = this,
            Title = title,
            PlaybackUri = playbackUri,
            PlaybackRequest = playbackUri is null
                ? null
                : new RtspPlaybackRequest
                {
                    RtspUri = playbackUri,
                    IsArchivePlayback = isArchivePlayback
                }
        };

        window.ShowDialog();
    }

    private void PlayArchiveSegment(RecordingSegment segment)
    {
        SetStatus($"Playing archive segment {segment.StartTime:g} - {segment.EndTime:g}");
        OpenFullscreen(segment.Camera.Name, segment.PlaybackUri, isArchivePlayback: true);
    }

    private CameraInfo? GetSelectedCamera()
    {
        return NvrCameraTree.SelectedItem switch
        {
            TreeViewItem { Tag: CameraInfo camera } => camera,
            CameraInfo camera => camera,
            _ => null
        };
    }

    private bool TryReadTimelineRange(out DateTimeOffset startTime, out DateTimeOffset endTime)
    {
        startTime = default;
        endTime = default;

        if (ArchiveStartDate.SelectedDate is not { } startDate ||
            ArchiveEndDate.SelectedDate is not { } endDate)
        {
            return false;
        }

        if (!TimeSpan.TryParse(ArchiveStartTime.Text, out var startClock) ||
            !TimeSpan.TryParse(ArchiveEndTime.Text, out var endClock))
        {
            return false;
        }

        startTime = new DateTimeOffset(startDate.Date.Add(startClock));
        endTime = new DateTimeOffset(endDate.Date.Add(endClock));

        return endTime > startTime;
    }

    private void SetStatus(string message)
    {
        StatusText.Content = message;
    }
}
