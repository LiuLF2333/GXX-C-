program DelphiM2EngineDesVectorSource;

{$APPTYPE CONSOLE}

uses
  SysUtils,
  DesUtils in '..\..\..\M2Engine\DesUtils.pas';

function FromHex(const Value: string): TBytes;
var
  I: Integer;
begin
  if (Length(Value) mod 2) <> 0 then
    raise Exception.Create('Hex input length must be even');
  SetLength(Result, Length(Value) div 2);
  for I := 0 to Length(Result) - 1 do
    Result[I] := StrToInt('$' + Copy(Value, I * 2 + 1, 2));
end;

function ToHex(const Value: TBytes): string;
var
  I: Integer;
begin
  Result := '';
  for I := 0 to Length(Value) - 1 do
    Result := Result + IntToHex(Value[I], 2);
end;

procedure EmitVectors;
var
  Input, Encrypted, Decrypted: TBytes;
begin
  Input := FromHex('000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F');
  SetLength(Encrypted, Length(Input));
  SetLength(Decrypted, Length(Input));
  EncryptDes_New(Input[0], Encrypted[0], Length(Input), 'KnownAnswerKey');
  DecryptDes_New(Encrypted[0], Decrypted[0], Length(Input), 'KnownAnswerKey');
  Writeln('M2ENGINE_DESUTILS_ENCRYPT=' + ToHex(Encrypted));
  Writeln('M2ENGINE_DESUTILS_DECRYPT=' + ToHex(Decrypted));
end;

begin
  EmitVectors;
end.
