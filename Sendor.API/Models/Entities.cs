namespace Sendor.Api.Models;
// Contient les classes qui représentent les tables de la base de données.
// Modèle des données (une classe par table)
public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NameShown { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
}

public class Conversation
{
    public int Id { get; set; }
    public int User1Id { get; set; }
    public int User2Id { get; set; }
    public string LastMessagePreview { get; set; } = string.Empty;
    public DateTime LastMessageDate { get; set; } = DateTime.UtcNow;
}

public class Message
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public int SenderId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime SentDate { get; set; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
}