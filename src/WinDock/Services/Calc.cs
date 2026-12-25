using System.Globalization;
using System.Text.RegularExpressions;

namespace WinDock.Services;

public static class Calc
{
    public const int MaxLength = 200;
    public const int MaxDepth = 50;
    public const string Empty = "...";

    public static (decimal? Value, bool Undefined) Evaluate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength) return (null, false);
        try
        {
            return (new Parser(text).Run(), false);
        }
        catch (FormatException)
        {
            return (null, false);
        }
        catch (ArithmeticException)
        {
            return (null, true);
        }
    }

    public static string Format(decimal value, CultureInfo culture)
    {
        var rounded = Math.Round(value, 10, MidpointRounding.AwayFromZero);
        return rounded == 0 ? "0" : rounded.ToString("#,##0.##########", culture);
    }

    public static string Plain(decimal value, CultureInfo culture) =>
        Format(value, culture).Replace(culture.NumberFormat.NumberGroupSeparator, "");

    static string? Normalize(string token)
    {
        var seps = token.Where(c => c is '.' or ',').ToList();
        if (seps.Count == 0) return token;
        if (seps.Count > 1 && seps.Distinct().Count() == 1)
            return Groups(token, seps[0]) ? token.Replace(seps[0].ToString(), "") : null;
        var decimalSep = seps[^1];
        var parts = token.Split(decimalSep);
        if (parts.Length != 2 || parts[1].Length == 0 || !parts[1].All(char.IsAsciiDigit)) return null;
        var whole = parts[0];
        if (whole.Length == 0) whole = "0";
        else if (whole.Any(c => c is '.' or ','))
        {
            var group = decimalSep == '.' ? ',' : '.';
            if (!Groups(whole, group)) return null;
            whole = whole.Replace(group.ToString(), "");
        }
        return whole + "." + parts[1];
    }

    static bool Groups(string text, char sep) => Regex.IsMatch(text, $@"^[0-9]{{1,3}}(\{sep}[0-9]{{3}})+$");

    static decimal Pow(decimal value, decimal exponent)
    {
        if (exponent == decimal.Truncate(exponent) && Math.Abs(exponent) <= 1000)
        {
            decimal result = 1;
            for (var i = 0; i < Math.Abs(exponent); i++) result *= value;
            return exponent < 0 ? 1 / result : result;
        }
        return (decimal)Math.Pow((double)value, (double)exponent);
    }

    sealed class Parser(string text)
    {
        int at;
        int depth;

        public decimal Run()
        {
            var value = Sum();
            Peek();
            if (at < text.Length) throw new FormatException();
            return value;
        }

        decimal Sum()
        {
            var left = Product(out _);
            while (true)
            {
                var op = Peek();
                if (op is not ('+' or '-')) return left;
                at++;
                var right = Product(out var percent);
                var amount = percent ? left * right : right;
                left = op == '+' ? left + amount : left - amount;
            }
        }

        decimal Product(out bool percent)
        {
            var left = Unary(out percent);
            while (true)
            {
                var op = Peek();
                if (op is not ('*' or '/')) return left;
                at++;
                var right = Unary(out _);
                percent = false;
                left = op == '*' ? left * right : left / right;
            }
        }

        decimal Unary(out bool percent)
        {
            var sign = Peek();
            if (sign is '+' or '-')
            {
                at++;
                var value = Unary(out percent);
                return sign == '-' ? -value : value;
            }
            return Power(out percent);
        }

        decimal Power(out bool percent)
        {
            var value = Postfix(out percent);
            if (Peek() != '^') return value;
            at++;
            var exponent = Unary(out _);
            percent = false;
            return Pow(value, exponent);
        }

        decimal Postfix(out bool percent)
        {
            var value = Primary();
            percent = Peek() == '%';
            if (percent) at++;
            return percent ? value / 100 : value;
        }

        decimal Primary()
        {
            if (Peek() != '(') return Number();
            if (++depth > MaxDepth) throw new FormatException();
            at++;
            var value = Sum();
            if (Peek() != ')') throw new FormatException();
            at++;
            depth--;
            return value;
        }

        decimal Number()
        {
            var start = at;
            while (at < text.Length && (char.IsAsciiDigit(text[at]) || text[at] is '.' or ',')) at++;
            var token = Normalize(text[start..at]) ?? throw new FormatException();
            return decimal.Parse(token, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }

        char Peek()
        {
            while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
            return at < text.Length ? text[at] switch { '×' or 'x' => '*', '÷' => '/', var c => c } : '\0';
        }
    }
}
