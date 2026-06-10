using System.Windows;
using System.Windows.Controls;

namespace HikvisionViewer.UI.Views;

public partial class VideoTile : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(string),
        typeof(VideoTile),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty VideoContentProperty = DependencyProperty.Register(
        nameof(VideoContent),
        typeof(object),
        typeof(VideoTile),
        new PropertyMetadata(null));

    public VideoTile()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public object? VideoContent
    {
        get => GetValue(VideoContentProperty);
        set => SetValue(VideoContentProperty, value);
    }

    public Task PlayLiveAsync(string rtspUri, CancellationToken cancellationToken = default)
    {
        return PlayerView.PlayLiveAsync(rtspUri, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        return PlayerView.StopAsync(cancellationToken);
    }
}
