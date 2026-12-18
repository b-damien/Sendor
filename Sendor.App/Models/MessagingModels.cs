using CommunityToolkit.Mvvm.ComponentModel;

namespace Sendor.App.Models;

public record UserSession(int Id, string Email, string NameShown);
public record ContactItem(int Id, string Email, string NameShown)
{
    public string Label => $"{NameShown} ({Email})";
}

public partial class ConversationItem : ObservableObject
{
    public int Id { get; set; }
    public int OtherUserId { get; set; }
    public string ContactName { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string LastMessagePreview { get; set; } = string.Empty;
    public string DisplayTime { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    private int _unreadMessages;

    [ObservableProperty]
    private bool _isSelected;

    public bool HasUnread => UnreadMessages > 0;
}

public class MessageBubble
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
    public bool IsMine { get; set; }
}