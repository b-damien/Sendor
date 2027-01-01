using CommunityToolkit.Mvvm.ComponentModel;

namespace Sendor.App.Models;

// Modèles de l'application : les données telles que l'écran les affiche.
// À ne pas confondre avec Entities.cs (API), qui décrit les tables de la base.

// L'utilisateur connecté.
public record UserSession(int Id, string Email, string NameShown);

// Un contact dans la liste déroulante.
public record ContactItem(int Id, string Email, string NameShown);

// Une conversation dans la liste de gauche.
// ObservableObject : permet de prévenir l'écran quand une valeur change.
// partial : le reste de la classe est généré par CommunityToolkit.Mvvm.
public partial class ConversationItem : ObservableObject
{
    public int Id { get; set; }
    // L'autre participant.
    public int OtherUserId { get; set; }
    public string ContactEmail { get; set; } = string.Empty;

    // [ObservableProperty] crée une propriété publique (_contactName devient ContactName)
    // et prévient l'écran à chaque changement.
    [ObservableProperty]
    private string _contactName = string.Empty;

    [ObservableProperty]
    private string _lastMessagePreview = string.Empty;

    [ObservableProperty]
    private string _displayTime = string.Empty;

    // Nombre de non-lus. Prévient aussi que HasUnread a changé.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread))]
    private int _unreadMessages;

    // Conversation ouverte : elle est surlignée dans la liste.
    [ObservableProperty]
    private bool _isSelected;

    // Affiche ou cache la pastille des non-lus.
    public bool HasUnread => UnreadMessages > 0;
}

// Une bulle de message. Elle ne change pas une fois affichée, donc pas besoin d'ObservableObject.
public class MessageBubble
{
    public int Id { get; set; }
    public string Content { get; set; } = string.Empty;
    // Heure déjà mise en forme, ex. "14:30".
    public string Time { get; set; } = string.Empty;
    // true : mon message, à droite. false : message reçu, à gauche.
    public bool IsMine { get; set; }
}