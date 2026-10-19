namespace Agendamentos.Api.Services;

public sealed class BusinessException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public static BusinessException Invalid() => new(400, "DADOS_INVALIDOS", "Dados inválidos. Confira os campos informados.");
    public static BusinessException NotFound() => new(404, "RECURSO_NAO_ENCONTRADO", "Registro não encontrado.");
    public static BusinessException Forbidden() => new(403, "ACESSO_NEGADO", "Acesso não permitido.");
    public static BusinessException FutureBookings() => new(409, "RESERVAS_FUTURAS_EXISTENTES", "Resolva os agendamentos futuros antes desta alteração.");
    public static BusinessException Linked() => new(409, "CADASTRO_COM_VINCULOS", "O cadastro possui vínculos; preserve o histórico e use inativação quando permitido.");
}
