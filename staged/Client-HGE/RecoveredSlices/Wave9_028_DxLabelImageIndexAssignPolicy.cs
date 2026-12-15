namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.Label.Recovered;

/// <summary>
/// State projection of Delphi TDxImageIndex used by TDxLabel.Assign. Delphi
/// copies Image, installs/resolves OnGetImage, then copies ImageType and the
/// seven integer fields before issuing one final Changed notification.
/// </summary>
public sealed class Wave9_028_DxLabelImageIndexState
{
    private int _imageType;
    private int _up = -1;
    private int _down = -1;
    private int _hot = -1;
    private int _checked = -1;
    private int _disabled = -1;
    private int _offsetX;
    private int _offsetY;
    private object? _image;
    private Func<Wave9_028_DxLabelImageIndexState, int, object?, object?>? _onGetImage;

    public object? Image
    {
        get => _image;
        set
        {
            if (ReferenceEquals(_image, value)) return;
            _image = value;
            Changed();
        }
    }

    public Func<Wave9_028_DxLabelImageIndexState, int, object?, object?>? OnGetImage
    {
        get => _onGetImage;
        set
        {
            _onGetImage = value;
            ResolveImage();
            Changed();
        }
    }

    public int ImageType
    {
        get => _imageType;
        set
        {
            if (_imageType == value) return;
            _imageType = value;
            ResolveImage();
            Changed();
        }
    }

    public int Up { get => _up; set => Set(ref _up, value); }
    public int Down { get => _down; set => Set(ref _down, value); }
    public int Hot { get => _hot; set => Set(ref _hot, value); }
    public int Checked { get => _checked; set => Set(ref _checked, value); }
    public int Disabled { get => _disabled; set => Set(ref _disabled, value); }
    public int OffsetX { get => _offsetX; set => Set(ref _offsetX, value); }
    public int OffsetY { get => _offsetY; set => Set(ref _offsetY, value); }

    public Action<Wave9_028_DxLabelImageIndexState>? OnChange { get; set; }

    public void AssignFrom(Wave9_028_DxLabelImageIndexState source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Image = source.Image;
        OnGetImage = source.OnGetImage;
        ImageType = source.ImageType;
        Up = source.Up;
        Down = source.Down;
        Hot = source.Hot;
        Checked = source.Checked;
        Disabled = source.Disabled;
        OffsetX = source.OffsetX;
        OffsetY = source.OffsetY;
        Changed();
    }

    private void ResolveImage()
    {
        if (_onGetImage is not null)
            Image = _onGetImage(this, _imageType, _image);
    }

    private void Set(ref int field, int value)
    {
        if (field == value) return;
        field = value;
        Changed();
    }

    private void Changed() => OnChange?.Invoke(this);
}
