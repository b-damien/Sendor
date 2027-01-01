using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sendor.App.Models;
using Sendor.App.Services;

namespace Sendor.App.ViewModels;

public partial class MainViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SendorApiClient _api;
    private readonly ChatRealtimeService _realtime;
    private readonly SemaphoreSlim _syncLock = new SemaphoreSlim(1, 1);
    private CancellationTokenSource? _pollingCts;

    public AuthViewModel Auth { get; }

    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private UserSession? _currentUser;
    [ObservableProperty] private ServiceConnectionStatus _serviceStatus = ServiceConnectionStatus.Unknown;
    [ObservableProperty] private string _serviceStatusMessage = "Service non vérifié";

    public ObservableCollection<ContactItem> RegisteredContacts { get; } = new ObservableCollection<ContactItem>();
    [ObservableProperty] private ContactItem? _selectedContactToSend;
    [ObservableProperty] private string _recipientInput = string.Empty;

    public ObservableCollection<ConversationItem> Conversations { get; } = new ObservableCollection<ConversationItem>();
    [ObservableProperty] private ConversationItem? _activeConversation;

    public ObservableCollection<MessageBubble> ActiveMessages { get; } = new ObservableCollection<MessageBubble>();
    [ObservableProperty] private string _newMessageText = string.Empty;

    public MainViewModel(SendorApiClient api, ChatRealtimeService realtime)
    {
        _api = api;
        _realtime = realtime;
        Auth = new AuthViewModel(_api, () => ServiceStatus, RefreshServiceStatusAsync, InitializeSessionAsync);
        _realtime.MessageReceived += OnRealtimeMessageReceived;
    }

    [RelayCommand]
    public async Task RefreshServiceStatusAsync()
    {
        ServiceConnectionStatus status = await _api.CheckHealthAsync();
        if (status == ServiceStatus) return;

        ServiceStatus = status;
        ServiceStatusMessage = status == ServiceConnectionStatus.Online
            ? "Service SendorApi actif"
            : "Service SendorApi hors ligne";
    }

    private async Task InitializeSessionAsync(UserSession user)
    {
        CurrentUser = user;
        IsLoggedIn = true;
        IsLoading = true;
        await RefreshServiceStatusAsync();
        await LoadContactsAndConversationsAsync();
        IsLoading = false;

        _pollingCts?.Cancel();
        _pollingCts = new CancellationTokenSource();
        _ = RefreshLoopAsync(_pollingCts.Token);
    }

    private async Task RefreshLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && IsLoggedIn)
        {
            try
            {
                await Task.Delay(4000, token);
                await RefreshServiceStatusAsync();
                if (!await _syncLock.WaitAsync(0, token)) continue;

                try
                {
                    await LoadContactsAndConversationsInternalAsync();
                    if (ActiveConversation is not null)
                        await LoadMessagesInternalAsync(ActiveConversation.Id, resetList: false);
                }
                finally { _syncLock.Release(); }

                // Rétablit le temps réel s'il a été perdu (coupure longue, service redémarré).
                if (ActiveConversation is not null &&
                    ServiceStatus == ServiceConnectionStatus.Online &&
                    !_realtime.IsJoined(ActiveConversation.Id))
                {
                    await ConnectRealtimeSafeAsync(ActiveConversation.Id);
                }
            }
            catch (TaskCanceledException) { break; }
        }
    }

    public async Task LoadContactsAndConversationsAsync()
    {
        if (CurrentUser is null) return;
        await _syncLock.WaitAsync();
        try { await LoadContactsAndConversationsInternalAsync(); }
        finally { _syncLock.Release(); }
    }

    private async Task LoadContactsAndConversationsInternalAsync()
    {
        if (CurrentUser is null) return;
        List<ContactItem> contacts = await _api.GetContactsAsync(CurrentUser.Id);
        List<SendorApiClient.ConversationDto> convs = await _api.GetConversationsAsync(CurrentUser.Id);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            SyncContacts(contacts);
            SyncConversations(convs);
            IsEmpty = Conversations.Count == 0;
        });
    }

    private void SyncContacts(List<ContactItem> contacts)
    {
        int? selectedId = SelectedContactToSend?.Id;
        HashSet<int> incomingIds = contacts.Select((ContactItem c) => c.Id).ToHashSet();

        for (int i = RegisteredContacts.Count - 1; i >= 0; i--)
        {
            if (!incomingIds.Contains(RegisteredContacts[i].Id))
                RegisteredContacts.RemoveAt(i);
        }

        for (int i = 0; i < contacts.Count; i++)
        {
            ContactItem incoming = contacts[i];
            ContactItem? existing = RegisteredContacts.FirstOrDefault((ContactItem c) => c.Id == incoming.Id);
            if (existing is null)
            {
                RegisteredContacts.Insert(Math.Min(i, RegisteredContacts.Count), incoming);
            }
            else
            {
                int currentIndex = RegisteredContacts.IndexOf(existing);
                int targetIndex = Math.Min(i, RegisteredContacts.Count - 1);
                if (currentIndex >= 0 && currentIndex != targetIndex)
                {
                    RegisteredContacts.Move(currentIndex, targetIndex);
                }
                int finalIndex = RegisteredContacts.IndexOf(existing);
                if (finalIndex >= 0 && RegisteredContacts[finalIndex] != incoming)
                {
                    RegisteredContacts[finalIndex] = incoming;
                }
            }
        }

        if (selectedId is not null)
            SelectedContactToSend = RegisteredContacts.FirstOrDefault((ContactItem c) => c.Id == selectedId);
    }

    private void SyncConversations(List<SendorApiClient.ConversationDto> convs)
    {
        int? activeId = ActiveConversation?.Id;
        HashSet<int> incomingIds = convs.Select((SendorApiClient.ConversationDto x) => x.Id).ToHashSet();

        for (int i = Conversations.Count - 1; i >= 0; i--)
        {
            if (!incomingIds.Contains(Conversations[i].Id))
                Conversations.RemoveAt(i);
        }

        for (int i = 0; i < convs.Count; i++)
        {
            SendorApiClient.ConversationDto item = convs[i];
            bool isSelected = item.Id == activeId;
            string formattedTime = item.LastMessageDate.ToLocalTime().ToString("HH:mm");
            int unread = isSelected ? 0 : item.UnreadMessages;

            ConversationItem? existing = Conversations.FirstOrDefault((ConversationItem c) => c.Id == item.Id);
            if (existing is null)
            {
                ConversationItem created = new ConversationItem
                {
                    Id = item.Id,
                    OtherUserId = item.OtherUserId,
                    ContactName = item.ContactName,
                    ContactEmail = item.ContactEmail,
                    LastMessagePreview = item.LastMessagePreview,
                    DisplayTime = formattedTime,
                    UnreadMessages = unread,
                    IsSelected = isSelected
                };
                int insertIndex = Math.Min(i, Conversations.Count);
                Conversations.Insert(insertIndex, created);
                if (isSelected) ActiveConversation = created;
            }
            else
            {
                existing.ContactName = item.ContactName;
                existing.ContactEmail = item.ContactEmail;
                if (existing.LastMessagePreview != item.LastMessagePreview)
                    existing.LastMessagePreview = item.LastMessagePreview;
                if (existing.DisplayTime != formattedTime)
                    existing.DisplayTime = formattedTime;
                if (existing.UnreadMessages != unread)
                    existing.UnreadMessages = unread;
                if (existing.IsSelected != isSelected)
                    existing.IsSelected = isSelected;

                int currentIndex = Conversations.IndexOf(existing);
                int targetIndex = Math.Min(i, Conversations.Count - 1);
                if (currentIndex != targetIndex && currentIndex >= 0)
                    Conversations.Move(currentIndex, targetIndex);

                if (isSelected) ActiveConversation = existing;
            }
        }
    }

    partial void OnSelectedContactToSendChanged(ContactItem? value)
    {
        if (value is null || ActiveConversation?.OtherUserId == value.Id) return;
        RecipientInput = value.NameShown;

        // Recherche par Id : deux contacts peuvent porter le même nom.
        ConversationItem? existing = Conversations.FirstOrDefault((ConversationItem c) => c.OtherUserId == value.Id);

        if (existing is not null) { _ = SelectConversationAsync(existing); return; }

        foreach (ConversationItem c in Conversations) c.IsSelected = false;
        ActiveConversation = null;
        ActiveMessages.Clear();
        _ = _realtime.LeaveCurrentConversationAsync();
    }

    [RelayCommand]
    public async Task SelectConversationAsync(ConversationItem? conv)
    {
        if (conv is null) return;
        await _syncLock.WaitAsync();
        try { await ActivateConversationLockedAsync(conv); }
        finally { _syncLock.Release(); }
        await ConnectRealtimeSafeAsync(conv.Id);
    }

    private async Task ActivateConversationLockedAsync(ConversationItem conv)
    {
        bool sameConversation = ActiveConversation?.Id == conv.Id;
        foreach (ConversationItem c in Conversations) c.IsSelected = c.Id == conv.Id;
        conv.UnreadMessages = 0;
        ActiveConversation = conv;
        RecipientInput = conv.ContactName;
        SelectedContactToSend = RegisteredContacts.FirstOrDefault((ContactItem c) => c.Id == conv.OtherUserId);
        await LoadMessagesInternalAsync(conv.Id, resetList: !sameConversation);
    }

    private async Task LoadMessagesInternalAsync(int conversationId, bool resetList = false)
    {
        if (CurrentUser is null) return;
        List<SendorApiClient.MessageDto> msgs = await _api.GetMessagesAsync(conversationId, CurrentUser.Id);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (resetList) ActiveMessages.Clear();
            foreach (SendorApiClient.MessageDto m in msgs)
            {
                if (!ActiveMessages.Any((MessageBubble x) => x.Id == m.Id))
                    ActiveMessages.Add(ToBubble(m, CurrentUser.Id));
            }
        });
    }

    private void OnRealtimeMessageReceived(SendorApiClient.MessageDto message)
    {
        if (CurrentUser is null) return;
        int currentUserId = CurrentUser.Id;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            string formattedTime = message.SentDate.ToLocalTime().ToString("HH:mm");
            bool isActive = ActiveConversation is not null && ActiveConversation.Id == message.ConversationId;

            if (isActive && !ActiveMessages.Any((MessageBubble x) => x.Id == message.Id))
            {
                ActiveMessages.Add(ToBubble(message, currentUserId));
            }

            ConversationItem? conv = Conversations.FirstOrDefault(
                (ConversationItem c) => c.Id == message.ConversationId);
            if (conv is not null)
            {
                conv.LastMessagePreview = message.Content;
                conv.DisplayTime = formattedTime;
                if (!isActive && message.SenderId != currentUserId)
                {
                    conv.UnreadMessages += 1;
                }

                int currentIndex = Conversations.IndexOf(conv);
                if (currentIndex > 0)
                {
                    Conversations.Move(currentIndex, 0);
                }
            }
        });
    }

    private static MessageBubble ToBubble(SendorApiClient.MessageDto dto, int currentUserId) => new MessageBubble
    {
        Id = dto.Id,
        Content = dto.Content,
        Time = dto.SentDate.ToLocalTime().ToString("HH:mm"),
        IsMine = dto.SenderId == currentUserId
    };

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (CurrentUser is null || string.IsNullOrWhiteSpace(NewMessageText)) return;
        await _syncLock.WaitAsync();
        int? connectedId = null;

        try
        {
            // Le destinataire saisi est prioritaire : la conversation ouverte ne sert que s'il lui correspond.
            string typed = RecipientInput?.Trim() ?? string.Empty;
            bool toActive = ActiveConversation is not null &&
                MatchesRecipient(typed, ActiveConversation.ContactName, ActiveConversation.ContactEmail);
            bool toSelected = !toActive && SelectedContactToSend is not null &&
                MatchesRecipient(typed, SelectedContactToSend.NameShown, SelectedContactToSend.Email);

            int? convId = toActive ? ActiveConversation!.Id : null;
            int? recipientId = toActive ? ActiveConversation!.OtherUserId
                : toSelected ? SelectedContactToSend!.Id
                : null;
            string? recipientNameOrEmail = typed.Length == 0 ? null : typed;

            bool ok = await _api.SendMessageAsync(
                CurrentUser.Id, convId, recipientId, recipientNameOrEmail, NewMessageText);
            if (!ok)
            {
                await RefreshServiceStatusAsync();
                if (ServiceStatus == ServiceConnectionStatus.Online)
                    ServiceStatusMessage = "Message non envoyé : vérifiez le destinataire";
                return;
            }

            NewMessageText = string.Empty;
            await LoadContactsAndConversationsInternalAsync();

            ConversationItem? target = Conversations.FirstOrDefault((ConversationItem c) =>
                recipientId.HasValue
                    ? c.OtherUserId == recipientId.Value
                    : MatchesRecipient(typed, c.ContactName, c.ContactEmail));

            if (target is not null)
            {
                await ActivateConversationLockedAsync(target);
                connectedId = target.Id;
            }
            else if (ActiveConversation is not null)
            {
                await LoadMessagesInternalAsync(ActiveConversation.Id, resetList: false);
            }
        }
        finally { _syncLock.Release(); }

        if (connectedId.HasValue) await ConnectRealtimeSafeAsync(connectedId.Value);
    }

    // Champ vide = pas de destinataire saisi, donc on garde celui proposé.
    private static bool MatchesRecipient(string typed, string name, string email) =>
        typed.Length == 0 ||
        name.Equals(typed, StringComparison.OrdinalIgnoreCase) ||
        email.Equals(typed, StringComparison.OrdinalIgnoreCase);

    private async Task ConnectRealtimeSafeAsync(int conversationId)
    {
        try
        {
            await _realtime.ConnectAndJoinAsync(conversationId);
            if (ServiceStatus == ServiceConnectionStatus.Online)
            {
                ServiceStatusMessage = "Service SendorApi actif (temps réel connecté)";
            }
        }
        catch (Exception ex)
        {
            ServiceStatusMessage = $"Repli HTTP ({ex.Message})";
        }
    }

    public async ValueTask DisposeAsync()
    {
        _pollingCts?.Cancel();
        _pollingCts?.Dispose();
        _realtime.MessageReceived -= OnRealtimeMessageReceived;
        await _realtime.DisposeAsync();
        _syncLock.Dispose();
    }
}