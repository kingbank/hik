# HikvisionViewer

C# .NET 8 WPF desktop application targeting Windows x64.

## Structure

- `HikvisionViewer.UI` - WPF desktop application
- `HikvisionViewer.Services` - NVR communication layer
- `HikvisionViewer.VideoEngine` - RTSP playback layer
- `HikvisionViewer.Models` - Camera, NVR, and stream models
- `HikvisionViewer.Core` - Shared helpers

## NVR Connection

`HikvisionViewer.Services.NvrCommunication.HikvisionNvrConnectionService` connects to up to two Hikvision NVR instances with HTTP Basic authentication and requests the real channel list from Hikvision ISAPI:

```text
GET /ISAPI/Streaming/channels
```

It returns `NvrCameraList` objects, each containing one NVR and the cameras/channels reported by that device.

RTSP URLs use this format:

```text
rtsp://user:pass@ip:554/Streaming/Channels/101
```

The channel number in the RTSP URL comes from the ISAPI response. The service does not hardcode or generate camera channels.

## Archive Playback

`HikvisionViewer.Services.NvrCommunication.HikvisionArchivePlaybackService` searches recordings by camera and time range through Hikvision ISAPI:

```text
POST /ISAPI/ContentMgmt/search
```

The service parses returned `searchMatchItem` entries and exposes them as `RecordingSegment` objects. Archive playback uses the `playbackURI` returned by the NVR for the selected segment.

The WPF UI includes a simple archive timeline: select a camera, choose start/end date and time, load recordings, then click a returned segment to start archive playback.

## RTSP Playback

RTSP playback is implemented in `HikvisionViewer.VideoEngine` with the `FFmpeg.AutoGen` NuGet package.

Pipeline:

1. Open RTSP URL with FFmpeg over TCP.
2. Find the video stream.
3. Open the matching FFmpeg decoder.
4. Decode packets into video frames.
5. Convert decoded frames to BGRA with `sws_scale`.
6. Raise `VideoFrame` events.
7. Render frames in WPF with `WriteableBitmap`.

`RtspPlaybackService` supports:

- live RTSP playback through `PlayLiveAsync`
- archive RTSP playback through `PlayArchiveAsync`
- stop through `StopAsync`
- automatic reconnect when the RTSP read loop ends or fails

`RtspVideoView` is the WPF rendering component. The default 2x2 grid can play up to four independent live RTSP streams through separate `VideoTile` instances.

## Build

Install the .NET 8 SDK on Windows, then run:

```powershell
dotnet build .\HikvisionViewer.sln -c Release -p:Platform=x64
```
