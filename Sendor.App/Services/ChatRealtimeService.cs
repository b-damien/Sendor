using Microsoft.AspNetCore.SignalR.Client;

namespace Sendor.App.Services;

// Reçoit les messages en direct avec SignalR.
// IAsyncDisposable permet de fermer la connexion proprement avec DisposeAsync.
public class ChatRealtimeService : IAsyncDisposable
{
    private readonly string _hubUrl;
    // Laisse passer une seule opération à la fois, pour éviter les conflits de connexion.
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
    private HubConnection? _connection;
    // Conversation dont on reçoit les messages en direct.
    private int? _joinedConversationId;

    // Événement qui prévient les abonnés (MainViewModel) qu'un message est arrivé.
    public event Action<SendorApiClient.MessageDto>? MessageReceived;

    public ChatRealtimeService(string baseUrl = "http://localhost:5180")
    {
        _hubUrl = $"{baseUrl.TrimEnd('/')}/hubs/chat";
    }

    // Se connecte si besoin, quitte l'ancienne conversation et rejoint la nouvelle.
    public async Task ConnectAndJoinAsync(int conversationId)
    {
        await _gate.WaitAsync();
        try
        {
            if (_connection is null)
            {
                // Prépare la connexion, avec reconnexion automatique en cas de coupure.
                _connection = new HubConnectionBuilder()
                    .WithUrl(_hubUrl)
                    .WithAutomaticReconnect()
                    .Build();

                // Ce code s'exécute à chaque "ReceiveMessage" envoyé par le serveur.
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
                // Après une reconnexion, le ConnectionId a changé, rejoindre le groupe à nouveau.
                _joinedConversationId = null;
                await _connection.StartAsync();
            }

            if (_connection.State == HubConnectionState.Connected)
            {
                if (_joinedConversationId.HasValue && _joinedConversationId.Value != conversationId)
                {
                    // InvokeAsync appelle une méthode du ChatHub à distance, par son nom.
                    await _connection.InvokeAsync("LeaveConversation", _joinedConversationId.Value);
                }

                if (_joinedConversationId != conversationId)
                {
                    await _connection.InvokeAsync("JoinConversation", conversationId);
                    _joinedConversationId = conversationId;
                }
            }
        }
        // Eviter que le verrou resterait bloqué pour toujours.
        finally
        {
            _gate.Release();
        }
    }

    // true si on est connecté et dans le groupe de cette conversation.
    public bool IsJoined(int conversationId) =>
        _connection?.State == HubConnectionState.Connected && _joinedConversationId == conversationId;

    // Après une reconnexion, le ConnectionId a changé, on doit a nouvau rejoindre le grp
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

    // Quitte la conversation, par exemple quand on choisit un contact sans conversation.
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

    // Ferme la connexion et libère les ressources, à la fermeture de la page.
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