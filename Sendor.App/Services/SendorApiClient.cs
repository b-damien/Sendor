using System.Net;
using System.Net.Http.Json;
using Sendor.App.Models;

namespace Sendor.App.Services;

// État du serveur, affiché en haut de l'écran.
public enum ServiceConnectionStatus
{
    Unknown,
    Online,
    Offline
}

// Payload : les données envoyées au serveur, converties en JSON.
public record LoginPayload(string Email, string Password);
public record RegisterPayload(string Email, string Password, string? NameShown);
public record SendMessagePayload(
    int SenderId,
    int? ConversationId,
    int? RecipientId,
    string? RecipientNameOrEmail,
    string Content);

// Chaque méthode attrape les erreurs réseau et renvoie null, false ou une liste vide au lieu de planter.
public class SendorApiClient
{
    // Un seul HttpClient, réutilisé pour toutes les requêtes. Abandonne après 5 secondes sans réponse.
    private readonly HttpClient _http = new HttpClient
    {
        BaseAddress = new Uri("http://localhost:5180"),
        Timeout = TimeSpan.FromSeconds(5)
    };

    // Vérifie que le serveur répond, avec une requête simple.
    public async Task<ServiceConnectionStatus> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage resp = await _http.GetAsync("/api/contacts?currentUserId=0", cancellationToken);
            if (resp.IsSuccessStatusCode || resp.StatusCode == HttpStatusCode.BadRequest)
            {
                return ServiceConnectionStatus.Online;
            }

            return ServiceConnectionStatus.Offline;
        }
        // Serveur injoignable.
        catch (HttpRequestException)
        {
            return ServiceConnectionStatus.Offline;
        }
        // Délai de 5 secondes dépassé.
        catch (TaskCanceledException)
        {
            return ServiceConnectionStatus.Offline;
        }
    }

    // Connexion. Renvoie l'utilisateur, ou null si c'est refusé ou si le serveur ne répond pas.
    public async Task<UserSession?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        try
        {
            LoginPayload payload = new LoginPayload(email, password);
            using HttpResponseMessage resp = await _http.PostAsJsonAsync("/api/auth/login", payload, cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            UserSession? session = await resp.Content.ReadFromJsonAsync<UserSession>(cancellationToken);
            return session;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }

    // Inscription. Même principe que LoginAsync.
    public async Task<UserSession?> RegisterAsync(
        string email,
        string password,
        string? nameShown,
        CancellationToken cancellationToken = default)
    {
        try
        {
            RegisterPayload payload = new RegisterPayload(email, password, nameShown);
            using HttpResponseMessage resp = await _http.PostAsJsonAsync(
                "/api/auth/register",
                payload,
                cancellationToken);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            UserSession? session = await resp.Content.ReadFromJsonAsync<UserSession>(cancellationToken);
            return session;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }

    // Tous les comptes, sauf le mien.
    public async Task<List<ContactItem>> GetContactsAsync(
        int currentUserId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<ContactItem>? contacts = await _http.GetFromJsonAsync<List<ContactItem>>(
                $"/api/contacts?currentUserId={currentUserId}",
                cancellationToken);
            return contacts ?? new List<ContactItem>();
        }
        catch (HttpRequestException)
        {
            return new List<ContactItem>();
        }
        catch (TaskCanceledException)
        {
            return new List<ContactItem>();
        }
    }

    // Mes conversations, avec l'aperçu et le nombre de non-lus.
    public async Task<List<ConversationDto>> GetConversationsAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<ConversationDto>? conversations = await _http.GetFromJsonAsync<List<ConversationDto>>(
                $"/api/conversations?userId={userId}",
                cancellationToken);
            return conversations ?? new List<ConversationDto>();
        }
        catch (HttpRequestException)
        {
            return new List<ConversationDto>();
        }
        catch (TaskCanceledException)
        {
            return new List<ConversationDto>();
        }
    }

    // Les messages d'une conversation. Le serveur les marque aussi comme lus.
    public async Task<List<MessageDto>> GetMessagesAsync(
        int conversationId,
        int currentUserId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            List<MessageDto>? messages = await _http.GetFromJsonAsync<List<MessageDto>>(
                $"/api/conversations/{conversationId}/messages?currentUserId={currentUserId}",
                cancellationToken);
            return messages ?? new List<MessageDto>();
        }
        catch (HttpRequestException)
        {
            return new List<MessageDto>();
        }
        catch (TaskCanceledException)
        {
            return new List<MessageDto>();
        }
    }

    // Envoie un message. Renvoie true si le serveur l'a accepté.
    public async Task<bool> SendMessageAsync(
        int senderId,
        int? conversationId,
        int? recipientId,
        string? recipientNameOrEmail,
        string content,
        CancellationToken cancellationToken = default)
    {
        try
        {
            SendMessagePayload payload = new SendMessagePayload(
                senderId,
                conversationId,
                recipientId,
                recipientNameOrEmail,
                content);

            using HttpResponseMessage resp = await _http.PostAsJsonAsync("/api/messages", payload, cancellationToken);
            return resp.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    // DTO les données reçues du serveur. 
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