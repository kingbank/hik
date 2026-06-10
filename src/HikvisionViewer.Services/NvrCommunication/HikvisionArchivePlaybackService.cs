using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Xml.Linq;
using HikvisionViewer.Models.Archive;
using HikvisionViewer.Models.Cameras;
using HikvisionViewer.Models.Nvrs;

namespace HikvisionViewer.Services.NvrCommunication;

public sealed class HikvisionArchivePlaybackService : IArchivePlaybackService
{
    private const string BasicAuthenticationScheme = "Basic";
    private const string ContentMgmtSearchPath = "/ISAPI/ContentMgmt/search";
    private const string XmlMediaType = "application/xml";

    private readonly HttpClient _httpClient;

    public HikvisionArchivePlaybackService()
        : this(new HttpClient())
    {
    }

    public HikvisionArchivePlaybackService(HttpClient httpClient)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    }

    public async Task<IReadOnlyList<RecordingSegment>> SearchRecordingsAsync(
        RecordingSearchOptions options,
        CancellationToken cancellationToken = default)
    {
        Validate(options);

        var requestXml = BuildSearchRequestXml(options);

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildIsapiUri(options.Nvr, ContentMgmtSearchPath));
        request.Headers.Authorization = BuildBasicAuthenticationHeader(options.Nvr);
        request.Content = new StringContent(requestXml, Encoding.UTF8, XmlMediaType);

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var responseXml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Hikvision NVR '{options.Nvr.Name}' returned HTTP {(int)response.StatusCode} while searching recordings.");
        }

        return ParseRecordingSegments(responseXml, options).ToArray();
    }

    private static string BuildSearchRequestXml(RecordingSearchOptions options)
    {
        var searchId = Guid.NewGuid().ToString("D");
        var trackId = options.Camera.Stream.ChannelNumber.ToString(CultureInfo.InvariantCulture);

        var document = new XDocument(
            new XElement("CMSearchDescription",
                new XElement("searchID", searchId),
                new XElement("trackList",
                    new XElement("trackID", trackId)),
                new XElement("timeSpanList",
                    new XElement("timeSpan",
                        new XElement("startTime", FormatIsapiTime(options.StartTime)),
                        new XElement("endTime", FormatIsapiTime(options.EndTime)))),
                new XElement("maxResults", options.MaxResults),
                new XElement("searchResultPosition", 0)));

        return document.ToString(SaveOptions.DisableFormatting);
    }

    private static IEnumerable<RecordingSegment> ParseRecordingSegments(
        string responseXml,
        RecordingSearchOptions options)
    {
        var document = XDocument.Parse(responseXml);
        var matches = document
            .Descendants()
            .Where(element => element.Name.LocalName == "searchMatchItem");

        foreach (var match in matches)
        {
            var startTime = ReadRequiredDateTime(match, "startTime");
            var endTime = ReadRequiredDateTime(match, "endTime");
            var playbackUri = ReadOptionalString(match, "playbackURI");

            if (string.IsNullOrWhiteSpace(playbackUri))
            {
                continue;
            }

            yield return new RecordingSegment
            {
                Id = $"{options.Camera.Id}-archive-{startTime:yyyyMMddHHmmss}-{endTime:yyyyMMddHHmmss}",
                Nvr = options.Camera.Nvr,
                Camera = options.Camera,
                StartTime = startTime,
                EndTime = endTime,
                PlaybackUri = playbackUri,
                SourceId = ReadOptionalString(match, "sourceID"),
                MetadataDescriptor = ReadOptionalString(match, "metadataDescriptor")
            };
        }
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

    private static string FormatIsapiTime(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }

    private static string? ReadOptionalString(XElement parent, string name)
    {
        return parent
            .Descendants()
            .FirstOrDefault(element => element.Name.LocalName == name)
            ?.Value
            .Trim();
    }

    private static DateTimeOffset ReadRequiredDateTime(XElement parent, string name)
    {
        var value = ReadOptionalString(parent, name);

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var result))
        {
            return result;
        }

        throw new FormatException($"Hikvision ISAPI response is missing a valid '{name}' value.");
    }

    private static void Validate(RecordingSearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Nvr);
        ArgumentNullException.ThrowIfNull(options.Camera);

        if (options.EndTime <= options.StartTime)
        {
            throw new ArgumentException("Recording search end time must be later than start time.", nameof(options));
        }

        if (options.MaxResults < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Max results must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(options.Nvr.IpAddress))
        {
            throw new ArgumentException("NVR IP address is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Nvr.Username))
        {
            throw new ArgumentException("NVR username is required.", nameof(options));
        }

        if (string.IsNullOrWhiteSpace(options.Nvr.Password))
        {
            throw new ArgumentException("NVR password is required.", nameof(options));
        }

        if (options.Nvr.HttpPort is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "HTTP port must be between 1 and 65535.");
        }

        if (options.Camera.Stream.ChannelNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Camera stream channel number must be greater than zero.");
        }
    }
}
