using InventoryManager.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManager.Controllers;

public class ChatRequest
{
    public string? Question { get; set; }
    public List<ChatTurn>? History { get; set; }
}

[Authorize]
public class ChatController : Controller
{
    private readonly AiChatService _chat;
    public ChatController(AiChatService chat) => _chat = chat;

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(30_000)]
    public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken ct)
    {
        var answer = await _chat.AskAsync(request?.Question, request?.History, ct);
        return Json(answer);
    }
}
