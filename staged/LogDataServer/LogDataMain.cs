// First-party port of GameOfGeeM2/LogDataServer/LogDataMain.pas.
// Wire layouts and log-file field ordering follow LDShare.pas. The old VCL
// form, WM_COPYDATA integration, and Delphi global state are exposed as host
// callbacks/configuration rather than emulated with unsafe process globals.

using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LogDataServer;

public sealed class LogDataServerOptions
{
    public string BaseDirectory { get; init; } = @".\BaseDir";
    public string ServerName { get; init; } = string.Empty;
    public int UdpPort { get; init; } = 10000;
    public int ControlPort { get; init; }
    public bool EnableControlServer { get; init; }
    public IPAddress UdpBindAddress { get; init; } = IPAddress.Any;
    public IPAddress ControlBindAddress { get; init; } = IPAddress.Any;
    public string ControlPassword { get; init; } = string.Empty;
    public IReadOnlySet<IPAddress> AllowedControlAddresses { get; init; } = new HashSet<IPAddress>();
    // Delphi ANSI strings are byte strings. Supply the server's active ANSI code page
    // (for example, code page 936 for a Simplified Chinese installation).
    public Encoding AnsiEncoding { get; init; } = CreateDefaultAnsiEncoding();
    public Action<string>? Status { get; init; }
    public Action<ushort, string>? GameCenterMessage { get; init; }

    public static LogDataServerOptions LoadFromIni(string iniPath = @".\LogData.ini", string? controlIpPath = null,
        Encoding? ansiEncoding = null, Action<string>? status = null, Action<ushort, string>? gameCenterMessage = null)
    {
        var configuredAnsi = ansiEncoding ?? CreateDefaultAnsiEncoding();
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var inSetup = false;
        if (File.Exists(iniPath))
        {
            foreach (var raw in File.ReadLines(iniPath, configuredAnsi))
            {
                var line = raw.Trim();
                if (line.StartsWith('[') && line.EndsWith(']')) { inSetup = line[1..^1].Equals("Setup", StringComparison.OrdinalIgnoreCase); continue; }
                // TIniFile treats semicolon as the comment marker. A leading
                // '#' is valid data and must remain visible to the profile reader.
                if (!inSetup || line.Length == 0 || line.StartsWith(';')) continue;
                var separator = line.IndexOf('=');
                if (separator > 0) values[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }
        var ipFile = controlIpPath ?? Path.Combine(AppContext.BaseDirectory, "ControlIP.txt");
        var ips = new HashSet<IPAddress>();
        if (File.Exists(ipFile))
        {
            foreach (var line in File.ReadLines(ipFile, configuredAnsi))
                if (IPAddress.TryParse(line.Trim(), out var address)) ips.Add(address);
        }
        static string Get(Dictionary<string, string> source, string key, string fallback) => source.TryGetValue(key, out var value) ? value : fallback;
        static int GetInt(Dictionary<string, string> source, string key, int fallback) => source.TryGetValue(key, out var value) && TryDelphiInteger(value, out var number) ? number : fallback;
        return new LogDataServerOptions
        {
            BaseDirectory = Get(values, "BaseDir", @".\BaseDir"),
            ServerName = Get(values, "ServerName", Get(values, "Caption", string.Empty)),
            UdpPort = GetInt(values, "Port", 10000),
            ControlPort = GetInt(values, "ControlPort", 0),
            EnableControlServer = GetInt(values, "ControlPort", 0) > 0,
            ControlPassword = Get(values, "ControlPassword", string.Empty),
            AllowedControlAddresses = ips,
            AnsiEncoding = configuredAnsi,
            Status = status,
            GameCenterMessage = gameCenterMessage
        };
    }

    private static Encoding CreateDefaultAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            return Encoding.GetEncoding(GetACP(), EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException) { return Encoding.Latin1; }
    }

    [DllImport("kernel32.dll")]
    private static extern int GetACP();

    private static bool TryDelphiInteger(string? value, out int result)
    {
        result = 0;
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0) return false;
        var negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
        }
        if (text.StartsWith("$", StringComparison.Ordinal))
        {
            if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex)) return false;
            result = negative ? unchecked(-(int)hex) : unchecked((int)hex);
            return true;
        }
        var signed = (negative ? "-" : string.Empty) + text;
        return int.TryParse(signed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }
}

/// <summary>
/// UDP log receiver, legacy .nlf writer, and remote TCP search service.
/// Call StartAsync after setting options. The WinForms UI and WM_COPYDATA host
/// integration from the original unit are deliberately left to the application shell.
/// </summary>
public sealed class LogDataServerRuntime : IAsyncDisposable
{
    private const uint HeaderIdent = 0x422C9CD1;
    private const uint CmdHeartbeat = 1000;
    private const uint CmdCheckPassword = 1001;
    private const uint CmdSearchLog = 1002;
    private const uint MsgHeartbeat = 1000;
    private const uint MsgPasswordOk = 1001;
    private const uint MsgPasswordFail = 1002;
    private const uint MsgSearchStart = 1003;
    private const uint MsgSearchLog = 1004;
    private const uint MsgSearchEnd = 1005;
    private const int MaxSessions = 30;
    private const int SearchBatchSize = 200;
    private const int SearchPayloadSize = 456;
    private const int ResultRecordSize = 305;

    private readonly LogDataServerOptions _options;
    private readonly object _fileLock = new();
    private readonly object _sessionLock = new();
    private readonly HashSet<ControlSession> _sessions = new();
    private readonly Channel<byte[]> _logQueue = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly CancellationTokenSource _shutdown = new();
    private UdpClient? _udp;
    private TcpListener? _tcp;
    private Task? _udpTask;
    private Task? _writerTask;
    private string? _activeLogPath;
    private FileStream? _activeLogStream;
    private int _started;
    private int _stopped;

    public LogDataServerRuntime(LogDataServerOptions? options = null)
    {
        _options = options ?? new LogDataServerOptions();
        if (_options.AnsiEncoding is null) throw new ArgumentNullException(nameof(options), "AnsiEncoding is required.");
    }

    public bool IsRunning => Volatile.Read(ref _started) == 1 && Volatile.Read(ref _stopped) == 0;
    public IPEndPoint? UdpLocalEndPoint => _udp?.Client.LocalEndPoint as IPEndPoint;
    public IPEndPoint? ControlLocalEndPoint => _tcp?.LocalEndpoint as IPEndPoint;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Volatile.Read(ref _stopped) != 0 || Interlocked.CompareExchange(ref _started, -1, 0) != 0)
            throw new InvalidOperationException("The log server instance can only be started once.");
        UdpClient? udp = null;
        TcpListener? tcp = null;
        try
        {
            Directory.CreateDirectory(_options.BaseDirectory);
            udp = new UdpClient(new IPEndPoint(_options.UdpBindAddress, _options.UdpPort));
            if (_options.EnableControlServer || _options.ControlPort > 0)
            {
                tcp = new TcpListener(_options.ControlBindAddress, _options.ControlPort);
                tcp.Start();
            }
            cancellationToken.ThrowIfCancellationRequested();
            _udp = udp;
            _tcp = tcp;
            udp = null;
            tcp = null;
            _writerTask = WriteLogQueueAsync();
            _udpTask = ReceiveUdpAsync(_shutdown.Token);
            if (_tcp is not null)
            {
                _ = AcceptControlClientsAsync(_shutdown.Token);
                _ = MonitorSessionsAsync(_shutdown.Token);
            }
            Volatile.Write(ref _started, 1);
            _options.Status?.Invoke($"日志服务器 UDP {UdpLocalEndPoint} 已启动");
            _options.GameCenterMessage?.Invoke(2, "日志服务器启动完成...");
            if (_tcp is not null)
                _options.Status?.Invoke($"远程查询端口[{ControlLocalEndPoint}]启动完成...");
            await Task.CompletedTask;
        }
        catch
        {
            _shutdown.Cancel();
            udp?.Dispose();
            tcp?.Stop();
            _udp?.Dispose();
            _tcp?.Stop();
            _logQueue.Writer.TryComplete();
            if (_udpTask is not null)
            {
                try { await _udpTask.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
            }
            if (_writerTask is not null) await _writerTask.ConfigureAwait(false);
            lock (_fileLock)
            {
                _activeLogStream?.Dispose();
                _activeLogStream = null;
            }
            _udp = null;
            _tcp = null;
            Volatile.Write(ref _started, 0);
            Volatile.Write(ref _stopped, 1);
            throw;
        }
    }

    public async Task StopAsync()
    {
        if (Volatile.Read(ref _started) != 1 || Interlocked.Exchange(ref _stopped, 1) != 0) return;
        _shutdown.Cancel();
        _udp?.Dispose();
        _tcp?.Stop();
        lock (_sessionLock)
        {
            foreach (var session in _sessions.ToArray()) session.Close();
        }
        try
        {
            if (_udpTask is not null) await _udpTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        _logQueue.Writer.TryComplete();
        if (_writerTask is not null) await _writerTask.ConfigureAwait(false);
        lock (_fileLock)
        {
            _activeLogStream?.Dispose();
            _activeLogStream = null;
        }
        _options.Status?.Invoke("日志服务器已停止");
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _shutdown.Dispose();
    }

    private async Task ReceiveUdpAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var result = await _udp!.ReceiveAsync(cancellationToken).ConfigureAwait(false);
                // Once ReceiveAsync has returned, preserve the accepted datagram even
                // when shutdown begins before the channel write is scheduled.
                if (!_logQueue.Writer.TryWrite(result.Buffer))
                    _options.Status?.Invoke("日志服务器停止时丢弃了已接收的数据报");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException ex) when (cancellationToken.IsCancellationRequested) { _options.Status?.Invoke(ex.Message); break; }
            catch (Exception ex) { _options.Status?.Invoke("UDP 接收失败: " + ex.Message); }
        }
    }

    private async Task WriteLogQueueAsync()
    {
        await foreach (var datagram in _logQueue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try { AppendDatagram(datagram); }
            catch (Exception ex) { _options.Status?.Invoke("日志写入失败: " + ex.Message); }
        }
    }

    private void AppendDatagram(byte[] datagram)
    {
        var fields = _options.AnsiEncoding.GetString(datagram).Split('\t');
        if (fields.Length < 15 || !TryInt(fields[3], out var action) || action == 0) return;
        var now = DateTime.Now;
        var directory = Path.Combine(_options.BaseDirectory, $"{now:yyyy}-{now:MM}-{now:dd}");
        Directory.CreateDirectory(directory);
        var minuteBucket = (now.Minute / 10) * 2;
        var path = Path.Combine(directory, $"Log-{now:HH}h{minuteBucket:D2}m.nlf");
        lock (_fileLock)
        {
            if (!string.Equals(path, _activeLogPath, StringComparison.OrdinalIgnoreCase) || _activeLogStream is null)
            {
                _activeLogStream?.Dispose();
                _activeLogStream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, FileOptions.SequentialScan);
                _activeLogPath = path;
            }
            using var record = new MemoryStream(512);
            using var writer = new BinaryWriter(record, _options.AnsiEncoding, leaveOpen: true);
            writer.Write(ParseOr(fields[1], 0));
            writer.Write(ParseOr(fields[2], 0));
            writer.Write(unchecked((uint)action));
            WriteVariableString(writer, fields[4], 200);
            writer.Write(ParseOr(fields[5], -1));
            writer.Write(ParseOr(fields[6], -1));
            WriteVariableString(writer, fields[7], 200);
            writer.Write((byte)ClampActor(ParseOr(fields[8], 0)));
            WriteVariableString(writer, fields[9], 200);
            writer.Write(ParseOr(fields[10], -1));
            WriteVariableString(writer, fields[11], 200);
            writer.Write(ParseOr(fields[12], -1));
            writer.Write(ParseOr(fields[13], -1));
            WriteVariableString(writer, fields[14], 200);
            writer.Write(now.ToOADate());
            writer.Flush();
            _activeLogStream.Write(record.GetBuffer(), 0, checked((int)record.Length));
            _activeLogStream.Flush();
        }
    }

    private async Task AcceptControlClientsAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _tcp!.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception ex) { _options.Status?.Invoke("远程查询连接失败: " + ex.Message); continue; }

            var address = ((IPEndPoint?)client.Client.RemoteEndPoint)?.Address;
            if (_options.AllowedControlAddresses.Count > 0 && (address is null || !_options.AllowedControlAddresses.Contains(address)))
            {
                _options.Status?.Invoke("远程控制过滤连接: " + address);
                client.Dispose();
                continue;
            }
            ControlSession session;
            lock (_sessionLock)
            {
                if (_sessions.Count >= MaxSessions)
                {
                    _options.Status?.Invoke("远程控制数量已满: " + address);
                    client.Dispose();
                    continue;
                }
                session = new ControlSession(client);
                _sessions.Add(session);
            }
            _options.Status?.Invoke("远程控制开始连接: " + address);
            _ = RunSessionAsync(session, cancellationToken);
        }
    }

    private async Task RunSessionAsync(ControlSession session, CancellationToken serverToken)
    {
        var stream = session.Client.GetStream();
        var receive = new byte[8192];
        try
        {
            while (!serverToken.IsCancellationRequested && session.Client.Connected)
            {
                var count = await stream.ReadAsync(receive, serverToken).ConfigureAwait(false);
                if (count == 0) break;
                session.LastReceiveUtc = DateTime.UtcNow;
                session.Buffer.Write(receive, 0, count);
                while (TryTakeMessage(session.Buffer, out var command, out var payload))
                {
                    if (command == CmdCheckPassword)
                    {
                        var received = _options.AnsiEncoding.GetString(payload);
                        // MD5Util.MD5String passes PChar (UTF-16 in Unicode Delphi)
                        // to an MD5 routine with Length(string) as a byte count.
                        // Preserve that legacy byte-count behavior for passwords.
                        var passwordBytes = Encoding.Unicode.GetBytes(_options.ControlPassword);
                        Array.Resize(ref passwordBytes, _options.ControlPassword.Length);
                        var expected = Convert.ToHexStringLower(MD5.HashData(passwordBytes));
                        session.Authenticated = string.Equals(received, expected, StringComparison.OrdinalIgnoreCase);
                        await SendFrameAsync(session, session.Authenticated ? MsgPasswordOk : MsgPasswordFail, ReadOnlyMemory<byte>.Empty, serverToken).ConfigureAwait(false);
                        if (!session.Authenticated) session.CloseAfterUtc = DateTime.UtcNow.AddSeconds(1);
                    }
                    else if (command == CmdSearchLog && session.Authenticated && payload.Length > 0)
                    {
                        if (payload.Length == SearchPayloadSize)
                        {
                            var search = ParseSearch(payload);
                            _ = Task.Run(() => QueueSearchAsync(session, search, serverToken), serverToken);
                        }
                    }
                    else if (command == CmdHeartbeat)
                    {
                        // The Delphi server accepts client heartbeats without a reply.
                    }
                }
            }
        }
        catch (OperationCanceledException) when (serverToken.IsCancellationRequested) { }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex) { _options.Status?.Invoke("远程查询线程错误: " + ex.Message); }
        finally
        {
            session.Close();
            lock (_sessionLock) _sessions.Remove(session);
            _options.Status?.Invoke("远程控制连接已断开: " + session.RemoteAddress);
        }
    }

    private async Task MonitorSessionsAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                ControlSession[] copy;
                lock (_sessionLock) copy = _sessions.ToArray();
                var now = DateTime.UtcNow;
                foreach (var session in copy)
                {
                    if (!session.Authenticated && now - session.ConnectedUtc >= TimeSpan.FromSeconds(5) ||
                        session.CloseAfterUtc is { } close && now >= close ||
                        now - session.LastReceiveUtc >= TimeSpan.FromSeconds(120))
                    {
                        session.Close();
                    }
                    else if (now - session.LastReceiveUtc >= TimeSpan.FromSeconds(60) && now - session.LastHeartbeatUtc >= TimeSpan.FromSeconds(50))
                    {
                        session.LastHeartbeatUtc = now;
                        try { await SendFrameAsync(session, MsgHeartbeat, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false); }
                        catch { session.Close(); }
                    }
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task QueueSearchAsync(ControlSession session, SearchFilter filter, CancellationToken cancellationToken)
    {
        await session.SearchLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await SearchAndSendAsync(session, filter, cancellationToken).ConfigureAwait(false); }
        finally { session.SearchLock.Release(); }
    }

    private async Task SearchAndSendAsync(ControlSession session, SearchFilter filter, CancellationToken cancellationToken)
    {
        var total = 0;
        var batch = new List<LogRecord>(SearchBatchSize);
        try
        {
            await SendFrameAsync(session, MsgSearchStart, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
            var dayCount = Math.Max((filter.EndDay - filter.StartDay).Days, 0);
            if (dayCount > 30) dayCount = 30;
            for (var i = 0; i <= dayCount && !cancellationToken.IsCancellationRequested && session.Client.Connected; i++)
            {
                var date = filter.StartDay.AddDays(i);
                var folder = Path.Combine(_options.BaseDirectory, $"{date:yyyy}-{date:MM}-{date:dd}");
                if (!Directory.Exists(folder)) continue;
                // The Delphi server enumerates *.nlf, then skips entries whose
                // first four characters are not "log-" (case-insensitive).
                // Keep that filtering here as well: deployment folders may
                // contain temporary/imported .nlf files that are not server logs.
                foreach (var path in Directory.EnumerateFiles(folder, "*.nlf")
                    .Where(path => Path.GetFileName(path).StartsWith("log-", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!session.Client.Connected) return;
                    try
                    {
                        foreach (var row in ReadLogRecords(path))
                        {
                            if (!Matches(filter, row)) continue;
                            row.Index = total++;
                            batch.Add(row);
                            if (batch.Count == SearchBatchSize)
                            {
                                await SendRecordBatchAsync(session, batch, cancellationToken).ConfigureAwait(false);
                                batch.Clear();
                                await Task.Delay(300, cancellationToken).ConfigureAwait(false);
                            }
                        }
                    }
                    catch (Exception ex) { _options.Status?.Invoke("读取日志失败: " + ex.Message); }
                }
            }
            if (batch.Count > 0) await SendRecordBatchAsync(session, batch, cancellationToken).ConfigureAwait(false);
            await SendFrameAsync(session, MsgSearchEnd, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
            if (batch.Count > 0) await Task.Delay(300, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (IOException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex) { _options.Status?.Invoke("日志搜索失败: " + ex.Message); }
    }

    private async Task SendRecordBatchAsync(ControlSession session, List<LogRecord> rows, CancellationToken cancellationToken)
    {
        var payload = new byte[rows.Count * ResultRecordSize];
        for (var i = 0; i < rows.Count; i++) WriteControlRecord(payload.AsSpan(i * ResultRecordSize, ResultRecordSize), rows[i]);
        await SendFrameAsync(session, MsgSearchLog, payload, cancellationToken).ConfigureAwait(false);
    }

    private IEnumerable<LogRecord> ReadLogRecords(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new BinaryReader(stream, _options.AnsiEncoding, leaveOpen: true);
        while (stream.Position < stream.Length)
        {
            LogRecord row;
            try
            {
                var server = reader.ReadInt32();
                var serverIndex = reader.ReadInt32();
                var action = reader.ReadUInt32();
                var map = ReadVariableString(reader);
                var x = reader.ReadInt32();
                var y = reader.ReadInt32();
                var actorName = ReadVariableString(reader);
                var actorType = ClampActor(reader.ReadByte());
                var itemName = ReadVariableString(reader);
                var itemIndex = reader.ReadInt32();
                var actionObject = ReadVariableString(reader);
                var data1 = reader.ReadInt32();
                var data2 = reader.ReadInt32();
                var description = ReadVariableString(reader);
                var timestamp = DateTime.FromOADate(reader.ReadDouble());
                row = new LogRecord(server, serverIndex, action, map, x, y, actorName, actorType, itemName, itemIndex, actionObject, data1, data2, description, timestamp);
            }
            catch (EndOfStreamException) { yield break; }
            catch (ArgumentException) { yield break; }
            yield return row;
        }
    }

    private static bool Matches(SearchFilter filter, LogRecord row)
    {
        var low = (byte)(row.Action & 0xff);
        var high = (byte)((row.Action >> 8) & 0xff);
        if (!filter.Actions[low] && !filter.Actions[high]) return false;
        var where = filter.Where;
        if (where <= 0) return true;
        if ((where & 1) != 0 && !row.ObjectName.Contains(filter.ObjectName, StringComparison.CurrentCultureIgnoreCase)) return false;
        if ((where & 2) != 0 && row.ActorType != filter.ActorType) return false;
        if ((where & 4) != 0 && !row.ActionObjectName.Contains(filter.ActionObjectName, StringComparison.CurrentCultureIgnoreCase)) return false;
        if ((where & 8) != 0 && !row.ItemName.Contains(filter.ItemName, StringComparison.CurrentCultureIgnoreCase)) return false;
        if ((where & 16) != 0 && row.ItemIndex != filter.ItemId) return false;
        return true;
    }

    private SearchFilter ParseSearch(ReadOnlySpan<byte> bytes)
    {
        var offset = 0;
        var start = ReadInt32(bytes, ref offset);
        var end = ReadInt32(bytes, ref offset);
        var actions = new bool[256];
        for (var i = 0; i < actions.Length; i++) actions[i] = bytes[offset++] != 0;
        var where = ReadInt32(bytes, ref offset);
        var objectName = ReadShortString(bytes, ref offset, 59);
        var actionObjectName = ReadShortString(bytes, ref offset, 59);
        var actorType = ReadInt32(bytes, ref offset);
        var itemName = ReadShortString(bytes, ref offset, 59);
        var itemId = ReadInt32(bytes, ref offset);
        // Delphi uses integer serial day values here (implicit conversion to TDate).
        return new SearchFilter(DateTime.FromOADate(start), DateTime.FromOADate(end), actions, where, objectName, actionObjectName, actorType, itemName, itemId);
    }

    private void WriteControlRecord(Span<byte> output, LogRecord row)
    {
        var offset = 0;
        WriteInt32(output, ref offset, row.Index);
        WriteInt32(output, ref offset, row.ServerNumber);
        WriteInt32(output, ref offset, row.ServerIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(output[offset..], row.Action); offset += 4;
        WriteFixedShortString(output, ref offset, row.MapName, 39);
        WriteInt32(output, ref offset, row.X);
        WriteInt32(output, ref offset, row.Y);
        WriteFixedShortString(output, ref offset, row.ObjectName, 39);
        output[offset++] = (byte)ClampActor(row.ActorType);
        WriteFixedShortString(output, ref offset, row.ItemName, 39);
        WriteInt32(output, ref offset, row.ItemIndex);
        WriteFixedShortString(output, ref offset, row.ActionObjectName, 39);
        WriteInt32(output, ref offset, row.Data1);
        WriteInt32(output, ref offset, row.Data2);
        WriteFixedShortString(output, ref offset, row.Description, 99);
        BinaryPrimitives.WriteInt64LittleEndian(output[offset..], BitConverter.DoubleToInt64Bits(row.Timestamp.ToOADate()));
    }

    private async Task SendFrameAsync(ControlSession session, uint command, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        var frame = new byte[12 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(0, 4), HeaderIdent);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(4, 4), command);
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(8, 4), checked((uint)payload.Length));
        payload.CopyTo(frame.AsMemory(12));
        await session.SendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await session.Client.GetStream().WriteAsync(frame, cancellationToken).ConfigureAwait(false); }
        finally { session.SendLock.Release(); }
    }

    private static bool TryTakeMessage(MemoryStream buffer, out uint command, out byte[] payload)
    {
        command = 0;
        payload = Array.Empty<byte>();
        var data = buffer.GetBuffer();
        var count = checked((int)buffer.Length);
        if (count < 12) return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0, 4)) != HeaderIdent)
        {
            buffer.SetLength(0);
            buffer.Position = 0;
            return false;
        }
        command = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4, 4));
        var length = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8, 4));
        if (length > 8 * 1024 * 1024) { buffer.SetLength(0); buffer.Position = 0; return false; }
        if (count < 12L + length) return false;
        payload = data.AsSpan(12, checked((int)length)).ToArray();
        var remaining = count - 12 - (int)length;
        if (remaining > 0) Buffer.BlockCopy(data, 12 + (int)length, data, 0, remaining);
        buffer.SetLength(remaining);
        buffer.Position = remaining;
        return true;
    }

    private void WriteVariableString(BinaryWriter writer, string text, int maximumCharacters)
    {
        var bytes = _options.AnsiEncoding.GetBytes(text);
        if (bytes.Length > maximumCharacters) Array.Resize(ref bytes, maximumCharacters);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    private string ReadVariableString(BinaryReader reader)
    {
        var length = reader.ReadInt32();
        if (length <= 0) return string.Empty;
        if (length > 1024 * 1024) throw new InvalidDataException($"Invalid string length in .nlf record: {length}.");
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length) throw new EndOfStreamException();
        return _options.AnsiEncoding.GetString(bytes);
    }

    private void WriteFixedShortString(Span<byte> bytes, ref int offset, string value, int maxLength)
    {
        var raw = _options.AnsiEncoding.GetBytes(value);
        var length = Math.Min(raw.Length, maxLength);
        bytes[offset++] = (byte)length;
        raw.AsSpan(0, length).CopyTo(bytes[offset..]);
        offset += maxLength;
    }

    private string ReadShortString(ReadOnlySpan<byte> source, ref int offset, int maxLength)
    {
        var length = Math.Min(source[offset++], maxLength);
        var value = _options.AnsiEncoding.GetString(source.Slice(offset, length));
        offset += maxLength;
        return value;
    }

    private static int ReadInt32(ReadOnlySpan<byte> source, ref int offset)
    {
        var value = BinaryPrimitives.ReadInt32LittleEndian(source[offset..]);
        offset += 4;
        return value;
    }

    private static void WriteInt32(Span<byte> target, ref int offset, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(target[offset..], value);
        offset += 4;
    }

    private static int ClampActor(int actor) => actor is >= 0 and <= 6 ? actor : 0;
    private static int ParseOr(string value, int fallback) => TryDelphiInteger(value, out var result) ? result : fallback;
    private static bool TryInt(string value, out int result) => TryDelphiInteger(value, out result);

    // SysUtils.StrToIntDef accepts decimal and a leading '$' hexadecimal value.
    private static bool TryDelphiInteger(string? value, out int result)
    {
        result = 0;
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0) return false;
        var negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
        }
        if (text.StartsWith("$", StringComparison.Ordinal))
        {
            if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex)) return false;
            result = negative ? unchecked(-(int)hex) : unchecked((int)hex);
            return true;
        }
        var signed = (negative ? "-" : string.Empty) + text;
        return int.TryParse(signed, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    private sealed class ControlSession
    {
        public ControlSession(TcpClient client)
        {
            Client = client;
            RemoteAddress = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
            ConnectedUtc = LastReceiveUtc = DateTime.UtcNow;
        }
        public TcpClient Client { get; }
        public string RemoteAddress { get; }
        public MemoryStream Buffer { get; } = new();
        public SemaphoreSlim SendLock { get; } = new(1, 1);
        public SemaphoreSlim SearchLock { get; } = new(1, 1);
        public DateTime ConnectedUtc { get; }
        public DateTime LastReceiveUtc { get; set; }
        public DateTime LastHeartbeatUtc { get; set; } = DateTime.UtcNow;
        public DateTime? CloseAfterUtc { get; set; }
        public bool Authenticated { get; set; }
        public void Close() { try { Client.Close(); } catch { } }
    }

    private sealed record SearchFilter(DateTime StartDay, DateTime EndDay, bool[] Actions, int Where, string ObjectName, string ActionObjectName, int ActorType, string ItemName, int ItemId);
    private sealed class LogRecord(int serverNumber, int serverIndex, uint action, string mapName, int x, int y, string objectName, int actorType, string itemName, int itemIndex, string actionObjectName, int data1, int data2, string description, DateTime timestamp)
    {
        public int Index { get; set; }
        public int ServerNumber { get; } = serverNumber;
        public int ServerIndex { get; } = serverIndex;
        public uint Action { get; } = action;
        public string MapName { get; } = mapName;
        public int X { get; } = x;
        public int Y { get; } = y;
        public string ObjectName { get; } = objectName;
        public int ActorType { get; } = actorType;
        public string ItemName { get; } = itemName;
        public int ItemIndex { get; } = itemIndex;
        public string ActionObjectName { get; } = actionObjectName;
        public int Data1 { get; } = data1;
        public int Data2 { get; } = data2;
        public string Description { get; } = description;
        public DateTime Timestamp { get; } = timestamp;
    }
}
