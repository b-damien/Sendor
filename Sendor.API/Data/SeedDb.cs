using Microsoft.EntityFrameworkCore;
using Sendor.Api.Models;

namespace Sendor.Api.Data;

public static class SeedDb
{
    public static async Task SeedAsync(SendorDbContext db, Func<string, string> hashPassword)
    {
        bool hasUsers = await db.Users.AnyAsync();
        if (hasUsers)
        {
            return;
        }

        User alice = new User
        {
            Email = "alice@sendor.local",
            NameShown = "Alice",
            PasswordHash = hashPassword("Password123!")
        };

        User bob = new User
        {
            Email = "bob@sendor.local",
            NameShown = "Bob",
            PasswordHash = hashPassword("Password123!")
        };

        db.Users.AddRange(alice, bob);
        await db.SaveChangesAsync();

        Conversation conversation = new Conversation
        {
            User1Id = alice.Id,
            User2Id = bob.Id,
            LastMessagePreview = "Salut Bob !",
            LastMessageDate = DateTime.UtcNow
        };

        db.Conversations.Add(conversation);
        await db.SaveChangesAsync();

        Message initialMessage = new Message
        {
            ConversationId = conversation.Id,
            SenderId = alice.Id,
            Content = "Salut Bob !",
            SentDate = DateTime.UtcNow,
            IsRead = false
        };

        db.Messages.Add(initialMessage);
        await db.SaveChangesAsync();
    }
}