using GameOfGeeM2.CSharp.GameCenter;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

const string address = "127.0.0.1";
Check(Wave9_014_CertServerAddressTrimPolicy.TrimDelphi(" \t" + address + "\r\n") == address,
    "Delphi SysUtils.Trim removes ASCII controls and spaces at the edges");
Check(Wave9_014_CertServerAddressTrimPolicy.TrimDelphi("\u00A0" + address + "\u00A0") == "\u00A0" + address + "\u00A0",
    "Delphi SysUtils.Trim retains NBSP");
Check(Wave9_014_CertServerAddressTrimPolicy.IsAddressValid(" \t" + address + "\r\n"),
    "ordinary control-space padding is accepted");
Check(CertificateServerValidation.IsLegacyIpv4("$7F.$0.$0.$1"),
    "HUtil32.IsIPaddr accepts dollar-prefixed hexadecimal octets through TryStrToInt");
Check(CertificateServerValidation.IsLegacyIpv4(" +127. -0. 0. 1"),
    "HUtil32.IsIPaddr accepts leading ordinary spaces and signed decimal octets");
Check(!CertificateServerValidation.IsLegacyIpv4("$100.0.0.1")
    && !CertificateServerValidation.IsLegacyIpv4("127.0.0.1 ")
    && !CertificateServerValidation.IsLegacyIpv4("\t127.0.0.1"),
    "HUtil32.IsIPaddr rejects out-of-range hex, trailing spaces and leading tabs");
Check(!Wave9_014_CertServerAddressTrimPolicy.IsAddressValid("\u00A0" + address + "\u00A0"),
    "Delphi leaves NBSP for IsIPaddr, which rejects the address");
Check(Wave9_014_CertServerAddressTrimPolicy.TrimDelphi("\u2003" + address + "\u2003") == "\u2003" + address + "\u2003",
    "Delphi SysUtils.Trim retains EM SPACE");
Check(!Wave9_014_CertServerAddressTrimPolicy.IsAddressValid("\u2003" + address + "\u2003"),
    "Delphi leaves EM SPACE for IsIPaddr, which rejects the address");
Check(!CertificateServerValidation.IsLegacyIpv4(
        Wave9_014_CertServerAddressTrimPolicy.TrimDelphi("\u00A0" + address + "\u00A0")),
    "production trim policy preserves the address rejection observed in Delphi");

Console.WriteLine("Wave9/014 GCertServerSet production Delphi trim checks passed.");
