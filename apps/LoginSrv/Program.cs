using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (args.Length == 1 && args[0] == "--check-ui")
                return CheckUi();
            LaunchOptions options = ParseArguments(args);
            using var shell = new LoginSrvMainForm(uiHost =>
            {
                if (!options.LocalTest && (options.HostAssembly is not null || options.HostType is not null))
                    return LoginSrvApplicationBootstrapLoader.Load(options.HostAssembly, options.HostType, uiHost);
                var provider = new BuiltinLoginSrvHostProvider(options.LocalRoot ?? AppContext.BaseDirectory, localTest: options.LocalTest,
                    options.SeedAccount, options.SeedPassword);
                try
                {
                    ILoginSrvMainHost host = provider.CreateHost(uiHost);
                    return new LoginSrvApplicationBootstrap(host, provider);
                }
                catch { provider.Dispose(); throw; }
            });
            Application.Run(shell);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "LoginSrv", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }
    }

    private static int CheckUi()
    {
        using var form = new LoginSrvMainForm();
        int controls = CountControls(form);
        bool shape = form.Name == "FrmMain" && form.ClientSize == new Size(457, 298) &&
            form.Controls.Find("MonitorGrid", true).OfType<DataGridView>().SingleOrDefault()?.ColumnCount == 6 &&
            form.Controls.Find("Memo1", true).OfType<TextBox>().SingleOrDefault()?.BackColor == Color.Black;
        if (!shape) throw new InvalidOperationException($"LoginSrv UI shape check failed ({controls} controls).");
        Console.WriteLine($"LoginSrv designer UI check passed: {controls} controls, 6 monitor columns.");
        return 0;
    }

    private static int CountControls(Control root) => root.Controls.Cast<Control>().Sum(child => 1 + CountControls(child));

    private static LaunchOptions ParseArguments(string[] args)
    {
        string? assembly = null;
        string? type = null;
        string? root = null;
        string? seedAccount = null;
        string? seedPassword = null;
        bool localTest = false;
        for (int index = 0; index < args.Length; index++)
        {
            if (args[index] == "--host-assembly" && index + 1 < args.Length) assembly = args[++index];
            else if (args[index] == "--host-type" && index + 1 < args.Length) type = args[++index];
            else if (args[index] == "--local-test") localTest = true;
            else if (args[index] == "--local-test-root" && index + 1 < args.Length) { localTest = true; root = args[++index]; }
            else if (args[index] == "--seed-account" && index + 1 < args.Length) seedAccount = args[++index];
            else if (args[index] == "--seed-password" && index + 1 < args.Length) seedPassword = args[++index];
            else throw new ArgumentException($"Unknown or incomplete LoginSrv argument: {args[index]}");
        }
        if ((seedAccount is null) != (seedPassword is null))
            throw new ArgumentException("--seed-account and --seed-password must be supplied together.");
        if (!localTest && (seedAccount is not null || seedPassword is not null))
            throw new ArgumentException("Local demo accounts can only be seeded with --local-test.");
        root = localTest ? Path.GetFullPath(root ?? Path.Combine(AppContext.BaseDirectory, "local-test")) : null;
        return new LaunchOptions(localTest, root, assembly, type, seedAccount, seedPassword);
    }

    private sealed record LaunchOptions(bool LocalTest, string? LocalRoot, string? HostAssembly,
        string? HostType, string? SeedAccount, string? SeedPassword);
}
