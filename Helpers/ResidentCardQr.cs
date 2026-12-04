using System.Text.RegularExpressions;
using QRCoder;

namespace ResidentPortal.Helpers;

/// <summary>Server-side QR SVG for resident cards. Payload is provided by <see cref="ResidentCardNumber.QrPayload"/>.</summary>
public static class ResidentCardQr
{
    private static readonly Regex XmlDeclaration = new(
        @"<\?xml[^>]*\?>\s*",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Svg(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var qr = new SvgQRCode(data);
        var svg = qr.GetGraphic(4, "#0e1f36", "#ffffff", drawQuietZones: true);
        return XmlDeclaration.Replace(svg, string.Empty).Trim();
    }
}
