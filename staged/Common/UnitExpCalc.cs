using System.Globalization;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/UnitExpCalc.pas. It preserves the legacy expression
/// operators, current-culture numeric parsing, Chinese validation messages,
/// income-tax tables, and named-parameter substitution behavior.
/// </summary>
public static class UnitExpCalc
{
    private static readonly object SignLock = new();
    private static readonly List<string> SignNames = new();
    private static readonly List<double> SignValues = new();
    private static readonly Dictionary<string, int> FixedArities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = 1, ["abs"] = 1, ["exp"] = 1, ["power"] = 2,
        ["sin"] = 1, ["cos"] = 1, ["tan"] = 1, ["arcsin"] = 1,
        ["arccos"] = 1, ["arctan"] = 1, ["degrad"] = 1, ["raddeg"] = 1,
        ["costh"] = 3, ["s_tria"] = 3, ["s_circ"] = 1, ["s_ellip"] = 2,
        ["s_rect"] = 2, ["s_poly"] = 2, ["log2"] = 1, ["log10"] = 1,
        ["logn"] = 2, ["ln"] = 1, ["int"] = 1, ["trunc"] = 1,
        ["round"] = 1, ["roundto"] = 2, ["frac"] = 1, ["mod"] = 2,
        ["sn"] = 3, ["sqn"] = 3, ["intax"] = 1, ["arcintax"] = 1,
        ["morrep"] = 5, ["pdisplanes"] = 4, ["pdisspace"] = 6,
        ["p_line"] = 5, ["p_planes"] = 7
    };
    private static readonly HashSet<string> VariadicFunctions = new(StringComparer.OrdinalIgnoreCase)
        { "max", "min", "sum", "avg", "stddev" };

    static UnitExpCalc() => InitSignParam();

    public static void InitSignParam()
    {
        lock (SignLock)
        {
            SignNames.Clear();
            SignValues.Clear();
            AddSignParam(new[] { "pi", "PI", "e", "E" }, new[] { Math.PI, Math.PI, Math.E, Math.E });
        }
    }

    public static int AddSignParam(string[] signList, double[] signValues)
    {
        ArgumentNullException.ThrowIfNull(signList);
        ArgumentNullException.ThrowIfNull(signValues);
        for (int i = 0; i < signList.Length; i++)
            if (!ValidIdentifier(signList[i])) return 0;

        lock (SignLock)
        {
            int count = Math.Min(signList.Length, signValues.Length);
            for (int i = 0; i < count; i++) SetSign(signList[i], signValues[i]);
            return count;
        }
    }

    public static int AddSignParam(string assignments)
    {
        if (string.IsNullOrEmpty(assignments) || assignments.Length < 3) return 0;
        int count = 0;
        foreach (string item in assignments.Split(','))
        {
            int equals = item.IndexOf('=');
            if (equals <= 0 || equals == item.Length - 1) continue;
            string name = item[..equals];
            string valueText = item[(equals + 1)..];
            if (ValidIdentifier(name) && TryParseNumber(valueText, out double value))
            {
                lock (SignLock) SetSign(name, value);
                count++;
            }
        }
        return count;
    }

    public static string GetSignParam(int index = 0)
    {
        lock (SignLock)
        {
            if (index < 0) return string.Empty;
            if (index == 0 || index >= SignNames.Count)
                return string.Concat(SignNames.Select((name, i) => $"{name}={Format(SignValues[i])} , "));
            return $"param{index}: {SignNames[index]}={Format(SignValues[index])}";
        }
    }

    public static string GetSignParam(string name)
    {
        lock (SignLock)
        {
            int index = SignNames.IndexOf(name);
            return index < 0 ? string.Empty : Format(SignValues[index]);
        }
    }

    public static bool DelSignParam(string name)
    {
        lock (SignLock)
        {
            int index = SignNames.IndexOf(name);
            if (index < 0) return false;
            SignNames.RemoveAt(index);
            SignValues.RemoveAt(index);
            return true;
        }
    }

    public static bool CheckFun() => FixedArities.Count > 0 && VariadicFunctions.Count > 0;

    public static bool CheckCalcExp(string expression, out string info)
    {
        info = string.Empty;
        try
        {
            _ = Evaluate(expression, validateOnly: true);
            return true;
        }
        catch (ExpressionException ex)
        {
            info = ex.Message;
            return false;
        }
        catch
        {
            info = "表达式有误！";
            return false;
        }
    }

    public static bool CalcExp(string expression, out double result, out string info)
    {
        result = 0;
        info = string.Empty;
        try
        {
            result = Evaluate(expression, validateOnly: false);
            return true;
        }
        catch (ExpressionException ex)
        {
            info = ex.Message;
            return false;
        }
        catch
        {
            info = "表达式有误！";
            return false;
        }
    }

    private static double Evaluate(string expression, bool validateOnly)
    {
        if (expression is null) throw new ExpressionException("表达式为空！");
        string text = expression.Replace(" ", string.Empty, StringComparison.Ordinal);
        if (text.Length == 0) throw new ExpressionException("表达式为空！");
        text = ReplaceParameters(text);
        var parser = new Parser(text, validateOnly);
        double result = parser.Parse();
        if (!validateOnly && !double.IsFinite(result)) throw new ExpressionException("计算结果不是有效数字！");
        return result;
    }

    private static string ReplaceParameters(string expression)
    {
        KeyValuePair<string, double>[] snapshot;
        lock (SignLock)
            snapshot = SignNames.Select((name, i) => new KeyValuePair<string, double>(name, SignValues[i])).ToArray();

        string result = expression;
        foreach (var pair in snapshot)
        {
            int position = 0;
            while ((position = result.IndexOf(pair.Key, position, StringComparison.Ordinal)) >= 0)
            {
                int end = position + pair.Key.Length;
                bool leftWord = position > 0 && IsIdentifierChar(result[position - 1]);
                bool rightWord = end < result.Length && IsIdentifierChar(result[end]);
                if (!leftWord && !rightWord)
                {
                    string replacement = Format(pair.Value);
                    result = result[..position] + replacement + result[end..];
                    position += replacement.Length;
                }
                else position = end;
            }
        }
        return result;
    }

    private static double Invoke(string name, IReadOnlyList<double> a)
    {
        double x = a.Count > 0 ? a[0] : 0;
        double y = a.Count > 1 ? a[1] : 0;
        double z = a.Count > 2 ? a[2] : 0;
        switch (name.ToLowerInvariant())
        {
            case "sqrt": if (x < 0) throw new ExpressionException("根号内必须为正数!"); return Math.Sqrt(x);
            case "abs": return Math.Abs(x);
            case "exp": return Math.Exp(x);
            case "power": return Math.Pow(x, y);
            case "sin": return Math.Sin(x);
            case "cos": return Math.Cos(x);
            case "tan": return Math.Tan(x);
            case "arcsin": if (x is < -1 or > 1) throw new ExpressionException("反正弦函数值必须在-1到1之间!"); return Math.Asin(x);
            case "arccos": if (x is < -1 or > 1) throw new ExpressionException("反余弦函数值必须在-1到1之间!"); return Math.Acos(x);
            case "arctan": return Math.Atan(x);
            case "degrad": return x * 3.14159265358979 / 180;
            case "raddeg": return x * 180 / 3.14159265358979;
            case "int": return Math.Floor(x);
            case "trunc": return Math.Truncate(x);
            case "round": return Math.Round(x, MidpointRounding.ToEven);
            case "frac": return x - Math.Truncate(x);
            case "log2": if (x <= 0) throw new ExpressionException("对数函数值必须大于0!"); return Math.Log2(x);
            case "log10": if (x <= 0) throw new ExpressionException("对数函数值必须大于0!"); return Math.Log10(x);
            case "ln": if (x <= 0) throw new ExpressionException("对数函数值必须大于0!"); return Math.Log(x);
            case "logn": if (x <= 0 || y <= 0 || y == 1) throw new ExpressionException("对数函数值与底数必须大于0，且底数不能等于1!"); return Math.Log(x, y);
            case "roundto":
                if (y != Math.Truncate(y) || y is <= -15 or >= 15) throw new ExpressionException("数据约位数有误!");
                double scale = Math.Pow(10, -y);
                return Math.Round(x * scale, MidpointRounding.ToEven) / scale;
            case "mod":
                if (x != Math.Truncate(x) || y != Math.Truncate(y) || y <= 0) throw new ExpressionException("求余必须为正整数!");
                return Math.Truncate(x) % Math.Truncate(y);
            case "intax": return IncomeTaxCalc(x);
            case "arcintax": if (x <= 0) throw new ExpressionException("未交个人所得税时无法反算工资！"); return ArcIncomeTaxCalc(x);
            case "max": return a.Max();
            case "min": return a.Min();
            case "sum": return a.Sum();
            case "avg": return a.Average();
            case "stddev":
                // The Pascal wrapper leaves its initialized out result untouched in My_stdDev.
                return 0;
            case "costh":
                ValidateTriangle(x, y, z);
                double cosine = (x * x + y * y - z * z) / (2 * x * y);
                if (cosine >= 1 || cosine <= -1) throw new ExpressionException("三边不能构成一个三角形!");
                return cosine;
            case "s_tria":
                ValidateTriangle(x, y, z);
                double semi = 0.5 * (x + y + z);
                return Math.Sqrt(semi * (semi - x) * (semi - y) * (semi - z));
            case "s_circ": if (x <= 0) throw new ExpressionException("圆半径必须为正数！"); return Math.PI * Math.Pow(x, 2);
            case "s_ellip": if (x <= 0 || y <= 0) throw new ExpressionException("椭圆长短半轴值必须为正数！"); return Math.PI * x * y;
            case "s_rect": if (x <= 0 || y <= 0) throw new ExpressionException("矩形长宽必须为正数！"); return x * y;
            case "s_poly": if (x <= 0 || y < 3 || y != Math.Truncate(y)) throw new ExpressionException("正多边形参数有误！"); return (y / 4) * Math.Pow(x, 2) * (1 / Math.Tan(Math.PI / y));
            case "pdisplanes": return Math.Sqrt(Math.Pow(x - a[2], 2) + Math.Pow(y - a[3], 2));
            case "pdisspace": return Math.Sqrt(Math.Pow(x - a[3], 2) + Math.Pow(y - a[4], 2) + Math.Pow(z - a[5], 2));
            case "p_line": return Math.Abs(x * a[2] + y * a[3] + a[4]) / Math.Sqrt(Math.Pow(a[2], 2) + Math.Pow(a[3], 2));
            // The duplicate B^2 term is present in the Delphi source and kept for compatibility.
            case "p_planes": return Math.Abs(x * a[3] + y * a[4] + z * a[5] + a[6]) / Math.Sqrt(Math.Pow(a[3], 2) + Math.Pow(a[3], 2) + Math.Pow(a[5], 2));
            case "sn":
                RequirePositiveInteger(z, "等差数列参数输入有误！");
                return z * x + z * (z - 1) * y / 2;
            case "sqn":
                RequirePositiveInteger(z, "等比数列参数输入有误，公比不能为1 !");
                if (y == 1) throw new ExpressionException("等比数列参数输入有误，公比不能为1 !");
                return x * (1 - Math.Pow(y, z)) / (1 - y);
            case "morrep": return Mortgage(a);
            default: throw new ExpressionException("无法识别的函数！");
        }
    }

    public static double IncomeTaxCalc(double income)
    {
        double taxable = income - 3500;
        if (taxable <= 0) return 0;
        if (taxable <= 1500) return taxable * 0.03;
        if (taxable <= 4500) return taxable * 0.1 - 105;
        if (taxable <= 9000) return taxable * 0.2 - 555;
        if (taxable <= 35000) return taxable * 0.25 - 1005;
        if (taxable <= 55000) return taxable * 0.3 - 2755;
        if (taxable <= 80000) return taxable * 0.35 - 5505;
        return taxable * 0.45 - 13505;
    }

    public static double ArcIncomeTaxCalc(double tax)
    {
        if (tax <= 0) return 0;
        if (tax <= 45) return 3500 + tax / 0.03;
        if (tax <= 345) return 3500 + (tax + 105) / 0.1;
        if (tax <= 1245) return 3500 + (tax + 555) / 0.2;
        if (tax <= 7745) return 3500 + (tax + 1005) / 0.25;
        if (tax <= 13745) return 3500 + (tax + 2755) / 0.3;
        if (tax <= 22495) return 3500 + (tax + 5505) / 0.35;
        return 3500 + (tax + 13505) / 0.45;
    }

    private static double Mortgage(IReadOnlyList<double> a)
    {
        double principal = a[0], rate = a[1], years = a[2], type = a[3], month = a[4];
        if (principal <= 0 || rate <= 0 || years <= 0 || years != Math.Truncate(years) || month <= 0 || month > years * 12 || month != Math.Truncate(month))
            throw new ExpressionException("按揭还款参数输入有误！");
        double months = years * 12;
        if (type == 1) return principal / months + principal * (1 - (month - 1) / months) * rate / 12;
        double monthlyRate = rate / 12;
        double factor = Math.Pow(1 + monthlyRate, months);
        return principal * monthlyRate * factor / (factor - 1);
    }

    private static void ValidateTriangle(double a, double b, double c)
    {
        if (!(a + b > c && b + c > a && a + c > b && a > 0 && b > 0 && c > 0))
            throw new ExpressionException("三边不能构成一个三角形 !");
    }

    private static void RequirePositiveInteger(double n, string error)
    {
        if (n <= 0 || n != Math.Truncate(n)) throw new ExpressionException(error);
    }

    private static bool ValidIdentifier(string? value)
    {
        if (string.IsNullOrEmpty(value) || !(char.IsAsciiLetter(value[0]))) return false;
        return value.All(IsIdentifierChar);
    }

    private static bool IsIdentifierChar(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';
    // SysUtils.FloatToStr uses Delphi's general floating format with at most
    // 15 significant decimal digits. .NET's parameterless-precision G uses
    // the shortest round-trip representation (up to 17 digits), which makes
    // named-parameter strings differ for values such as pi.
    private static string Format(double value) => value.ToString("G15", CultureInfo.CurrentCulture);
    private static bool TryParseNumber(string text, out double value) => double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value);

    private static void SetSign(string name, double value)
    {
        int index = SignNames.IndexOf(name);
        if (index >= 0) SignValues[index] = value;
        else { SignNames.Add(name); SignValues.Add(value); }
    }

    private sealed class Parser
    {
        private readonly string _text;
        private readonly bool _validateOnly;
        private int _position;

        public Parser(string text, bool validateOnly) { _text = text; _validateOnly = validateOnly; }

        public double Parse()
        {
            double value = ParseAdditive();
            if (_position != _text.Length) Fail("表达式有无效字符");
            return value;
        }

        private double ParseAdditive()
        {
            double value = ParseMultiplicative();
            while (true)
            {
                if (Take('+')) value += ParseMultiplicative();
                else if (Take('-')) value -= ParseMultiplicative();
                else break;
            }
            return value;
        }

        private double ParseMultiplicative()
        {
            double value = ParseSignedPower();
            while (true)
            {
                if (Take('*')) value *= ParseSignedPower();
                else if (Take('/'))
                {
                    double divisor = ParseSignedPower();
                    if (!_validateOnly && divisor == 0) Fail("除数不能为零!");
                    value /= divisor;
                }
                else break;
            }
            return value;
        }

        private double ParseSignedPower()
        {
            if (Take('+')) return ParseSignedPower();
            if (Take('-')) return -ParsePower();
            return ParsePower();
        }

        // The legacy shunting-yard parser treats ^ as left-associative.
        private double ParsePower()
        {
            double value = ParsePostfix();
            while (Take('^')) value = Math.Pow(value, ParseSignedPostfix());
            return value;
        }

        private double ParseSignedPostfix()
        {
            bool negative = Take('-');
            if (!negative) Take('+');
            double value = ParsePostfix();
            return negative ? -value : value;
        }

        private double ParsePostfix()
        {
            double value = ParsePrimary();
            while (true)
            {
                if (Take('%')) value *= 0.01;
                else if (Take('!'))
                {
                    if (!_validateOnly && (value < 1 || value > 150 || value != Math.Truncate(value))) Fail("阶乘计算只能为整数，范围1至150!");
                    double factorial = 1;
                    for (int i = (int)Math.Clamp(value, 1, 150); i >= 1; i--) factorial *= i;
                    value = factorial;
                }
                else break;
            }
            return value;
        }

        private double ParsePrimary()
        {
            if (Take('('))
            {
                double nested = ParseAdditive();
                if (!Take(')')) Fail("表达式中括弧配对有误！");
                return nested;
            }
            if (_position < _text.Length && (char.IsAsciiDigit(Peek()) || Peek() == '.')) return Number();
            if (_position < _text.Length && (char.IsAsciiLetter(Peek()) || Peek() == '_')) return Identifier();
            Fail("表达式中有无效字符");
            return 0;
        }

        private double Number()
        {
            int start = _position;
            bool dot = false;
            while (_position < _text.Length && (char.IsAsciiDigit(Peek()) || Peek() == '.'))
            {
                if (Peek() == '.')
                {
                    if (dot) Fail("表达式中小数点有误！");
                    dot = true;
                }
                _position++;
            }
            string token = _text[start.._position];
            if (token.StartsWith('.') || token.EndsWith('.')) Fail("表达式中小数点出现在首尾！");
            if (_validateOnly) return 0;
            if (!TryParseNumber(token, out double value)) Fail("数字格式有误！");
            return value;
        }

        private double Identifier()
        {
            int start = _position++;
            while (_position < _text.Length && IsIdentifierChar(Peek())) _position++;
            string name = _text[start.._position];
            if (!Take('(')) Fail("无法识别的函数名！");
            var args = new List<double>();
            if (!Take(')'))
            {
                do { args.Add(ParseAdditive()); } while (Take(','));
                if (!Take(')')) Fail("表达式中括弧配对有误！");
            }
            string key = name.ToLowerInvariant();
            if (FixedArities.TryGetValue(key, out int arity))
            {
                if (args.Count != arity) Fail("函数参数个数不符！");
            }
            else if (!VariadicFunctions.Contains(key)) Fail("无法识别的函数名！");
            if (_validateOnly) return 0;
            return Invoke(key, args);
        }

        private char Peek() => _position < _text.Length ? _text[_position] : '\0';
        private bool Take(char token)
        {
            if (Peek() != token) return false;
            _position++;
            return true;
        }
        private static void Fail(string message) => throw new ExpressionException(message);
    }

    private sealed class ExpressionException : Exception
    {
        public ExpressionException(string message) : base(message) { }
    }
}
