using Microsoft.AspNetCore.SignalR;

namespace Sendor.Api.Hubs;

// task : travail en cours avec attente de résultat (async/await)
// Signal R est un servcie Real-Time
// Le client appelle ces méthodes à distance, par leur nom.
// L'envoi des messages se fait dans Program.cs (POST /api/messages), pas ici.
public class ChatHub : Hub
{
    // Ouverture d'une conversation : ce client recevra ses nouveaux messages en direct.
    public async Task JoinConversation(int conversationId)
    {
        string groupName = GetGroupName(conversationId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
    }

    // Changement de conversation : ce client ne reçoit plus les messages de l'ancienne.
    public async Task LeaveConversation(int conversationId)
    {
        string groupName = GetGroupName(conversationId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
    }

    public static string GetGroupName(int conversationId)
    {
        return $"conversation-{conversationId}";
    }
}