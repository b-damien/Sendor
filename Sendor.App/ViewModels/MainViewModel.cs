using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sendor.App.Models;
using Sendor.App.Services;

namespace Sendor.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SendorApiClient _api = new();
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private CancellationTokenSource? _pollingCts;

    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private bool _isRegisterMode;
    [ObservableProperty] private string _emailInput = string.Empty;
    [ObservableProperty] private string _passwordInput = string.Empty;
    [ObservableProperty] private string _nameShownInput = string.Empty;
    [ObservableProperty] private string _loginError = string.Empty;
    [ObservableProperty] private bool _hasLoginError;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private UserSession? _currentUser;

    public ObservableCollection<ContactItem> RegisteredContacts { get; } = [];
    [ObservableProperty] private ContactItem? _selectedContactToSend;
    [ObservableProperty] private string _recipientInput = string.Empty;

    public ObservableCollection<ConversationItem> Conversations { get; } = [];
    [ObservableProperty] private ConversationItem? _activeConversation;

    public ObservableCollection<MessageBubble> ActiveMessages { get; } = [];
    [ObservableProperty] private string _newMessageText = string.Empty;

    [RelayCommand]
    private void SwitchToRegister()
    {
        IsRegisterMode = true;
        ClearError();
    }

    [RelayCommand]
    private void SwitchToLogin()
    {
        IsRegisterMode = false;
        ClearError();
    }

    private void ClearError()
    {
        LoginError = string.Empty;
        HasLoginError = false;
    }

    private void ShowError(string message)
    {
        LoginError = message;
        HasLoginError = true;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        ClearError();
        if (string.IsNullOrWhiteSpace(EmailInput) || string.IsNullOrWhiteSpace(PasswordInput))
        {
            ShowError("Please check your email and password.");
            return;
        }

        try
        {
            var user = await _api.LoginAsync(EmailInput, PasswordInput);
            if (user is null)
            {
                ShowError("Please check your email and password.");
                return;
            }
            await InitializeSessionAsync(user);
        }
        catch
        {
            ShowError("Please check your email and password.");
        }
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        ClearError();
        if (string.IsNullOrWhiteSpace(EmailInput) || string.IsNullOrWhiteSpace(PasswordInput))
        {
            ShowError("Please check your email and password.");
            return;
        }

        try
        {
            var user = await _api.RegisterAsync(EmailInput, PasswordInput, NameShownInput);
            if (user is null)
            {
                ShowError("Unable to create account.");
                return;
            }
            await InitializeSessionAsync(user);
        }
        catch
        {
            ShowError("Connection failed. Make sure the API service is running.");
        }
    }

    private async Task InitializeSessionAsync(UserSession user)
    {
        CurrentUser = user;
        IsLoggedIn = true;
        IsLoading = true;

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
                await Task.Delay(2500, token);
                if (!await _syncLock.WaitAsync(0, token))
                    continue;

                try
                {
                    await LoadContactsAndConversationsInternalAsync();
                    if (ActiveConversation is not null)
                        await LoadConversationMessagesInternalAsync(ActiveConversation.Id);
                }
                finally
                {
                    _syncLock.Release();
                }
            }
            catch (TaskCanceledException) { break; }
        }
    }

    public async Task LoadContactsAndConversationsAsync(bool silent = false)
    {
        if (CurrentUser is null) return;

        await _syncLock.WaitAsync();
        try
        {
            await LoadContactsAndConversationsInternalAsync();
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task LoadContactsAndConversationsInternalAsync()
    {
        if (CurrentUser is null) return;

        var contacts = await _api.GetContactsAsync(CurrentUser.Id);
        var convs = await _api.GetConversationsAsync(CurrentUser.Id);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            SyncContacts(contacts);
            SyncConversations(convs);
            IsEmpty = Conversations.Count == 0;
        });
    }

    private void SyncContacts(IEnumerable<ContactItem> contacts)
    {
        var contactList = contacts.ToList();
        var selectedId = SelectedContactToSend?.Id;

        for (int i = RegisteredContacts.Count - 1; i >= 0; i--)
        {
            if (!contactList.Any(c => c.Id == RegisteredContacts[i].Id))
                RegisteredContacts.RemoveAt(i);
        }

        foreach (var c in contactList)
        {
            var existing = RegisteredContacts.FirstOrDefault(x => x.Id == c.Id);
            if (existing is null)
            {
                RegisteredContacts.Add(c);
            }
            else if (existing.NameShown != c.NameShown)
            {
                var idx = RegisteredContacts.IndexOf(existing);
                RegisteredContacts[idx] = c;
            }
        }

        if (selectedId is not null)
        {
            SelectedContactToSend = RegisteredContacts.FirstOrDefault(c => c.Id == selectedId);
        }
    }

    private void SyncConversations(IEnumerable<SendorApiClient.ConversationDto> convs)
    {
        var sourceList = convs.ToList();
        var activeId = ActiveConversation?.Id;

        for (int i = Conversations.Count - 1; i >= 0; i--)
        {
            if (!sourceList.Any(x => x.Id == Conversations[i].Id))
            {
                Conversations.RemoveAt(i);
            }
        }

        ConversationItem? updatedActive = null;

        for (int targetIndex = 0; targetIndex < sourceList.Count; targetIndex++)
        {
            var item = sourceList[targetIndex];
            int itemId = item.Id;
            string contactName = item.ContactName;
            string contactEmail = item.ContactEmail;
            string lastMessagePreview = item.LastMessagePreview;
            string displayTime = item.LastMessageDate.ToLocalTime().ToString("HH:mm");
            int unreadCount = itemId == activeId ? 0 : item.UnreadMessages;
            bool isSelected = itemId == activeId;

            var existing = Conversations.FirstOrDefault(x => x.Id == itemId);
            if (existing is null)
            {
                var created = new ConversationItem
                {
                    Id = itemId,
                    OtherUserId = item.OtherUserId,
                    ContactName = contactName,
                    ContactEmail = contactEmail,
                    LastMessagePreview = lastMessagePreview,
                    DisplayTime = displayTime,
                    UnreadMessages = unreadCount,
                    IsSelected = isSelected
                };

                if (targetIndex <= Conversations.Count)
                    Conversations.Insert(targetIndex, created);
                else
                    Conversations.Add(created);

                if (isSelected)
                    updatedActive = created;
            }
            else
            {
                if (existing.ContactName != contactName) existing.ContactName = contactName;
                if (existing.ContactEmail != contactEmail) existing.ContactEmail = contactEmail;
                if (existing.LastMessagePreview != lastMessagePreview) existing.LastMessagePreview = lastMessagePreview;
                if (existing.DisplayTime != displayTime) existing.DisplayTime = displayTime;
                if (existing.UnreadMessages != unreadCount) existing.UnreadMessages = unreadCount;
                if (existing.IsSelected != isSelected) existing.IsSelected = isSelected;

                var currentIndex = Conversations.IndexOf(existing);
                if (currentIndex != targetIndex && targetIndex < Conversations.Count)
                {
                    Conversations.Move(currentIndex, targetIndex);
                }

                if (isSelected)
                    updatedActive = existing;
            }
        }

        if (activeId is not null && updatedActive is not null && !ReferenceEquals(ActiveConversation, updatedActive))
        {
            ActiveConversation = updatedActive;
        }
    }

    partial void OnSelectedContactToSendChanged(ContactItem? value)
    {
        if (value is null) return;

        RecipientInput = value.NameShown;

        var existing = Conversations.FirstOrDefault(c =>
            c.OtherUserId == value.Id ||
            c.ContactName.Equals(value.NameShown, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            _ = SelectConversationAsync(existing);
        }
        else
        {
            foreach (var c in Conversations)
                c.IsSelected = false;

            ActiveConversation = null;
            ActiveMessages.Clear();
        }
    }

    [RelayCommand]
    public async Task SelectConversationAsync(ConversationItem? conv)
    {
        if (conv is null) return;

        await _syncLock.WaitAsync();
        try
        {
            foreach (var c in Conversations) c.IsSelected = c.Id == conv.Id;
            conv.UnreadMessages = 0;
            ActiveConversation = conv;
            RecipientInput = conv.ContactName;

            await LoadConversationMessagesInternalAsync(conv.Id, resetList: true);
            await LoadContactsAndConversationsInternalAsync();
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task LoadConversationMessagesAsync(int conversationId, bool silent = false)
    {
        if (CurrentUser is null) return;

        await _syncLock.WaitAsync();
        try
        {
            await LoadConversationMessagesInternalAsync(conversationId);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task LoadConversationMessagesInternalAsync(int conversationId, bool resetList = false)
    {
        if (CurrentUser is null) return;
        var msgs = await _api.GetMessagesAsync(conversationId, CurrentUser.Id);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (resetList)
            {
                ActiveMessages.Clear();
            }

            foreach (var m in msgs)
            {
                if (ActiveMessages.Any(x => x.Id == m.Id))
                    continue;

                ActiveMessages.Add(new MessageBubble
                {
                    Id = m.Id,
                    Content = m.Content,
                    Time = m.SentDate.ToLocalTime().ToString("HH:mm"),
                    IsMine = m.SenderId == CurrentUser.Id
                });
            }
        });
    }

    [RelayCommand]
    private async Task SendMessageAsync()
    {
        if (CurrentUser is null || string.IsNullOrWhiteSpace(NewMessageText)) return;

        await _syncLock.WaitAsync();
        try
        {
            int? convId = ActiveConversation?.Id;
            int? recipientId = SelectedContactToSend?.Id ?? ActiveConversation?.OtherUserId;
            string? recipientNameOrEmail = string.IsNullOrWhiteSpace(RecipientInput)
                ? ActiveConversation?.ContactName
                : RecipientInput;

            var ok = await _api.SendMessageAsync(
                CurrentUser.Id,
                convId,
                recipientId,
                recipientNameOrEmail,
                NewMessageText);

            if (ok)
            {
                NewMessageText = string.Empty;

                await LoadContactsAndConversationsInternalAsync();

                var target = Conversations.FirstOrDefault(c =>
                    (recipientId.HasValue && c.OtherUserId == recipientId.Value) ||
                    (!string.IsNullOrWhiteSpace(recipientNameOrEmail) &&
                     (c.ContactName.Equals(recipientNameOrEmail, StringComparison.OrdinalIgnoreCase) ||
                      c.ContactEmail.Equals(recipientNameOrEmail, StringComparison.OrdinalIgnoreCase))));

                if (target is not null)
                {
                    foreach (var c in Conversations)
                        c.IsSelected = c.Id == target.Id;

                    target.UnreadMessages = 0;
                    ActiveConversation = target;
                    RecipientInput = target.ContactName;
                    await LoadConversationMessagesInternalAsync(target.Id, resetList: true);
                }
                else if (ActiveConversation is not null)
                {
                    await LoadConversationMessagesInternalAsync(ActiveConversation.Id);
                }
            }
        }
        finally
        {
            _syncLock.Release();
        }
    }
}