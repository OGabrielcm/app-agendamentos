using System.ComponentModel.DataAnnotations;
using Agendamentos.Api.Entities;

namespace Agendamentos.Api.Accounts;

public sealed record InviteAccountInput([Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(150)] string Nome, [Required] PapelUsuario? Papel, Guid? PrestadorId, bool GerenciaContas);
public sealed record UpdateAccountInput([Required] bool? Habilitada, [Required] bool? GerenciaContas);
public sealed record AcceptAccountLinkInput([Required, StringLength(64, MinimumLength = 64)] string Token,
    [Required, StringLength(1024, MinimumLength = 12)] string Senha);
public sealed record ChangePasswordInput([Required, StringLength(1024)] string SenhaAtual,
    [Required, StringLength(1024, MinimumLength = 12)] string NovaSenha);
public sealed record AccountDto(Guid Id, string Nome, string Email, string Papel, Guid? PrestadorId,
    bool Habilitada, bool GerenciaContas, bool ConvitePendente);
public sealed record AccountPage(IReadOnlyList<AccountDto> Contas, int Total, int Pagina);
public sealed record AccountLinkDto(string Token, DateTime ExpiraEm, string Finalidade);
