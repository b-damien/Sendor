using Microsoft.AspNetCore.SignalR;

namespace Sendor.Api.Hubs;

public class ChatHub : Hub
{
    public async Task JoinConversation(int conversationId)
    {
        string groupName = GetGroupName(conversationId);
        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
    }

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