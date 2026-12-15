program DelphiQrVectorSource;

{$APPTYPE CONSOLE}

uses
  SysUtils,
  DelphiZXIngQRCode in '..\..\..\..\..\Client-HGE\QRCode\DelphiZXIngQRCode.pas';

var
  QRCode: TDelphiZXingQRCode;
  Data: WideString;
  EncodingValue: Integer;
  X, Y: Integer;

begin
  Data := ParamStr(1);
  if Data = '#EMPTY' then
    Data := '';
  EncodingValue := StrToInt(ParamStr(2));
  QRCode := TDelphiZXingQRCode.Create;
  try
    QRCode.Encoding := TQRCodeEncoding(EncodingValue);
    QRCode.Data := 'HELLO';
    QRCode.Data := Data;
    Writeln(QRCode.Rows);
    for Y := 0 to QRCode.Rows - 1 do
    begin
      for X := 0 to QRCode.Columns - 1 do
        if QRCode.IsBlack[Y, X] then
          Write('1')
        else
          Write('0');
      Writeln;
    end;
  finally
    QRCode.Free;
  end;
end.
