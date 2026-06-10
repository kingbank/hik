using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using HikvisionViewer.VideoEngine.RtspPlayback;

namespace HikvisionViewer.UI.Views;

public partial class RtspVideoView : UserControl, IAsyncDisposable
{
    private readonly IRtspPlaybackService _playbackService;
    private WriteableBitmap? _bitmap;

    public RtspVideoView()
        : this(new RtspPlaybackService())
    {
    }

    public RtspVideoView(IRtspPlaybackService playbackService)
    {
        _playbackService = playbackService;
        InitializeComponent();

        _playbackService.FrameReady += OnFrameReady;
        _playbackService.StatusChanged += OnStatusChanged;
        Unloaded += OnUnloaded;
    }

    public Task PlayLiveAsync(string rtspUri, CancellationToken cancellationToken = default)
    {
        return _playbackService.PlayLiveAsync(rtspUri, cancellationToken);
    }

    public Task PlayArchiveAsync(string rtspUri, CancellationToken cancellationToken = default)
    {
        return _playbackService.PlayArchiveAsync(rtspUri, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        return _playbackService.StopAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _playbackService.FrameReady -= OnFrameReady;
        _playbackService.StatusChanged -= OnStatusChanged;
        await _playbackService.DisposeAsync().ConfigureAwait(false);
    }

    private async void OnUnloaded(object sender, RoutedEventArgs e)
    {
        await StopAsync();
    }

    private void OnFrameReady(object? sender, VideoFrameReadyEventArgs e)
    {
        Dispatcher.Invoke(() => RenderFrame(e.Frame));
    }

    private void OnStatusChanged(object? sender, RtspPlaybackStatusChangedEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            StatusText.Text = string.IsNullOrWhiteSpace(e.Message)
                ? e.Status.ToString()
                : $"{e.Status}: {e.Message}";
        });
    }

    private void RenderFrame(VideoFrame frame)
    {
        if (_bitmap is null ||
            _bitmap.PixelWidth != frame.Width ||
            _bitmap.PixelHeight != frame.Height)
        {
            _bitmap = new WriteableBitmap(
                frame.Width,
                frame.Height,
                96,
                96,
                PixelFormats.Bgra32,
                null);
            VideoImage.Source = _bitmap;
        }

        _bitmap.WritePixels(
            new Int32Rect(0, 0, frame.Width, frame.Height),
            frame.Pixels,
            frame.Stride,
            0);
    }
}
