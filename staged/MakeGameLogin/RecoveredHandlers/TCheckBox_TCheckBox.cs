namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>VCL control canvas operations recovered from TCheckBox.Create.</summary>
public interface ICheckBoxConstructionCanvas : IDisposable
{
    object? Control { get; set; }
    object? Font { get; set; }
    nint Handle { get; }
    void TextOut(int x, int y, string text);
}

/// <summary>VCL theme, inherited control, and GDI boundary for the recovered constructor.</summary>
public interface ICheckBoxConstructionHost
{
    bool StyleServicesEnabled { get; }
    void InheritedCreate(object? owner, object control);
    ICheckBoxConstructionCanvas CreateControlCanvas();
    object? GetControlFont(object control);
    string GetControlCaption(object control);
    int SetBackgroundMode(nint deviceContext, int mode);
}

/// <summary>
/// Reconstructed behavior of the recovered TCheckBox.Create routine. It tests
/// StyleServices.Enabled before invoking the inherited constructor. When enabled,
/// it creates a TControlCanvas, binds the new checkbox and its font, sets the
/// canvas HDC background mode to TRANSPARENT, paints Caption at (16, 3), and
/// releases the temporary canvas in a finally block.
/// </summary>
public sealed class TCheckBoxConstructor
{
    public const int TransparentBackgroundMode = 1;

    private readonly ICheckBoxConstructionHost _host;

    public TCheckBoxConstructor(ICheckBoxConstructionHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public void Create(object? owner)
    {
        bool styleServicesEnabled = _host.StyleServicesEnabled;
        _host.InheritedCreate(owner, this);
        if (!styleServicesEnabled)
            return;

        ICheckBoxConstructionCanvas canvas = _host.CreateControlCanvas();
        try
        {
            canvas.Control = this;
            canvas.Font = _host.GetControlFont(this);
            _host.SetBackgroundMode(canvas.Handle, TransparentBackgroundMode);
            canvas.TextOut(16, 3, _host.GetControlCaption(this));
        }
        finally
        {
            canvas.Dispose();
        }
    }
}
