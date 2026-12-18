using System.Security.Claims;
using DoctorX.API.Services;
using DoctorX.Data.Context;
using DoctorX.Data.Entities;
using DoctorX.Shared.Constants;
using DoctorX.Shared.DTOs;
using DoctorX.Shared.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoctorX.API.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/chat")]
public sealed class ChatController : ControllerBase
{
    private readonly DoctorXDbContext _db;
    private readonly AiServiceClient _ai;

    public ChatController(DoctorXDbContext db, AiServiceClient ai)
    {
        _db = db;
        _ai = ai;
    }

    [HttpGet("conversations")]
    public async Task<ActionResult<IReadOnlyList<ConversationDto>>> GetMyConversations(CancellationToken ct)
    {
        var userId = GetUserId();
        var items = await _db.Conversations
            .Where(c => c.UserId == userId && !c.IsArchived)
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new ConversationDto(c.Id, c.Title, c.LanguageCode, c.CreatedAt, c.UpdatedAt))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("conversations")]
    public async Task<ActionResult<ConversationDto>> CreateConversation([FromBody] CreateConversationRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var conv = new ConversationEntity
        {
            UserId = userId,
            Title = string.IsNullOrWhiteSpace(request.Title) ? "Health Consultation" : request.Title.Trim(),
            LanguageCode = string.IsNullOrWhiteSpace(request.LanguageCode) ? "en" : request.LanguageCode.Trim().ToLowerInvariant()
        };
        _db.Conversations.Add(conv);
        await _db.SaveChangesAsync(ct);
        return Ok(new ConversationDto(conv.Id, conv.Title, conv.LanguageCode, conv.CreatedAt, conv.UpdatedAt));
    }

    [HttpGet("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<IReadOnlyList<ChatMessageDto>>> GetMessages(Guid conversationId, CancellationToken ct)
    {
        var userId = GetUserId();
        var owns = await _db.Conversations.AnyAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (!owns) return Forbid();

        var msgs = await _db.ChatMessages
            .Include(m => m.Citations)
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(ct);

        return Ok(msgs.Select(MapMessage).ToList());
    }

    [HttpPost("conversations/{conversationId:guid}/messages")]
    public async Task<ActionResult<ChatTurnResponse>> SendMessage(
        Guid conversationId,
        [FromBody] SendChatMessageRequest request,
        CancellationToken ct)
    {
        var userId = GetUserId();
        var conv = await _db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (conv is null) return NotFound();

        var lang = string.IsNullOrWhiteSpace(request.LanguageCode) ? conv.LanguageCode : request.LanguageCode.Trim().ToLowerInvariant();
        var userMsg = new ChatMessageEntity
        {
            ConversationId = conv.Id,
            Sender = "User",
            ContentProtected = request.Content.Trim(),
            LanguageCode = lang
        };
        _db.ChatMessages.Add(userMsg);

        // Mandatory immediate emergency red-flag check before AI call
        var redFlags = EmergencyGuidanceCatalog.DetectRedFlags(request.Content);
        ChatMessageEntity assistantMsg;
        bool aiConnected = true;

        if (redFlags.Count > 0)
        {
            var names = string.Join(", ", redFlags.Select(r => r.DefaultTitle));
            assistantMsg = new ChatMessageEntity
            {
                ConversationId = conv.Id,
                Sender = "Assistant",
                LanguageCode = lang,
                DetectedTopic = "Emergency Warning",
                UrgencyLevel = UrgencyLevel.Emergency,
                EmergencyTriggered = true,
                ContentProtected = $"EMERGENCY WARNING ({names}): Do not wait for AI analysis. Seek immediate emergency medical care at the nearest hospital or contact local emergency services right away."
            };
        }
        else
        {
            // Strictly filter retrieval to Approved, non-outdated document versions
            var approvedVersionIds = await _db.DocumentVersions
                .Where(v => v.ApprovalStatus == ApprovalStatus.Approved)
                .Select(v => v.Id)
                .ToListAsync(ct);

            var rag = await _ai.QueryRagAsync(request.Content, lang, approvedVersionIds, ct);
            aiConnected = rag.Connected;

            if (!rag.Connected)
            {
                assistantMsg = new ChatMessageEntity
                {
                    ConversationId = conv.Id,
                    Sender = "Assistant",
                    LanguageCode = lang,
                    UrgencyLevel = UrgencyLevel.NonEmergency,
                    ContentProtected = "The DOCTOR X AI & RAG service (DoctorX.AI) is currently unavailable. To keep you safe, I will not generate ungrounded medical advice. Please retry when the AI service is running or consult a qualified healthcare professional."
                };
            }
            else
            {
                assistantMsg = new ChatMessageEntity
                {
                    ConversationId = conv.Id,
                    Sender = "Assistant",
                    LanguageCode = lang,
                    DetectedTopic = rag.Topic,
                    UrgencyLevel = rag.Urgency,
                    EmergencyTriggered = rag.Emergency,
                    TranslationWarning = rag.TranslationWarning,
                    ContentProtected = rag.Answer
                };

                foreach (var cit in rag.Citations)
                {
                    assistantMsg.Citations.Add(new MessageCitationEntity
                    {
                        DocumentVersionId = cit.DocumentVersionId,
                        DocumentTitle = cit.DocumentTitle,
                        Institution = cit.Institution,
                        PublishedDateLabel = cit.PublishedDate,
                        SourceTier = cit.SourceTier,
                        Excerpt = cit.Excerpt,
                        IsOutdatedWarning = cit.IsOutdatedWarning
                    });
                }
            }
        }

        _db.ChatMessages.Add(assistantMsg);
        conv.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(new ChatTurnResponse(MapMessage(userMsg), MapMessage(assistantMsg), aiConnected));
    }

    [HttpDelete("conversations/{conversationId:guid}")]
    public async Task<IActionResult> DeleteConversation(Guid conversationId, CancellationToken ct)
    {
        var userId = GetUserId();
        var conv = await _db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (conv is null) return NotFound();

        _db.Conversations.Remove(conv);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> SubmitFeedback([FromBody] FeedbackRequest request, CancellationToken ct)
    {
        _db.UserFeedback.Add(new UserFeedbackEntity
        {
            UserId = GetUserId(),
            ChatMessageId = request.ChatMessageId,
            FeedbackType = request.FeedbackType,
            Comment = request.Comment
        });
        await _db.SaveChangesAsync(ct);
        return Ok();
    }

    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
    }

    private static ChatMessageDto MapMessage(ChatMessageEntity m) => new(
        m.Id,
        m.ConversationId,
        m.Sender,
        m.ContentProtected,
        m.LanguageCode,
        m.DetectedTopic,
        m.UrgencyLevel,
        m.EmergencyTriggered,
        m.TranslationWarning,
        m.Citations.Select(c => new CitationDto(
            c.DocumentVersionId, c.DocumentTitle, c.Institution, c.PublishedDateLabel, c.SourceTier, c.Excerpt, c.IsOutdatedWarning)).ToList(),
        m.CreatedAt);
}
