using System.ComponentModel.DataAnnotations;

namespace Agendamentos.Api.Accounts;

public sealed record InviteAccountInput([Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(150)] string Nome, bool GerenciaContas);
public sealed record UpdateAccountInput([Required] bool? Habilitada, [Required] bool? GerenciaContas);
public sealed record AcceptAccountLinkInput([Required, StringLength(64, MinimumLength = 64)] string Token,
    [Required, StringLength(1024, MinimumLength = 12)] string Senha, string? Nome = null, string? AceiteVersao = null);
public sealed record ChangePasswordInput([Required, StringLength(1024)] string SenhaAtual,
    [Required, StringLength(1024, MinimumLength = 12)] string NovaSenha);
public sealed record AccountDto(Guid Id, string Nome, string Email,
    bool Habilitada, bool GerenciaContas, bool ConvitePendente, bool CadastroPendente = false);
public sealed record AccountPage(IReadOnlyList<AccountDto> Contas, int Total, int Pagina);
public sealed record AccountLinkDto(string Token, DateTime ExpiraEm, string Finalidade);
public sealed record AccountEmailInput([Required, EmailAddress, StringLength(256)] string Email);
public sealed record VerifyAccountEmailInput([Required, StringLength(64, MinimumLength = 64)] string Token);
public sealed record SignupInput([Required, StringLength(120, MinimumLength = 2)] string Nome,
    [Required, EmailAddress, StringLength(256)] string Email, [Required, StringLength(80)] string AceiteVersao,
    [StringLength(1024)] string? Senha = null);
public sealed record SignupLinkDetails(string Nome, string AceiteVersao, string AvisoPrivacidadeUrl, string TermosUrl, string NomeApp,
    bool SenhaDefinida = false);
