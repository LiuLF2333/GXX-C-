using GameOfGeeM2.CSharp.GameCenter;

static void Check(bool value, string name) { if (!value) throw new Exception(name); }

Check(CertificateServerValidation.IsLegacyIpv4("127.0.0.1"), "valid IPv4");
Check(CertificateServerValidation.IsLegacyIpv4("001.002.003.004"), "leading zeros accepted by legacy parser");
Check(!CertificateServerValidation.IsLegacyIpv4("256.1.1.1"), "octet overflow rejected");
Check(!CertificateServerValidation.IsLegacyIpv4("1.2.3"), "missing octet rejected");
Check(!CertificateServerValidation.IsLegacyIpv4("1.2.3.4.5"), "extra octet rejected");
Check(CertificateServerValidation.StrToIntOrDefault("+65535", -1) == 65535, "signed port parsing");
Check(CertificateServerValidation.StrToIntOrDefault(" 65535", -1) == -1, "leading whitespace rejected by source gate");
Check(CertificateServerValidation.StrToIntOrDefault("abc", -1) == -1, "invalid port default");
Check(CertificateServerValidation.StrToIntOrDefault("2147483648", -1) == int.MinValue,
    "Delphi unchecked LongInt assignment wraps Int32.MaxValue + 1");
Check(CertificateServerValidation.StrToIntOrDefault("-2147483649", -1) == int.MaxValue,
    "Delphi unchecked LongInt assignment wraps Int32.MinValue - 1");
Check(CertificateServerValidation.StrToIntOrDefault("4294967295", -1) == -1,
    "Delphi unchecked LongInt assignment keeps the low 32 bits");
Check(CertificateServerValidation.StrToIntOrDefault("4294967296", -1) == 0,
    "Delphi unchecked LongInt assignment wraps at 2^32");
Check(CertificateServerValidation.StrToIntOrDefault("-9223372036854775808", -1) == 0,
    "Int64.MinValue narrows to zero with Delphi range checking disabled");
Check(CertificateServerValidation.StrToIntOrDefault("9223372036854775808", -1) == -1,
    "Delphi StrToInt64 overflow preserves the Str_ToInt default");

var valid = new CertificateServerEndpoints("127.0.0.1", 65535, "10.0.0.1", 0, "not validated", -1);
Check(CertificateServerValidation.TryValidateSourceBehavior(valid, out _), "M2 values remain unvalidated per source");
Check(!CertificateServerValidation.TryValidateSourceBehavior(valid with { DbServerPort = -1 }, out var failure) && failure == CertificateServerField.DbServerPort, "DB port range");
Check(!CertificateServerValidation.TryValidateSourceBehavior(valid with { RunGatePort = 65536 }, out failure) && failure == CertificateServerField.RunGatePort, "RunGate port range");
Check(!CertificateServerValidation.TryValidateSourceBehavior(valid with { DbServerAddress = "127.0.0.999" }, out failure) && failure == CertificateServerField.DbServerAddress, "DB address range");

var host = new RecordingSettingsHost();
using (var form = new GCertServerSetForm(host))
{
    form.RunGateAddressEditor.Text = " \t127.0.0.1\r\n";
    form.RunGatePortEditor.Text = "4295032831";
    form.DbServerAddressEditor.Text = "\t10.0.0.1 ";
    form.DbServerPortEditor.Text = "-4294967296";
    form.M2ServerAddressEditor.Text = "\u00A010.0.0.2\u2003";
    form.M2ServerPortEditor.Text = "not validated";
    typeof(GCertServerSetForm).GetMethod("Commit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(form, null);
}
Check(host.Written is not null, "production form commits valid RunGate and DB fields");
Check(host.Written!.RunGateAddress == "127.0.0.1" && host.Written.DbServerAddress == "10.0.0.1",
    "production form trims only Delphi ASCII whitespace for validated addresses");
Check(host.Written.RunGatePort == 65535 && host.Written.DbServerPort == 0,
    "production form applies Delphi Int64-to-LongInt wrap before validating and committing ports");
Check(host.Written.M2ServerAddress == "\u00A010.0.0.2\u2003",
    "production form preserves NBSP and EM SPACE on the unvalidated M2 field as Delphi Trim does");
Check(host.Written.M2ServerPort == -1, "production form preserves the original unvalidated M2 port behavior");

Console.WriteLine("GCertServerSet validation smoke passed");

sealed class RecordingSettingsHost : ICertificateServerSettingsHost
{
    public CertificateServerEndpoints? Written { get; private set; }
    public CertificateServerEndpoints ReadEndpoints() => CertificateServerEndpoints.DesignerDefaults;
    public void WriteEndpoints(CertificateServerEndpoints endpoints) => Written = endpoints;
}
