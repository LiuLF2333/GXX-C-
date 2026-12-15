program DelphiDesVectorSource;

{$APPTYPE CONSOLE}

uses
  SysUtils,
  DesUtils in '..\..\..\RunGate-NewIOCP2\DesUtils.pas',
  DesNew2 in '..\..\..\RunGate-NewIOCP2\DesNew2.pas';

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
  Input, Encrypted, Decrypted, DecryptKnown, New2Cipher, New2Plain: TBytes;
begin
  Input := FromHex('000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F2021222324252627');
  SetLength(Encrypted, Length(Input));
  SetLength(Decrypted, Length(Input));
  SetLength(DecryptKnown, Length(Input));
  EncryptDes_New(Input[0], Encrypted[0], Length(Input), 'K');
  DecryptDes_New(Encrypted[0], Decrypted[0], Length(Input), 'K');
  DecryptDes_New(Input[0], DecryptKnown[0], Length(Input), 'K');
  Writeln('DESUTILS_ENCRYPT=' + ToHex(Encrypted));
  Writeln('DESUTILS_DECRYPT=' + ToHex(Decrypted));
  Writeln('DESUTILS_DECRYPT_KNOWN=' + ToHex(DecryptKnown));

  New2Cipher := FromHex('000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F2021222324252627');
  SetLength(New2Plain, Length(New2Cipher));
  DecryptDes_New2(New2Cipher[0], New2Plain[0], Length(New2Cipher), 'KnownAnswerKey');
  Writeln('DESNEW2_DECRYPT=' + ToHex(New2Plain));
end;

begin
  EmitVectors;
end.
