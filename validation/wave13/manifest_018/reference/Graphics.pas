unit Graphics;

interface

uses Windows, SysUtils;

type
  TColor = LongInt;
  TPixelFormat = (pfDevice, pf24bit);
  TBrush = class
    Color: TColor;
  end;
  TCanvas = class
  private
    FBrush: TBrush;
    function GetPixels(X, Y: Integer): TColor;
    procedure SetPixels(X, Y: Integer; Value: TColor);
  public
    Handle: HDC;
    constructor Create;
    destructor Destroy; override;
    procedure FillRect(const R: TRect);
    property Brush: TBrush read FBrush;
    property Pixels[X, Y: Integer]: TColor read GetPixels write SetPixels; default;
  end;
  TBitmap = class
  private
    FCanvas: TCanvas;
    FHeight: Integer;
    function GetScanLine(Y: Integer): Pointer;
  public
    Handle: HBITMAP;
    PixelFormat: TPixelFormat;
    constructor Create;
    destructor Destroy; override;
    procedure SetSize(W, H: Integer);
    property Canvas: TCanvas read FCanvas;
    property Height: Integer read FHeight;
    property ScanLine[Y: Integer]: Pointer read GetScanLine;
  end;

function BytesPerScanline(Pixels, BitsPerPixel, Alignment: LongInt): LongInt;

implementation

function BytesPerScanline(Pixels, BitsPerPixel, Alignment: LongInt): LongInt;
begin
  Result := ((Pixels * BitsPerPixel + Alignment - 1) div Alignment) * (Alignment div 8);
end;

constructor TCanvas.Create;
begin
  inherited;
  FBrush := TBrush.Create;
end;

destructor TCanvas.Destroy;
begin
  FBrush.Free;
  inherited;
end;

function TCanvas.GetPixels(X, Y: Integer): TColor;
begin
  Result := 0;
end;

procedure TCanvas.SetPixels(X, Y: Integer; Value: TColor);
begin
end;

procedure TCanvas.FillRect(const R: TRect);
begin
end;

constructor TBitmap.Create;
begin
  inherited;
  FCanvas := TCanvas.Create;
end;

destructor TBitmap.Destroy;
begin
  FCanvas.Free;
  inherited;
end;

procedure TBitmap.SetSize(W, H: Integer);
begin
  FHeight := H;
end;

function TBitmap.GetScanLine(Y: Integer): Pointer;
begin
  Result := nil;
end;

end.
