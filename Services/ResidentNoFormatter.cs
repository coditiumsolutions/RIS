using System.Text.RegularExpressions;

namespace ResidentPortal.Services;

public static partial class ResidentNoFormatter
{
    public const string Prefix = "RES";

    public static bool IsStandard(string? residentNo) =>
        !string.IsNullOrWhiteSpace(residentNo) && StandardPattern().IsMatch(residentNo.Trim());

    public static string Format(int sequence) =>
        $"{Prefix}{Math.Max(1, sequence):D4}";

    public static int? TryParseSequence(string? residentNo)
    {
        if (string.IsNullOrWhiteSpace(residentNo))
            return null;

        var match = StandardPattern().Match(residentNo.Trim());
        if (!match.Success)
            return null;

        return int.TryParse(match.Groups[1].Value, out var value) ? value : null;
    }

    [GeneratedRegex(@"^RES(\d{4})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StandardPattern();
}
