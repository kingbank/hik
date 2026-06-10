using System.Windows;
using System.Windows.Input;
using HikvisionViewer.VideoEngine.RtspPlayback;

namespace HikvisionViewer.UI.Views;

public partial class FullscreenVideoWindow : Window
{
    public static readonly DependencyProperty VideoContentProperty = DependencyProperty.Register(
        nameof(VideoContent),
        typeof(object),
        typeof(FullscreenVideoWindow),
        new PropertyMetadata(null));

    public static readonly DependencyProperty PlaybackUriProperty = DependencyProperty.Register(
        nameof(PlaybackUri),
        typeof(string),
        typeof(FullscreenVideoWindow),
        new PropertyMetadata(null));

    public static readonly DependencyProperty PlaybackRequestProperty = DependencyProperty.Register(
        nameof(PlaybackRequest),
        typeof(RtspPlaybackRequest),
        typeof(FullscreenVideoWindow),
        new PropertyMetadata(null));

    public FullscreenVideoWindow()
    {
        InitializeComponent();
    }

    public object? VideoContent
    {
        get => GetValue(VideoContentProperty);
        set => SetValue(VideoContentProperty, value);
    }

    public string? PlaybackUri
    {
        get => (string?)GetValue(PlaybackUriProperty);
        set => SetValue(PlaybackUriProperty, value);
    }

    public RtspPlaybackRequest? PlaybackRequest
    {
        get => (RtspPlaybackRequest?)GetValue(PlaybackRequestProperty);
        set => SetValue(PlaybackRequestProperty, value);
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (PlaybackRequest is null)
        {
            return;
        }

        if (PlaybackRequest.IsArchivePlayback)
        {
            await PlayerView.PlayArchiveAsync(PlaybackRequest.RtspUri);
        }
        else
        {
            await PlayerView.PlayLiveAsync(PlaybackRequest.RtspUri);
        }
    }

    private async void Window_Closed(object? sender, EventArgs e)
    {
        await PlayerView.StopAsync();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }

    private void Window_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        Close();
    }
}
