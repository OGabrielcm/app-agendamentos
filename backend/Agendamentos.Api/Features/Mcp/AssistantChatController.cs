using Agendamentos.Api.Accounts;
using Agendamentos.Api.Mcp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/assistente/conversa"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssistantChatController(AssistantChatService chat) : ControllerBase
{
    [HttpPost]
    public Task<AssistantChatReply> Post(AssistantChatInput input, CancellationToken ct) =>
        chat.ReplyAsync(PersonalExportCredential.FromPrincipal(User), input, ct);
}
