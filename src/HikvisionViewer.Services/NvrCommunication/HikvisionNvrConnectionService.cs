using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using HikvisionViewer.Models.Cameras;
using HikvisionViewer.Models.Nvrs;
using HikvisionViewer.Models.Streams;

namespace HikvisionViewer.Services.NvrCommunication;

public sealed class HikvisionNvrConnectionService : INvrConnectionService
{
    public const int MaxSupportedNvrInstances = 2;

    private const string BasicAuthenticationScheme = "Basic";
    private const string StreamingChannelsPath = "/ISAPI/Streaming/channels";

    private readonly HttpClient _httpClient;

    public HikvisionNvrConnectionService()
        : this(new HttpClient())
    {
    }

    public HikvisionNvrConnectionService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<IReadOnlyList<NvrCameraList>> GetCamerasAsync(
        IReadOnlyCollection<NvrConnectionOptions> nvrs,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(nvrs);
        ValidateNvrCollection(nvrs);

        var cameraListTasks = nvrs.Select(nvr => GetCamerasForNvrAsync(nvr, cancellationToken));
        var cameraLists = await Task.WhenAll(cameraListTasks).ConfigureAwait(false);

        return cameraLists;
    }

    private async Task<NvrCameraList> GetCamerasForNvrAsync(
        NvrConnectionOptions options,
        CancellationToken cancellationToken)
    {
        var nvr = CreateNvrInfo(options);
        var responseXml = await RequestStreamingChannelsAsync(options, cancellationToken).ConfigureAwait(false);
        var cameras = ParseStreamingChannels(responseXml, nvr, options).ToArray();

        return new NvrCameraList
        {
            Nvr = nvr,
            Cameras = cameras
        };
    }

    private async Task<string> RequestStreamingChannelsAsync(
        NvrConnectionOptions options,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildIsapiUri(options, StreamingChannelsPath));
        request.Headers.Authorization = BuildBasicAuthenticationHeader(options);

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Hikvision NVR '{options.Name}' returned HTTP {(int)response.StatusCode} while requesting channels.");
        }

        return content;
    }

    private static IEnumerable<CameraInfo> ParseStreamingChannels(
        string responseXml,
        NvrInfo nvr,
        NvrConnectionOptions options)
    {
        var document = XDocument.Parse(responseXml);
        var streamingChannels = document
            .Descendants()
            .Where(element => element.Name.LocalName == "StreamingChannel");

        foreach (var channel in streamingChannels)
        {
            var channelNumber = ReadRequiredInt(channel, "id");
            var isEnabled = ReadOptionalBool(channel, "enabled") ?? true;
            var channelName = ReadOptionalString(channel, "channelName")
                ?? ReadOptionalString(channel, "name")
                ?? string.Empty;

            yield return new CameraInfo
            {
                Id = $"{nvr.Id}-channel-{channelNumber}",
                Name = channelName,
                ChannelIndex = channelNumber,
                IsEnabled = isEnabled,
                Nvr = nvr,
                Stream = new RtspStreamInfo
                {
                    Url = BuildRtspUrl(options, channelNumber),
                    ChannelNumber = channelNumber,
                    StreamType = GetStreamType(channelNumber),
                    AuthenticationScheme = BasicAuthenticationScheme,
                    SourceName = channelName
                }
            };
        }
    }

    private static NvrInfo CreateNvrInfo(NvrConnectionOptions options)
    {
        return new NvrInfo
        {
            Id = options.Id,
            Name = options.Name,
            IpAddress = options.IpAddress,
            HttpPort = options.HttpPort,
            UseHttps = options.UseHttps,
            RtspPort = options.RtspPort
        };
    }

    private static Uri BuildIsapiUri(NvrConnectionOptions options, string path)
    {
        return new UriBuilder
        {
            Scheme = options.UseHttps ? Uri.UriSchemeHttps : Uri.UriSchemeHttp,
            Host = options.IpAddress,
            Port = options.HttpPort,
            Path = path.TrimStart('/')
        }.Uri;
    }

    private static AuthenticationHeaderValue BuildBasicAuthenticationHeader(NvrConnectionOptions options)
    {
        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{options.Username}:{options.Password}"));
        return new AuthenticationHeaderValue(BasicAuthenticationScheme, credentials);
    }

    private static string BuildRtspUrl(NvrConnectionOptions options, int channelNumber)
    {
        var username = Uri.EscapeDataString(options.Username);
        var password = Uri.EscapeDataString(options.Password);

        return $"rtsp://{username}:{password}@{options.IpAddress}:{options.RtspPort}/Streaming/Channels/{channelNumber}";
    }

    private static StreamType GetStreamType(int channelNumber)
    {
        return channelNumber % 10 == (int)StreamType.Sub
            ? StreamType.Sub
            : StreamType.Main;
    }

    private static string? ReadOptionalString(XElement parent, string name)
    {
        return parent
            .Elements()
            .FirstOrDefault(element => element.Name.LocalName == name)
            ?.Value
            .Trim();
    }

    private static int ReadRequiredInt(XElement parent, string name)
    {
        var value = ReadOptionalString(parent, name);

        if (int.TryParse(value, out var number))
        {
            return number;
        }

        throw new FormatException($"Hikvision ISAPI response is missing a valid '{name}' value.");
    }

    private static bool? ReadOptionalBool(XElement parent, string name)
    {
        var value = ReadOptionalString(parent, name);

        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (bool.TryParse(value, out var result))
        {
            return result;
        }

        return value switch
        {
            "1" => true,
            "0" => false,
            _ => null
        };
    }

    private static void Validate(NvrConnectionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.Id))
        {
            throw new ArgumentException("NVR id is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Name))
        {
            throw new ArgumentException("NVR name is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.IpAddress))
        {
            throw new ArgumentException("NVR IP address is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Username))
        {
            throw new ArgumentException("NVR username is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Password))
        {
            throw new ArgumentException("NVR password is required.", nameof(options));
        }

        if (options.HttpPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "HTTP port must be between 1 and 65535.");
        }

        if (options.RtspPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "RTSP port must be between 1 and 65535.");
        }
    }

    private static void ValidateNvrCollection(IReadOnlyCollection<NvrConnectionOptions> nvrs)
    {
        foreach (var nvr in nvrs)
        {
            Validate(nvr);
        }

        if (nvrs.Count > MaxSupportedNvrInstances)
        {
            throw new ArgumentOutOfRangeException(
                nameof(nvrs),
                $"Only {MaxSupportedNvrInstances} NVR instances are supported.");
        }

        var duplicateId = nvrs
            .Where(nvr => !string.IsNullOrWhiteSpace(nvr.Id))
            .GroupBy(nvr => nvr.Id, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicateId is not null)
        {
            throw new ArgumentException($"Duplicate NVR id '{duplicateId.Key}' is not allowed.", nameof(nvrs));
        }
    }
}
