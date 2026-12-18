using System.Net.Http.Json;
using Sendor.App.Models;

namespace Sendor.App.Services;

public class SendorApiClient
{
    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://localhost:5180"),
        Timeout = TimeSpan.FromSeconds(5)
    };

    public async Task<UserSession?> LoginAsync(string email, string password)
    {
        var resp = await _http.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        if (!resp.IsSuccessStatusCode) return null;
        return await resp.Content.ReadFromJsonAsync<UserSession>();
    }

    public async Task<UserSession?> RegisterAsync(string email, string password, string? nameShown)
    {
        var resp = await _http.PostAsJsonAsync("/api/auth/register", new { Email = email, Password = password, NameShown = nameShown });
        if (!resp.IsSuccessStatusCode) return null;
        return await resp.Content.ReadFromJsonAsync<UserSession>();
    }

    public async Task<List<ContactItem>> GetContactsAsync(int currentUserId) =>
        await _http.GetFromJsonAsync<List<ContactItem>>($"/api/contacts?currentUserId={currentUserId}") ?? [];

    public async Task<List<ConversationDto>> GetConversationsAsync(int userId) =>
        await _http.GetFromJsonAsync<List<ConversationDto>>($"/api/conversations?userId={userId}") ?? [];

    public async Task<List<MessageDto>> GetMessagesAsync(int conversationId, int currentUserId) =>
        await _http.GetFromJsonAsync<List<MessageDto>>($"/api/conversations/{conversationId}/messages?currentUserId={currentUserId}") ?? [];

    public async Task<bool> SendMessageAsync(
        int senderId,
        int? conversationId,
        int? recipientId,
        string? recipientNameOrEmail,
        string content)
    {
        var resp = await _http.PostAsJsonAsync("/api/messages", new
        {
            SenderId = senderId,
            ConversationId = conversationId,
            RecipientId = recipientId,
            RecipientNameOrEmail = recipientNameOrEmail,
            Content = content
        });
        return resp.IsSuccessStatusCode;
    }

    public record ConversationDto(
        int Id,
        int OtherUserId,
        string ContactName,
        string ContactEmail,
        string LastMessagePreview,
        DateTime LastMessageDate,
        int UnreadMessages);

    public record MessageDto(
        int Id,
        int ConversationId,
        int SenderId,
        string Content,
        DateTime SentDate,
        bool IsRead);
}