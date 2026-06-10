using FFmpeg.AutoGen;

namespace HikvisionViewer.VideoEngine.RtspPlayback;

public sealed unsafe class RtspPlaybackService : IRtspPlaybackService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(3);

    private readonly object _syncRoot = new();
    private CancellationTokenSource? _playbackCancellation;
    private Task? _playbackTask;
    private long _sequenceNumber;

    static RtspPlaybackService()
    {
        ffmpeg.avformat_network_init();
    }

    public event EventHandler<VideoFrameReadyEventArgs>? FrameReady;

    public event EventHandler<RtspPlaybackStatusChangedEventArgs>? StatusChanged;

    public bool IsPlaying { get; private set; }

    public Task PlayAsync(string rtspUri, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rtspUri);

        lock (_syncRoot)
        {
            _playbackCancellation?.Cancel();
            _playbackCancellation?.Dispose();
            _playbackCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            IsPlaying = true;
            _playbackTask = Task.Run(
                () => PlaybackLoopAsync(rtspUri, _playbackCancellation.Token),
                CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    public Task PlayLiveAsync(string liveRtspUri, CancellationToken cancellationToken = default)
    {
        return PlayAsync(liveRtspUri, cancellationToken);
    }

    public Task PlayArchiveAsync(string archiveRtspUri, CancellationToken cancellationToken = default)
    {
        return PlayAsync(archiveRtspUri, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        Task? playbackTask;

        lock (_syncRoot)
        {
            IsPlaying = false;
            _playbackCancellation?.Cancel();
            playbackTask = _playbackTask;
        }

        if (playbackTask is not null)
        {
            try
            {
                await playbackTask.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        RaiseStatus(RtspPlaybackStatus.Stopped);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _playbackCancellation?.Dispose();
    }

    private async Task PlaybackLoopAsync(string rtspUri, CancellationToken cancellationToken)
    {
        var firstAttempt = true;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                RaiseStatus(firstAttempt ? RtspPlaybackStatus.Connecting : RtspPlaybackStatus.Reconnecting);
                DecodeStream(rtspUri, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                RaiseStatus(RtspPlaybackStatus.Failed, ex.Message);
            }

            firstAttempt = false;

            if (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(ReconnectDelay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private void DecodeStream(string rtspUri, CancellationToken cancellationToken)
    {
        AVFormatContext* formatContext = null;
        AVCodecContext* codecContext = null;
        AVPacket* packet = null;
        AVFrame* decodedFrame = null;
        AVFrame* bgraFrame = null;
        SwsContext* scaleContext = null;
        byte* frameBuffer = null;
        AVDictionary* options = null;

        try
        {
            ffmpeg.av_dict_set(&options, "rtsp_transport", "tcp", 0);
            ffmpeg.av_dict_set(&options, "stimeout", "5000000", 0);

            ThrowIfError(ffmpeg.avformat_open_input(&formatContext, rtspUri, null, &options), "open RTSP input");
            ThrowIfError(ffmpeg.avformat_find_stream_info(formatContext, null), "read stream info");

            var streamIndex = ffmpeg.av_find_best_stream(
                formatContext,
                AVMediaType.AVMEDIA_TYPE_VIDEO,
                -1,
                -1,
                null,
                0);
            ThrowIfError(streamIndex, "find video stream");

            var stream = formatContext->streams[streamIndex];
            var codec = ffmpeg.avcodec_find_decoder(stream->codecpar->codec_id);

            if (codec is null)
            {
                throw new InvalidOperationException("FFmpeg could not find a decoder for the RTSP video stream.");
            }

            codecContext = ffmpeg.avcodec_alloc_context3(codec);

            if (codecContext is null)
            {
                throw new InvalidOperationException("FFmpeg could not allocate codec context.");
            }

            ThrowIfError(ffmpeg.avcodec_parameters_to_context(codecContext, stream->codecpar), "copy codec parameters");
            ThrowIfError(ffmpeg.avcodec_open2(codecContext, codec, null), "open codec");

            packet = ffmpeg.av_packet_alloc();
            decodedFrame = ffmpeg.av_frame_alloc();
            bgraFrame = ffmpeg.av_frame_alloc();

            if (packet is null || decodedFrame is null || bgraFrame is null)
            {
                throw new InvalidOperationException("FFmpeg could not allocate packet or frame buffers.");
            }

            var width = codecContext->width;
            var height = codecContext->height;
            var pixelFormat = (AVPixelFormat)codecContext->pix_fmt;
            var targetFormat = AVPixelFormat.AV_PIX_FMT_BGRA;
            var bufferSize = ffmpeg.av_image_get_buffer_size(targetFormat, width, height, 1);

            frameBuffer = (byte*)ffmpeg.av_malloc((ulong)bufferSize);

            if (frameBuffer is null)
            {
                throw new InvalidOperationException("FFmpeg could not allocate converted frame buffer.");
            }

            ThrowIfError(
                ffmpeg.av_image_fill_arrays(
                    ref bgraFrame->data,
                    ref bgraFrame->linesize,
                    frameBuffer,
                    targetFormat,
                    width,
                    height,
                    1),
                "prepare converted frame buffer");

            scaleContext = ffmpeg.sws_getContext(
                width,
                height,
                pixelFormat,
                width,
                height,
                targetFormat,
                ffmpeg.SWS_BILINEAR,
                null,
                null,
                null);

            if (scaleContext is null)
            {
                throw new InvalidOperationException("FFmpeg could not create scaler context.");
            }

            RaiseStatus(RtspPlaybackStatus.Playing);

            while (!cancellationToken.IsCancellationRequested)
            {
                var readResult = ffmpeg.av_read_frame(formatContext, packet);

                if (readResult < 0)
                {
                    break;
                }

                try
                {
                    if (packet->stream_index == streamIndex)
                    {
                        DecodePacket(codecContext, packet, decodedFrame, bgraFrame, scaleContext, width, height, cancellationToken);
                    }
                }
                finally
                {
                    ffmpeg.av_packet_unref(packet);
                }
            }
        }
        finally
        {
            if (options is not null)
            {
                ffmpeg.av_dict_free(&options);
            }

            if (scaleContext is not null)
            {
                ffmpeg.sws_freeContext(scaleContext);
            }

            if (frameBuffer is not null)
            {
                ffmpeg.av_free(frameBuffer);
            }

            if (bgraFrame is not null)
            {
                ffmpeg.av_frame_free(&bgraFrame);
            }

            if (decodedFrame is not null)
            {
                ffmpeg.av_frame_free(&decodedFrame);
            }

            if (packet is not null)
            {
                ffmpeg.av_packet_free(&packet);
            }

            if (codecContext is not null)
            {
                ffmpeg.avcodec_free_context(&codecContext);
            }

            if (formatContext is not null)
            {
                ffmpeg.avformat_close_input(&formatContext);
            }
        }
    }

    private void DecodePacket(
        AVCodecContext* codecContext,
        AVPacket* packet,
        AVFrame* decodedFrame,
        AVFrame* bgraFrame,
        SwsContext* scaleContext,
        int width,
        int height,
        CancellationToken cancellationToken)
    {
        ThrowIfError(ffmpeg.avcodec_send_packet(codecContext, packet), "send packet to decoder");

        while (!cancellationToken.IsCancellationRequested)
        {
            var receiveResult = ffmpeg.avcodec_receive_frame(codecContext, decodedFrame);

            if (receiveResult == ffmpeg.AVERROR(ffmpeg.EAGAIN) || receiveResult == ffmpeg.AVERROR_EOF)
            {
                break;
            }

            ThrowIfError(receiveResult, "receive decoded frame");

            ffmpeg.sws_scale(
                scaleContext,
                decodedFrame->data,
                decodedFrame->linesize,
                0,
                height,
                bgraFrame->data,
                bgraFrame->linesize);

            RaiseFrame(CreateFrame(bgraFrame, width, height));
            ffmpeg.av_frame_unref(decodedFrame);
        }
    }

    private VideoFrame CreateFrame(AVFrame* bgraFrame, int width, int height)
    {
        var stride = bgraFrame->linesize[0];
        var pixels = new byte[stride * height];

        fixed (byte* destination = pixels)
        {
            Buffer.MemoryCopy(bgraFrame->data[0], destination, pixels.Length, pixels.Length);
        }

        return new VideoFrame(pixels, width, height, stride, Interlocked.Increment(ref _sequenceNumber));
    }

    private static void ThrowIfError(int error, string operation)
    {
        if (error >= 0)
        {
            return;
        }

        var buffer = stackalloc byte[1024];
        ffmpeg.av_strerror(error, buffer, 1024);
        var message = System.Text.Encoding.UTF8.GetString(buffer, 1024).TrimEnd('\0');

        throw new InvalidOperationException($"FFmpeg failed to {operation}: {message}");
    }

    private void RaiseFrame(VideoFrame frame)
    {
        FrameReady?.Invoke(this, new VideoFrameReadyEventArgs(frame));
    }

    private void RaiseStatus(RtspPlaybackStatus status, string? message = null)
    {
        StatusChanged?.Invoke(this, new RtspPlaybackStatusChangedEventArgs(status, message));
    }
}
