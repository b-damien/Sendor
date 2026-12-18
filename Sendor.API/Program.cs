using Microsoft.EntityFrameworkCore;
using Sendor.Api.Data;
using Sendor.Api.Models;
using Sendor.Api.Services;

public partial class SendorApiProgram
{
    public static WebApplication CreateWebApplication(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Host.UseWindowsService();

        var dbPath = Path.Combine(AppContext.BaseDirectory, "sendor.db");
        builder.Services.AddDbContext<SendorDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SendorDbContext>();
            db.Database.EnsureCreated();
        }

        // 1. Authentication (Login / Register)
        app.MapPost("/api/auth/login", async (LoginRequest req, SendorDbContext db) =>
        {
            var normalizedEmail = req.Email.Trim().ToLower();
            var user = await db.Users.FirstOrDefaultAsync(u =>
                u.Email.ToLower() == normalizedEmail);

            if (user is null || !PasswordService.VerifyPassword(req.Password, user.PasswordHash))
                return Results.Unauthorized();

            return Results.Ok(new UserDto(user.Id, user.Email, user.NameShown));
        });

        app.MapPost("/api/auth/register", async (RegisterRequest req, SendorDbContext db) =>
        {
            var normalizedEmail = req.Email.Trim().ToLower();
            if (await db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail))
                return Results.Conflict("Email is already in use.");

            var nameShown = string.IsNullOrWhiteSpace(req.NameShown)
                ? req.Email.Split('@')[0]
                : req.NameShown.Trim();

            var user = new User
            {
                Email = req.Email.Trim(),
                NameShown = nameShown,
                PasswordHash = PasswordService.HashPassword(req.Password)
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Ok(new UserDto(user.Id, user.Email, user.NameShown));
        });

        // 2. Registered contacts list
        app.MapGet("/api/contacts", async (int currentUserId, SendorDbContext db) =>
        {
            var contacts = await db.Users
                .Where(u => u.Id != currentUserId)
                .OrderBy(u => u.NameShown)
                .Select(u => new UserDto(u.Id, u.Email, u.NameShown))
                .ToListAsync();
            return Results.Ok(contacts);
        });

        // 3. Conversations + unread message count
        app.MapGet("/api/conversations", async (int userId, SendorDbContext db) =>
        {
            var convs = await db.Conversations
                .Where(c => c.User1Id == userId || c.User2Id == userId)
                .OrderByDescending(c => c.LastMessageDate)
                .ToListAsync();

            var result = new List<ConversationDto>();
            foreach (var c in convs)
            {
                var otherId = c.User1Id == userId ? c.User2Id : c.User1Id;
                var other = await db.Users.FindAsync(otherId);
                var unread = await db.Messages.CountAsync(m =>
                    m.ConversationId == c.Id && m.SenderId != userId && !m.IsRead);

                result.Add(new ConversationDto(
                    c.Id,
                    otherId,
                    other?.NameShown ?? "Contact",
                    other?.Email ?? string.Empty,
                    c.LastMessagePreview,
                    c.LastMessageDate,
                    unread));
            }
            return Results.Ok(result);
        });

        // 4. Messages in a conversation + mark incoming messages as read
        app.MapGet("/api/conversations/{conversationId:int}/messages", async (int conversationId, int currentUserId, SendorDbContext db) =>
        {
            var unreadMessages = await db.Messages
                .Where(m => m.ConversationId == conversationId && m.SenderId != currentUserId && !m.IsRead)
                .ToListAsync();

            if (unreadMessages.Count > 0)
            {
                foreach (var m in unreadMessages) m.IsRead = true;
                await db.SaveChangesAsync();
            }

            var messages = await db.Messages
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.SentDate)
                .Select(m => new MessageDto(m.Id, m.ConversationId, m.SenderId, m.Content, m.SentDate, m.IsRead))
                .ToListAsync();

            return Results.Ok(messages);
        });

        // 5. Send a message (by conversationId OR by recipientId / name / email)
        app.MapPost("/api/messages", async (SendMessageRequest req, SendorDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(req.Content))
                return Results.BadRequest("Message cannot be empty.");

            Conversation? conv = null;
            if (req.ConversationId.HasValue && req.ConversationId.Value > 0)
            {
                conv = await db.Conversations.FindAsync(req.ConversationId.Value);
            }

            if (conv is null)
            {
                User? recipient = null;
                if (req.RecipientId.HasValue)
                    recipient = await db.Users.FindAsync(req.RecipientId.Value);
                else if (!string.IsNullOrWhiteSpace(req.RecipientNameOrEmail))
                {
                    var term = req.RecipientNameOrEmail.Trim().ToLower();
                    recipient = await db.Users.FirstOrDefaultAsync(u =>
                        u.NameShown.ToLower() == term || u.Email.ToLower() == term);
                }

                if (recipient is null)
                    return Results.NotFound("Registered user not found.");

                conv = await db.Conversations.FirstOrDefaultAsync(c =>
                    (c.User1Id == req.SenderId && c.User2Id == recipient.Id) ||
                    (c.User1Id == recipient.Id && c.User2Id == req.SenderId));

                if (conv is null)
                {
                    conv = new Conversation
                    {
                        User1Id = req.SenderId,
                        User2Id = recipient.Id,
                        LastMessagePreview = req.Content.Trim(),
                        LastMessageDate = DateTime.UtcNow
                    };
                    db.Conversations.Add(conv);
                    await db.SaveChangesAsync();
                }
            }

            var msg = new Message
            {
                ConversationId = conv.Id,
                SenderId = req.SenderId,
                Content = req.Content.Trim(),
                SentDate = DateTime.UtcNow,
                IsRead = false
            };

            conv.LastMessagePreview = msg.Content;
            conv.LastMessageDate = msg.SentDate;

            db.Messages.Add(msg);
            await db.SaveChangesAsync();

            return Results.Ok(new MessageDto(msg.Id, msg.ConversationId, msg.SenderId, msg.Content, msg.SentDate, msg.IsRead));
        });

        return app;
    }

    public static void Main(string[] args)
    {
        var app = CreateWebApplication(args);
        app.Run("http://localhost:5180");
    }
}

public record LoginRequest(string Email, string Password);
public record RegisterRequest(string Email, string Password, string? NameShown);
public record UserDto(int Id, string Email, string NameShown);
public record ConversationDto(int Id, int OtherUserId, string ContactName, string ContactEmail, string LastMessagePreview, DateTime LastMessageDate, int UnreadMessages);
public record MessageDto(int Id, int ConversationId, int SenderId, string Content, DateTime SentDate, bool IsRead);
public record SendMessageRequest(int SenderId, int? ConversationId, int? RecipientId, string? RecipientNameOrEmail, string Content);