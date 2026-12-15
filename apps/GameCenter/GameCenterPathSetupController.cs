using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

namespace GameOfGeeM2.CSharp.GameCenter.App;

public sealed class GameCenterPathSetupController
{
    private readonly GameCenterConfig _config;
    private readonly IGameCenterMainIni _gameConfig;
    private readonly string _applicationDirectory;
    private readonly Func<string, bool> _fileExists;
    private readonly Func<string, IGameCenterMainIni> _openIni;
    private readonly Func<string, string, bool> _confirm;
    private readonly Action<string, string> _showError;
    private readonly Action<string, string> _showSuccess;

    public GameCenterPathSetupController(
        GameCenterConfig config,
        IGameCenterMainIni gameConfig,
        string applicationDirectory,
        Func<string, bool> fileExists,
        Func<string, IGameCenterMainIni> openIni,
        Func<string, string, bool> confirm,
        Action<string, string> showError,
        Action<string, string> showSuccess)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _gameConfig = gameConfig ?? throw new ArgumentNullException(nameof(gameConfig));
        ArgumentException.ThrowIfNullOrEmpty(applicationDirectory);
        _applicationDirectory = Path.EndsInDirectorySeparator(applicationDirectory)
            ? applicationDirectory
            : applicationDirectory + Path.DirectorySeparatorChar;
        _fileExists = fileExists ?? throw new ArgumentNullException(nameof(fileExists));
        _openIni = openIni ?? throw new ArgumentNullException(nameof(openIni));
        _confirm = confirm ?? throw new ArgumentNullException(nameof(confirm));
        _showError = showError ?? throw new ArgumentNullException(nameof(showError));
        _showSuccess = showSuccess ?? throw new ArgumentNullException(nameof(showSuccess));
    }

    public bool Execute()
    {
        string confirmation = "是否要将服务器目录设置为 " + _applicationDirectory + " ?";
        if (!_confirm(confirmation, "确认信息")) return false;

        try
        {
            GameCenterPathSetupPolicy.Apply(
                _config,
                _gameConfig,
                _config.GameDirectory,
                _applicationDirectory,
                _fileExists,
                _openIni);
        }
        catch (Exception exception)
        {
            _showError(exception.GetBaseException().Message, "路径设置失败");
            return false;
        }

        string success = "已成功将服务器目录设置为 " + _applicationDirectory +
            Environment.NewLine + Environment.NewLine + "请重新启动引擎控制台生效";
        _showSuccess(success, "成功");
        return true;
    }
}
