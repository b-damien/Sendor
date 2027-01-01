using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Sendor.Api.Data;
using Sendor.Api.Hubs;
using Sendor.Api.Models;
using Sendor.Api.Services;

public partial class SendorApiProgram
{
    public static WebApplication CreateWebApplication(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
        // Le mode service Windows est géré par Sendor.ApiService, qui appelle cette méthode

        // Chemin du fichier .db : réglage DbPath, sinon à côté de l'exécutable
        string dbPath = builder.Configuration["DbPath"] ?? Path.Combine(AppContext.BaseDirectory, "sendor.db");
        builder.Services.AddDbContext<SendorDbContext>(
            (DbContextOptionsBuilder options) => options.UseSqlite($"Data Source={dbPath}"));
        builder.Services.AddSignalR();

        WebApplication app = builder.Build();

        app.MapHub<ChatHub>("/hubs/chat");

        // Au démarrage : crée la base et ses tables si besoin
        using (IServiceScope scope = app.Services.CreateScope())
        {
            // accès db
            SendorDbContext db = scope.ServiceProvider.GetRequiredService<SendorDbContext>();
            // créer la db si pas existante 
            db.Database.EnsureCreated();
        }

        // Auth : Connexion
        app.MapPost("/api/auth/login", async (LoginRequest req, SendorDbContext db) =>
        {
            string normalizedEmail = req.Email.Trim().ToLower();

            // Vérifie si l'utilisateur existe et si le mot de passe est correct
            User? user = await db.Users.FirstOrDefaultAsync(
                (User u) => u.Email.ToLower() == normalizedEmail);
            
            if (user is null || !PasswordService.VerifyPassword(req.Password, user.PasswordHash))
            {
                return Results.Unauthorized();
            }

            return Results.Ok(new UserDto(user.Id, user.Email, user.NameShown));
        });
        // Auth : Inscription

        app.MapPost("/api/auth/register", async (RegisterRequest req, SendorDbContext db) =>
        {
            string normalizedEmail = req.Email.Trim().ToLower();
            bool emailExists = await db.Users.AnyAsync(
                (User u) => u.Email.ToLower() == normalizedEmail);
            if (emailExists)
            {
                return Results.Conflict("Email is already in use.");
            }

            // Si le nom affiché n'est pas fourni, utilise la partie avant @ de l'email.
            string nameShown = string.IsNullOrWhiteSpace(req.NameShown)
                ? req.Email.Split('@')[0]
                : req.NameShown.Trim();

            // Crée un nouvel utilisateur avec le mot de passe hashé
            User user = new User
            {
                Email = req.Email.Trim(),
                NameShown = nameShown,
                PasswordHash = PasswordService.HashPassword(req.Password)
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();

            return Results.Ok(new UserDto(user.Id, user.Email, user.NameShown));
        });

        // Liste des users sans celui qu'on est
        app.MapGet("/api/contacts", async (int currentUserId, SendorDbContext db) =>
        {
            List<UserDto> contacts = await db.Users
                .Where((User u) => u.Id != currentUserId)
                .OrderBy((User u) => u.NameShown)
                .Select((User u) => new UserDto(u.Id, u.Email, u.NameShown))
                .ToListAsync();
            return Results.Ok(contacts);
        });

        // Conversation et messages non lus
        app.MapGet("/api/conversations", async (int userId, SendorDbContext db) =>
        {
            // Une seule requête SQL : chaque conversation, l'autre participant et le nombre de non-lus
            List<ConversationDto> result = await db.Conversations
                .Where((Conversation c) => c.User1Id == userId || c.User2Id == userId)
                .Join(
                    db.Users,
                    (Conversation c) => c.User1Id == userId ? c.User2Id : c.User1Id,
                    (User u) => u.Id,
                    (Conversation c, User u) => new { Conversation = c, Other = u })
                .OrderByDescending(x => x.Conversation.LastMessageDate)
                .Select(x => new ConversationDto(
                    x.Conversation.Id,
                    x.Other.Id,
                    x.Other.NameShown,
                    x.Other.Email,
                    x.Conversation.LastMessagePreview,
                    x.Conversation.LastMessageDate,
                    db.Messages.Count((Message m) =>
                        m.ConversationId == x.Conversation.Id && m.SenderId != userId && !m.IsRead)))
                .ToListAsync();

            return Results.Ok(result);
        });

        // Messages non lu 
        app.MapGet("/api/conversations/{conversationId:int}/messages", async (
            int conversationId,
            int currentUserId,
            SendorDbContext db) =>
        {
            List<Message> unreadMessages = await db.Messages
                .Where((Message m) => m.ConversationId == conversationId && m.SenderId != currentUserId && !m.IsRead)
                .ToListAsync();

            if (unreadMessages.Any())
            {
                foreach (Message m in unreadMessages)
                {
                    m.IsRead = true;
                }

                await db.SaveChangesAsync();
            }

            List<MessageDto> messages = await db.Messages
                .Where((Message m) => m.ConversationId == conversationId)
                .OrderBy((Message m) => m.SentDate)
                .Select((Message m) => new MessageDto(
                    m.Id, m.ConversationId, m.SenderId, m.Content, m.SentDate, m.IsRead))
                .ToListAsync();

            return Results.Ok(messages);
        });

        // Envoyer un msg
        app.MapPost("/api/messages", async (SendMessageRequest req, SendorDbContext db) =>
        {

            // msg vides 
            if (string.IsNullOrWhiteSpace(req.Content))
            {
                return Results.BadRequest("Message cannot be empty.");
            }

            // Vérifie si la conversation existe ou si elle doit être créée
            Conversation? conv = null;
            if (req.ConversationId.HasValue && req.ConversationId.Value > 0)
            {
                conv = await db.Conversations.FindAsync(req.ConversationId.Value);
            }

            if (conv is null)
            {
                User? recipient = null;
                if (req.RecipientId.HasValue)
                {
                    recipient = await db.Users.FindAsync(req.RecipientId.Value);
                }
                else if (!string.IsNullOrWhiteSpace(req.RecipientNameOrEmail))
                {
                    string term = req.RecipientNameOrEmail.Trim().ToLower();
                    recipient = await db.Users.FirstOrDefaultAsync(
                        (User u) => u.NameShown.ToLower() == term || u.Email.ToLower() == term);
                }

                if (recipient is null)
                {
                    return Results.NotFound("Registered user not found.");
                }

                conv = await db.Conversations.FirstOrDefaultAsync(
                    (Conversation c) => (c.User1Id == req.SenderId && c.User2Id == recipient.Id) ||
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

            // Crée un nouveau message et l'ajoute à la conversation
            Message msg = new Message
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

            // Notifie les clients connectés via SignalR
            MessageDto messageDto = new MessageDto(
                msg.Id,
                msg.ConversationId,
                msg.SenderId,
                msg.Content,
                msg.SentDate,
                msg.IsRead);

            IHubContext<ChatHub> hubContext = app.Services.GetRequiredService<IHubContext<ChatHub>>();
            await hubContext.Clients
                .Group(ChatHub.GetGroupName(msg.ConversationId))
                .SendAsync("ReceiveMessage", messageDto);

            return Results.Ok(messageDto);
        });

        return app;
    }

    public static void Main(string[] args)
    {
        WebApplication app = CreateWebApplication(args);
        app.Run("http://localhost:5180");
    }
}

// DTOs (Data Transfer Objects) entre app et serv
// Record class de transport de data immuable
public record LoginRequest(string Email, string Password);
public record RegisterRequest(string Email, string Password, string? NameShown);
public record UserDto(int Id, string Email, string NameShown);
public record ConversationDto(
    int Id,
    int OtherUserId,
    string ContactName,
    string ContactEmail,
    string LastMessagePreview,
    DateTime LastMessageDate,
    int UnreadMessages);
public record MessageDto(int Id, int ConversationId, int SenderId, string Content, DateTime SentDate, bool IsRead);
public record SendMessageRequest(
    int SenderId,
    int? ConversationId,
    int? RecipientId,
    string? RecipientNameOrEmail,
    string Content);