
using System.Globalization;
using System.Text;

namespace CTraderFIX.Core.Protocol;

public sealed class FixMessage
{
    private const char Soh = '\x01';

    public Dictionary<int, List<string>> Fields { get; } = new();

    public string? Get(int tag)
        => Fields.TryGetValue(tag, out var values)
            ? values.LastOrDefault()
            : null;

    public static FixMessage Parse(string raw)
    {
        var message = new FixMessage();

        foreach (var field in raw.Split(Soh, StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = field.IndexOf('=');
            if (separator <= 0)
                continue;

            if (!int.TryParse(field[..separator], out var tag))
                continue;

            var value = field[(separator + 1)..];

            if (!message.Fields.TryGetValue(tag, out var values))
            {
                values = new List<string>();
                message.Fields[tag] = values;
            }

            values.Add(value);
        }

        return message;
    }

    public static string Build(
        string messageType,
        string senderCompId,
        string targetCompId,
        string targetSubId,
        string senderSubId,
        int sequenceNumber,
        IEnumerable<KeyValuePair<int, string>> bodyFields)
    {
        var body = new StringBuilder();

        void Add(int tag, string value) =>
            body.Append(tag)
                .Append('=')
                .Append(value)
                .Append(Soh);

        Add(35, messageType);
        Add(49, senderCompId);
        Add(56, targetCompId);
        Add(57, targetSubId);

        if (!string.IsNullOrWhiteSpace(senderSubId))
            Add(50, senderSubId);

        Add(34, sequenceNumber.ToString(CultureInfo.InvariantCulture));
        Add(52, DateTime.UtcNow.ToString(
            "yyyyMMdd-HH:mm:ss.fff",
            CultureInfo.InvariantCulture));

        foreach (var field in bodyFields)
            Add(field.Key, field.Value);

        var bodyText = body.ToString();

        var header = $"8=FIX.4.4{Soh}9={Encoding.ASCII.GetByteCount(bodyText)}{Soh}";
        var withoutChecksum = header + bodyText;

        var checksum = Encoding.ASCII
            .GetBytes(withoutChecksum)
            .Sum(b => b) % 256;

        return withoutChecksum +
               $"10={checksum:000}{Soh}";
    }
}
