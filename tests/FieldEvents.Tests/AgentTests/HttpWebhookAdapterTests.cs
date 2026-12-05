using System.Globalization;
using System.Text;
using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Sources;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEvents.Tests.AgentTests;

public class HttpWebhookAdapterTests
{
    private const string Secret = "test-secret";
    private const string Body = """{"externalId":"A-1001","title":"Pump failure","priority":"high","occurredAt":"2026-12-05T10:15:00+02:00"}""";

    private static readonly SourceDefinition Source = new()
    {
        SourceId = "sensor-01", AdapterType = HttpWebhookAdapter.Type, SecretRef = "any", Active = true
    };

    private readonly ManualTime _time = new();

    private HttpWebhookAdapter Adapter(string? secret = Secret) =>
        new(new FakeSecrets(secret), _time, NullLogger<HttpWebhookAdapter>.Instance);

    [Fact]
    public void Signature_matches_the_openssl_result()
    {
        // printf '%s' '1700000000.{"title":"x"}' | openssl dgst -sha256 -hmac 'test-secret'
        var signature = HttpWebhookAdapter.ComputeSignature(Secret, "1700000000", """{"title":"x"}"""u8);

        Assert.Equal("1cfbd3f00359fd280e95561e55efc83a2d0f682dba4479c910b871298497c77b",
            Convert.ToHexStringLower(signature));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-300)]
    [InlineData(300)]
    public async Task A_correct_signature_inside_the_window_is_accepted(int skewSeconds)
    {
        Assert.True(await Authenticate(Signed(Body, skewSeconds: skewSeconds)));
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    public async Task A_timestamp_outside_the_window_is_rejected(int skewSeconds)
    {
        Assert.False(await Authenticate(Signed(Body, skewSeconds: skewSeconds)));
    }

    [Fact]
    public async Task A_signature_with_another_secret_is_rejected()
    {
        Assert.False(await Authenticate(Signed(Body, signingSecret: "other-secret")));
    }

    [Fact]
    public async Task A_changed_body_is_rejected()
    {
        var signed = Signed(Body);
        var tampered = signed with { Body = Encoding.UTF8.GetBytes(Body.Replace("Pump", "Door")) };

        Assert.False(await Authenticate(tampered));
    }

    [Theory]
    [InlineData(HttpWebhookAdapter.TimestampHeader, null)]
    [InlineData(HttpWebhookAdapter.TimestampHeader, "yesterday")]
    [InlineData(HttpWebhookAdapter.SignatureHeader, null)]
    [InlineData(HttpWebhookAdapter.SignatureHeader, "not-hex")]
    public async Task A_missing_or_malformed_header_is_rejected(string header, string? value)
    {
        var signed = Signed(Body);
        var headers = new Dictionary<string, string>(signed.Metadata, StringComparer.OrdinalIgnoreCase);
        if (value is null)
        {
            headers.Remove(header);
        }
        else
        {
            headers[header] = value;
        }

        Assert.False(await Authenticate(signed with { Metadata = headers }));
    }

    [Fact]
    public async Task A_source_without_a_configured_secret_is_rejected()
    {
        Assert.False(await Adapter(secret: null).AuthenticateAsync(Source, Signed(Body), CancellationToken.None));
    }

    [Fact]
    public void An_event_is_normalized()
    {
        var incoming = Normalize(Body).Event!;

        Assert.Equal("sensor-01:A-1001", incoming.IngestionKey);
        Assert.Equal("sensor-01", incoming.SourceId);
        Assert.Equal("High", incoming.Priority);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 8, 15, 0, TimeSpan.Zero), incoming.OccurredAt);
        Assert.Equal(TimeSpan.Zero, incoming.OccurredAt.Offset);
    }

    [Fact]
    public void Without_an_external_id_the_key_is_the_hash_of_the_body()
    {
        const string body = """{"title":"x","occurredAt":"2026-12-05T08:00:00Z"}""";

        var first = Normalize(body).Event!;
        var again = Normalize(body).Event!;

        // printf '%s' '<body>' | sha256sum
        Assert.Equal("sensor-01:sha256:3635ce1729753f8f44c10ebbe21a0d5f3a7a0f8b3a306d825ac495bcff8516c2",
            first.IngestionKey);
        Assert.Equal(first.IngestionKey, again.IngestionKey);
        Assert.Equal("Normal", first.Priority);
    }

    [Fact]
    public void With_an_external_id_a_missing_time_is_the_arrival_time()
    {
        var incoming = Normalize("""{"externalId":"1","title":"x"}""").Event!;

        Assert.Equal(_time.Now, incoming.OccurredAt);
    }

    [Theory]
    [InlineData("""not json""")]
    [InlineData("""null""")]
    [InlineData("""{"externalId":"1"}""")]
    [InlineData("""{"title":"x"}""")]
    [InlineData("""{"externalId":"1","title":"x","priority":"Urgent"}""")]
    [InlineData("""{"externalId":"1","title":"x","priority":"3"}""")]
    [InlineData("""{"externalId":"1","title":"x","occurredAt":"2026-12-05T08:00:00"}""")]
    [InlineData("""{"externalId":"1","title":"x","occurredAt":"05/12/2026"}""")]
    public void An_invalid_event_is_refused_with_a_reason(string body)
    {
        var result = Normalize(body);

        Assert.Null(result.Event);
        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("title", 201)]
    [InlineData("description", 4001)]
    [InlineData("location", 401)]
    [InlineData("externalId", 250)]
    public void An_oversized_field_is_refused_at_the_edge(string field, int length)
    {
        var fields = new Dictionary<string, string> { ["externalId"] = "1", ["title"] = "x" };
        fields[field] = new string('a', length);

        Assert.Null(Normalize(System.Text.Json.JsonSerializer.Serialize(fields)).Event);
    }

    private NormalizationResult Normalize(string body) =>
        Adapter().Normalize(Source, new SourceMessage(new Dictionary<string, string>(), Encoding.UTF8.GetBytes(body)));

    private Task<bool> Authenticate(SourceMessage message) =>
        Adapter().AuthenticateAsync(Source, message, CancellationToken.None);

    private SourceMessage Signed(string body, string signingSecret = Secret, int skewSeconds = 0)
    {
        var timestamp = (_time.Now.ToUnixTimeSeconds() + skewSeconds).ToString(CultureInfo.InvariantCulture);
        var bytes = Encoding.UTF8.GetBytes(body);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [HttpWebhookAdapter.TimestampHeader] = timestamp,
            [HttpWebhookAdapter.SignatureHeader] =
                Convert.ToHexStringLower(HttpWebhookAdapter.ComputeSignature(signingSecret, timestamp, bytes))
        };
        return new SourceMessage(headers, bytes);
    }
}
