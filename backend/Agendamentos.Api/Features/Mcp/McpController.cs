using System.Text.Json;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Mcp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/mcp"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class McpController(McpServer server) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Post([FromBody] JsonElement request, CancellationToken ct)
    {
        var response = await server.HandleAsync(PersonalExportCredential.FromPrincipal(User), request, ct);
        return response is null ? Accepted() : Content(response.ToJsonString(), "application/json");
    }
}
