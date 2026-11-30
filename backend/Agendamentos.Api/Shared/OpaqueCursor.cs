using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Agendamentos.Api.Services;

internal static class OpaqueCursor
{
    private const string Version = "1";
    private const int MaxLength = 512;

    public static string Encode(params string[] fields) =>
        WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes($"{Version}|{string.Join('|', fields)}"));

    public static string[] Decode(string cursor, int fields)
    {
        if (cursor.Length is < 1 or > MaxLength || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != fields + 1 || parts[0] != Version) throw BusinessException.Invalid();
        return parts[1..];
    }
}
