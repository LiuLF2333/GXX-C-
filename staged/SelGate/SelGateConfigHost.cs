using System;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Composition root for SelGate's persistent INI and IP block lists.</summary>
/// <remarks>
/// Delphi creates one config object and one filter, loads both lists during form
/// creation, and repeats that pair on configuration reload. This adapter keeps
/// that ordering explicit and gives hosts a single disposable owner.
/// </remarks>
public sealed class SelGateConfigHost : IDisposable
{
    private readonly ISelGateIniFile _ini;
    private bool _disposed;

    public SelGateConfigHost(ISelGateIniFile ini,
        IIpAddrFilterStorage? storage = null,
        string blockIpFile = IpAddrFilter.DefaultBlockIpFile,
        string blockIpAreaFile = IpAddrFilter.DefaultBlockIpAreaFile)
    {
        _ini = ini ?? throw new ArgumentNullException(nameof(ini));
        Config = new TConfigMgr(ini);
        Filter = new IpAddrFilter(Config, storage, blockIpFile: blockIpFile, blockIpAreaFile: blockIpAreaFile);
    }

    public TConfigMgr Config { get; }
    public IpAddrFilter Filter { get; }

    /// <summary>Loads INI values first, then both block-list files.</summary>
    public void Load()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Config.LoadConfig();
        Filter.LoadBlockIpList();
        Filter.LoadBlockIpAreaList();
    }

    /// <summary>Persists both block lists and the selected INI section.</summary>
    public void Save(int configType = 0)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Config.SaveConfig(configType);
        Filter.SaveBlockIpList();
        Filter.SaveBlockIpAreaList();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        // TConfigMgr owns and disposes the injected INI together with its lock.
        Config.Dispose();
        GC.SuppressFinalize(this);
    }
}
