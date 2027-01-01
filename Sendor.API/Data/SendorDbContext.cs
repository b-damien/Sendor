using Microsoft.EntityFrameworkCore;
using Sendor.Api.Models;

namespace Sendor.Api.Data;

// Fonctionne avec EF Code qui permet de gérer la db avec C#
public class SendorDbContext(DbContextOptions<SendorDbContext> options) : DbContext(options)
{
    // Chaque DbSet est une table de la base de donnée
    public DbSet<User> Users => Set<User>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();

    // Règles sur les tables de la base de données 
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Email unique : deux comptes ne peuvent pas avoir exactement le même email.
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique();

        // Chaque conversation a deux participants (User1 et User2).
        // Une conversation à un seul User1 et un seul User2,
        // mais un utilisateur peut participer à plusieurs conversations.
        // Restrict : impossible de supprimer un utilisateur qui participe à une conversation.
        modelBuilder.Entity<Conversation>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.User1Id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Conversation>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.User2Id)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Message>()
            .HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Message>()
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.SenderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}