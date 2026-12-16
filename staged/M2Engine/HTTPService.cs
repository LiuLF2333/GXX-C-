using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameOfGeeM2.CSharp.M2Engine;

public static class HttpServiceCommand
{
    public const int Payment = 0;
    public const int Online = 1;
    public const int ViewPlayer = 2;
    public const int KickPlayer = 3;
}

/// <summary>A normalized request surface corresponding to Indy Params.Values.</summary>
public sealed class HttpServiceRequest
{
    private readonly Dictionary<string, string> _parameters;

    public HttpServiceRequest(IEnumerable<KeyValuePair<string, string>>? parameters = null)
    {
        _parameters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (parameters is null) return;
        foreach (var pair in parameters)
            _parameters.TryAdd(pair.Key, pair.Value);
    }

    public string this[string name] => _parameters.TryGetValue(name, out var value) ? value : string.Empty;

    /// <summary>Parses URL query values and application/x-www-form-urlencoded body values.</summary>
    public static HttpServiceRequest Parse(string? target, string? contentType = null, string? body = null)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var queryStart = (target ?? string.Empty).IndexOf('?');
        if (queryStart >= 0)
            ParseForm(target![(queryStart + 1)..].Split('#', 2)[0], values);

        if ((contentType ?? string.Empty).Split(';', 2)[0].Trim()
                .Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            ParseForm(body ?? string.Empty, values);

        return new HttpServiceRequest(values);
    }

    private static void ParseForm(string data, IDictionary<string, string> values)
    {
        foreach (var part in data.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = part.IndexOf('=');
            var key = DecodeFormComponent(equals < 0 ? part : part[..equals]);
            var value = equals < 0 ? string.Empty : DecodeFormComponent(part[(equals + 1)..]);
            if (key.Length != 0) values.TryAdd(key, value);
        }
    }

    private static string DecodeFormComponent(string value) =>
        Uri.UnescapeDataString(value.Replace('+', ' '));
}

public sealed record HttpServiceResponse(int StatusCode, string ContentType, string ContentEncoding, string ContentText)
{
    public static HttpServiceResponse Empty { get; } = new(200, string.Empty, string.Empty, string.Empty);
}

public sealed record PendingPayment(string Name, string Account, int Price, int CurrencyType, bool IsTest);

/// <summary>Only the player state and actions used by HTTPService.pas are required.</summary>
public interface IHttpServicePlayer
{
    string Account { get; }
    string CharacterName { get; }
    int Level { get; }
    int Job { get; }
    int Gold { get; }
    int GameGold { get; }
    int GamePoint { get; }
    int GameDiamond { get; }
    int GameGird { get; }
    int GameGlory { get; }
    bool IsDummy { get; }
    bool IsOffline { get; }
    void SetIntegerSlot(int index, int value);
    void GotoLabel(string label, bool immediate);
    void SendPaymentSuccess(int id, int type);
    void RequestKick();
}

/// <summary>Host-side game state, synchronization, logging and delayed payment storage.</summary>
public interface IHttpServiceHost
{
    void Log(string message);
    IHttpServicePlayer? FindByAccount(string account);
    IHttpServicePlayer? FindByName(string characterName);
    void WithPlayersReadLock(Action<IReadOnlyList<IHttpServicePlayer?>> action);
    void QueuePayment(string account, PendingPayment payment);
}

/// <summary>HTTP listener ownership is delegated to the application's chosen server.</summary>
public interface IHttpListenerAdapter
{
    void Start(string bindAddress, int port, Func<HttpServiceRequest, HttpServiceResponse> handler);
    void Stop();
}

/// <summary>
/// Behavioral port of the active routes in M2Engine/HTTPService.pas.
/// Indy hosting and M2 runtime globals are represented by explicit adapters.
/// </summary>
public sealed class HttpService : IDisposable
{
    public const int DefaultPort = 8888;
    private readonly IHttpServiceHost _host;
    private readonly IHttpListenerAdapter _listener;
    private bool _disposed;

    public HttpService(IHttpServiceHost host, IHttpListenerAdapter listener)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _listener = listener ?? throw new ArgumentNullException(nameof(listener));
        try
        {
            _listener.Start("0.0.0.0", DefaultPort, HandleRequest);
        }
        catch
        {
            _host.Log("HTTPService启动失败.");
        }
    }

    public HttpServiceResponse HandleRequest(HttpServiceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = ParseInt(request["Type"], -1);
        _host.Log("HTTPService 收到请求" + type.ToString(CultureInfo.InvariantCulture));
        if (type < 0)
        {
            _host.Log("HTTPService 收到无意义请求");
            return HttpServiceResponse.Empty;
        }

        return type switch
        {
            HttpServiceCommand.Payment => HandlePayment(request),
            HttpServiceCommand.Online => HandleOnline(request),
            HttpServiceCommand.ViewPlayer => HandleViewPlayer(request),
            HttpServiceCommand.KickPlayer => HandleKickPlayer(request),
            _ => HttpServiceResponse.Empty
        };
    }

    private HttpServiceResponse HandlePayment(HttpServiceRequest request)
    {
        var name = request["Name"];
        var account = request["Account"];
        var price = ParseInt(request["Price"], 0);
        var currencyType = ParseInt(request["Currencytype"], 0);
        var isTest = ParseInt(request["isTest"], 0);
        var id = ParseInt(request["id"], 0);
        var paymentType = ParseInt(request["type"], 0);

        var player = account.Length != 0 ? _host.FindByAccount(account) : null;
        player ??= _host.FindByName(name);
        if (player is not null)
        {
            player.SetIntegerSlot(0, price);
            player.SetIntegerSlot(1, currencyType);
            player.SetIntegerSlot(2, isTest);
            player.GotoLabel("@PayMentSuccessful", immediate: false);
            player.SendPaymentSuccess(id, paymentType);
            player.SetIntegerSlot(0, 0);
        }
        else
        {
            _host.QueuePayment(account, new PendingPayment(name, account, price, currencyType, isTest != 0));
        }
        return HttpServiceResponse.Empty;
    }

    private HttpServiceResponse HandleOnline(HttpServiceRequest request)
    {
        var account = request["account"];
        var name = request["name"];
        var job = ParseInt(request["job"], -1);
        ParseLevelRange(request["level"], out var minimumLevel, out var maximumLevel);
        if (minimumLevel > maximumLevel) maximumLevel = minimumLevel;
        var dummyMode = ParseInt(request["dummy"], 0);

        var response = new OnlineResponse();
        _host.WithPlayersReadLock(players =>
        {
            // Delphi reports the raw player-list count, even when filters remove rows.
            response.Result = players.Count;
            foreach (var player in players)
            {
                if (player is null) continue;
                if (player.IsDummy)
                {
                    if (dummyMode is not (0 or 2)) continue;
                }
                else if (dummyMode is not (0 or 1)) continue;

                if (account.Length != 0 && account != player.Account) continue;
                if (name.Length != 0 && name != player.CharacterName) continue;
                if (minimumLevel != 0 && maximumLevel != 0 &&
                    (player.Level < minimumLevel || player.Level > maximumLevel)) continue;
                if (job != -1 && job != player.Job) continue;

                response.List.Add(new OnlinePlayerResponse
                {
                    Account = player.Account,
                    Name = player.CharacterName,
                    Level = player.Level,
                    Job = player.Job,
                    Gold = player.Gold,
                    GameGold = player.GameGold,
                    GamePoint = player.GamePoint,
                    GameDiamond = player.GameDiamond,
                    GameGird = player.GameGird,
                    GameGlory = player.GameGlory,
                    State = player.IsDummy ? 2 : player.IsOffline ? 1 : 0
                });
            }
        });
        return JsonResponse(response);
    }

    private HttpServiceResponse HandleViewPlayer(HttpServiceRequest request)
    {
        // Preserve the source's second assignment to sParam1: `page` is looked up instead of `name`.
        var sourceCompatibleLookup = request["page"];
        var result = _host.FindByName(sourceCompatibleLookup) is null ? 0 : 1;
        return JsonResponse(new ResultResponse { Result = result });
    }

    private HttpServiceResponse HandleKickPlayer(HttpServiceRequest request)
    {
        var player = _host.FindByName(request["name"]);
        if (player is null) return JsonResponse(new ResultResponse { Result = 0 });
        player.RequestKick();
        return JsonResponse(new ResultResponse { Result = 1 });
    }

    /// <summary>Matches GetValidStr3's leading-separator handling and single split.</summary>
    public static void ParseLevelRange(string value, out int minimum, out int maximum)
    {
        var start = 0;
        while (start < value.Length && value[start] == '-') start++;
        if (start == value.Length)
        {
            minimum = 0;
            maximum = 0;
            return;
        }

        var separator = value.IndexOf('-', start);
        string token = separator < 0 ? value[start..] : value[start..separator];
        string remainder = separator < 0 ? string.Empty : value[(separator + 1)..];

        // The Delphi handler assigns GetValidStr3's remainder to nParam1 and
        // the first token to nParam2, then raises nParam2 to nParam1. Preserve
        // this source order because it affects online-list level filtering.
        minimum = ParseInt(remainder, 0);
        maximum = ParseInt(token, 0);
        if (minimum > maximum)
            maximum = minimum;
    }

    private static int ParseInt(string value, int fallback)
    {
        // SysUtils.StrToIntDef skips ordinary leading spaces, but rejects
        // trailing whitespace and accepts signed $/0x/x hexadecimal forms.
        int start = 0;
        while (start < value.Length && value[start] == ' ') start++;
        if (start == value.Length) return fallback;
        value = value[start..];

        var sign = 1;
        if (value[0] is '+' or '-')
        {
            if (value[0] == '-') sign = -1;
            value = value[1..];
            if (value.Length == 0) return fallback;
        }

        string? digits = value.StartsWith('$') ? value[1..] :
            value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value[2..] :
            value.StartsWith('x') || value.StartsWith('X') ? value[1..] : null;
        if (digits is not null)
        {
            if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex))
                return fallback;
            return unchecked((int)(hex * (uint)sign));
        }

        if (value.Length == 0 || value.Any(static character => character is < '0' or > '9'))
            return fallback;

        return int.TryParse((sign < 0 ? "-" : "+") + value, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out var result) ? result : fallback;
    }

    private static HttpServiceResponse JsonResponse<T>(T value) =>
        new(200, "application/json", "utf-8", JsonSerializer.Serialize(value,
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _listener.Stop();
        }
        catch
        {
            _host.Log("HTTPService销毁时异常.");
        }
    }

    private sealed class OnlineResponse
    {
        [JsonPropertyName("result")] public int Result { get; set; }
        [JsonPropertyName("list")] public List<OnlinePlayerResponse> List { get; } = [];
    }

    private sealed class OnlinePlayerResponse
    {
        [JsonPropertyName("account")] public string Account { get; init; } = string.Empty;
        [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
        [JsonPropertyName("level")] public int Level { get; init; }
        [JsonPropertyName("job")] public int Job { get; init; }
        [JsonPropertyName("gold")] public int Gold { get; init; }
        [JsonPropertyName("gamegold")] public int GameGold { get; init; }
        [JsonPropertyName("gamepoint")] public int GamePoint { get; init; }
        [JsonPropertyName("gamediamond")] public int GameDiamond { get; init; }
        [JsonPropertyName("gamegird")] public int GameGird { get; init; }
        [JsonPropertyName("gameglory")] public int GameGlory { get; init; }
        [JsonPropertyName("state")] public int State { get; init; }
    }

    private sealed class ResultResponse
    {
        [JsonPropertyName("result")] public int Result { get; init; }
    }
}
