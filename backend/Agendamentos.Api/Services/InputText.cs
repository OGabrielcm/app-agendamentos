namespace Agendamentos.Api.Services;

public static class InputText
{
    public static string Required(string? value, int max)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > max ? throw BusinessException.Invalid() : text;
    }
}
