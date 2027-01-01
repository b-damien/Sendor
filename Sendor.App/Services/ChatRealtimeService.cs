using Microsoft.AspNetCore.SignalR.Client;

namespace Sendor.App.Services;

public class ChatRealtimeService : IAsyncDisposable
{
    private readonly string _hubUrl;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
    private HubConnection? _connection;
    private int? _joinedConversationId;

    public event Action<SendorApiClient.MessageDto>? MessageReceived;

    public ChatRealtimeService(string baseUrl = "http://localhost:5180")
    {
        _hubUrl = $"{baseUrl.TrimEnd('/')}/hubs/chat";
    }

    public async Task ConnectAndJoinAsync(int conversationId)
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is null)
            {
                _connection = new HubConnectionBuilder()
                    .WithUrl(_hubUrl)
                    .WithAutomaticReconnect()
                    .Build();

                _connection.On<SendorApiClient.MessageDto>(
                    "ReceiveMessage",
                    (SendorApiClient.MessageDto message) =>
                    {
                        MessageReceived?.Invoke(message);
                    });

                _connection.Reconnected += OnReconnectedAsync;
            }

            if (_connection.State == HubConnectionState.Disconnected)
            {
                // Nouvelle connexion : le serveur ne nous a plus dans aucun groupe.
                _joinedConversationId = null;
                await _connection.StartAsync();
            }

            if (_connection.State == HubConnectionState.Connected)
            {
                if (_joinedConversationId.HasValue && _joinedConversationId.Value != conversationId)
                {
                    await _connection.InvokeAsync("LeaveConversation", _joinedConversationId.Value);
                }

                if (_joinedConversationId != conversationId)
                {
                    await _connection.InvokeAsync("JoinConversation", conversationId);
                    _joinedConversationId = conversationId;
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public bool IsJoined(int conversationId) =>
        _connection?.State == HubConnectionState.Connected && _joinedConversationId == conversationId;

    // Après une reconnexion, le ConnectionId a changé : il faut rejoindre le groupe à nouveau.
    private async Task OnReconnectedAsync(string? connectionId)
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is null || !_joinedConversationId.HasValue) return;

            int conversationId = _joinedConversationId.Value;
            _joinedConversationId = null;
            await _connection.InvokeAsync("JoinConversation", conversationId);
            _joinedConversationId = conversationId;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task LeaveCurrentConversationAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is not null &&
                _connection.State == HubConnectionState.Connected &&
                _joinedConversationId.HasValue)
            {
                await _connection.InvokeAsync("LeaveConversation", _joinedConversationId.Value);
                _joinedConversationId = null;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is not null)
            {
                await _connection.DisposeAsync();
                _connection = null;
                _joinedConversationId = null;
            }
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}