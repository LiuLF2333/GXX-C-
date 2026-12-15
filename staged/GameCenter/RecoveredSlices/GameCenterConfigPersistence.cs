namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Write-only half of the INI seam used by the Delphi GMain.SaveConfig routine.</summary>
public interface IGShareIniWriter
{
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void WriteBool(string section, string key, bool value);
}

/// <summary>
/// Persists the configuration fields owned by <see cref="GameCenterConfig"/>.
/// The key names and omission of transient RunGate GetStart flags intentionally follow
/// GMain.SaveConfig: GetStart is reconstructed from RunGate.Count when loading.
/// </summary>
public static class GameCenterConfigPersistence
{
    public static void SaveCore(GameCenterConfig config, IGShareIniWriter ini)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(ini);

        ini.WriteInteger("GameConf", "dwStopTimeOut", config.StopTimeout);
        ini.WriteString("GameConf", "GameDirectory", config.GameDirectory);
        ini.WriteBool("GameConf", "UseSqliteDB", config.UseSqliteDb);
        ini.WriteString("GameConf", "HeroDBName", config.HeroDbName);
        ini.WriteString("GameConf", "SqliteDBName", config.SqliteDbName);

        ini.WriteInteger("DataSaveDB", "DataSaveDBType", config.DataSaveDbType);
        ini.WriteString("DataSaveDB", "DataSaveDBServer", config.DataSaveDbServer);
        // Delphi stores this as a Word; preserve the 16-bit wrap on write as well as read.
        ini.WriteInteger("DataSaveDB", "DataSaveDBPort", unchecked((ushort)config.DataSaveDbPort));
        ini.WriteString("DataSaveDB", "DataSaveDBUser", config.DataSaveDbUser);
        ini.WriteString("DataSaveDB", "DataSaveDBPassword", config.DataSaveDbPassword);
        ini.WriteString("DataSaveDB", "DataSaveDataBase", config.DataSaveDatabase);

        ini.WriteString("GameConf", "GameName", config.GameName);
        ini.WriteString("GameConf", "ExtIPaddr", config.ExternalIpAddress);
        ini.WriteString("GameConf", "ExtNetComIPaddr", config.ExternalNetComIpAddress);
        ini.WriteInteger("GameConf", "AutoStartDelayTime", config.AutoStartDelayTime);
        ini.WriteBool("GameConf", "GetAutoStartServer", config.AutoStartServer);
        ini.WriteBool("GameConf", "DynamicIPMode", config.DynamicIpMode);
        // Keep the Delphi ButtonSaveClick write order.  TIniFile normally
        // preserves section order, so this matters to hosts that compare or
        // diff the generated Config.ini rather than treating it as a map.
        ini.WriteBool("GameConf", "DoubleLineMode", config.DoubleLineMode);

        ini.WriteInteger("DBServer", "MainFormX", config.DbServerMainFormX);
        ini.WriteInteger("DBServer", "MainFormY", config.DbServerMainFormY);
        ini.WriteInteger("DBServer", "GatePort", config.DbServerGatePort);
        ini.WriteInteger("DBServer", "ServerPort", config.DbServerPort);
        ini.WriteBool("DBServer", "DisableAutoGame", config.DbServerDisableAutoGame);
        ini.WriteBool("DBServer", "GetStart", config.DbServerGetStart);
        ini.WriteBool("DBServer", "GetMinimize", config.DbServerGetMinimize);

        ini.WriteInteger("M2Server", "MainFormX", config.M2ServerMainFormX);
        ini.WriteInteger("M2Server", "MainFormY", config.M2ServerMainFormY);
        ini.WriteInteger("M2Server", "TestLevel", config.M2ServerTestLevel);
        ini.WriteInteger("M2Server", "TestGold", config.M2ServerTestGold);
        ini.WriteInteger("M2Server", "GatePort", config.M2ServerGatePort);
        ini.WriteInteger("M2Server", "MsgSrvPort", config.M2ServerMessagePort);
        ini.WriteBool("M2Server", "GetStart", config.M2ServerGetStart);
        ini.WriteBool("M2Server", "GetMinimize", config.M2ServerGetMinimize);

        ini.WriteInteger("RunGate", "Count", config.RunGateCount);
        ini.WriteBool("RunGate", "GetMinimize", config.RunGateGetMinimize);
        ini.WriteBool("RunGate", "GetMultiThread", config.RunGateMultiThread);
        for (int i = 0; i < config.RunGates.Length; i++)
        {
            var gate = config.RunGates[i];
            ini.WriteInteger("RunGate", $"GatePort{i + 1}", gate.GatePort);
            ini.WriteInteger("RunGate", $"DBPort{i + 1}", gate.DbPort);
        }
        ini.WriteInteger("RunGate", "DBPort_MulThread", config.RunGateDbPortMultiThread);

        ini.WriteInteger("LoginGate", "MainFormX", config.LoginGateMainFormX);
        ini.WriteInteger("LoginGate", "MainFormY", config.LoginGateMainFormY);
        ini.WriteBool("LoginGate", "GetStart", config.LoginGateGetStart);
        ini.WriteBool("LoginGate", "GetMinimize", config.LoginGateGetMinimize);
        ini.WriteInteger("LoginGate", "GatePort", config.LoginGatePort);

        ini.WriteInteger("SelGate", "MainFormX", config.SelGateMainFormX);
        ini.WriteInteger("SelGate", "MainFormY", config.SelGateMainFormY);
        ini.WriteBool("SelGate", "GetStart", config.SelGateGetStart);
        ini.WriteBool("SelGate", "GetStart1", config.SelGateGetStart1);
        ini.WriteBool("SelGate", "GetMinimize", config.SelGateGetMinimize);
        ini.WriteInteger("SelGate", "GatePort", config.SelGatePort);
        ini.WriteInteger("SelGate", "GatePort1", config.SelGatePort1);
        ini.WriteBool("SelGate", "GetMultiThread", config.SelGateMultiThread);

        ini.WriteInteger("LoginServer", "MainFormX", config.LoginServerMainFormX);
        ini.WriteInteger("LoginServer", "MainFormY", config.LoginServerMainFormY);
        ini.WriteInteger("LoginServer", "GatePort", config.LoginServerGatePort);
        ini.WriteInteger("LoginServer", "ServerPort", config.LoginServerPort);
        ini.WriteInteger("LoginServer", "ControlPort", config.LoginServerControlPort);
        ini.WriteBool("LoginServer", "GetStart", config.LoginServerGetStart);
        ini.WriteBool("LoginServer", "GetMinimize", config.LoginServerGetMinimize);

        ini.WriteInteger("LogServer", "MainFormX", config.LogServerMainFormX);
        ini.WriteInteger("LogServer", "MainFormY", config.LogServerMainFormY);
        ini.WriteInteger("LogServer", "Port", config.LogServerPort);
        ini.WriteBool("LogServer", "GetStart", config.LogServerGetStart);
        ini.WriteBool("LogServer", "GetMinimize", config.LogServerGetMinimize);
    }
}
