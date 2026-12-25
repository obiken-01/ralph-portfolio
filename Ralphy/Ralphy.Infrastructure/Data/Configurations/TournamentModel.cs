using Microsoft.EntityFrameworkCore;
using Ralphy.Domain.Entities.Tournaments;

namespace Ralphy.Infrastructure.Data.Configurations;

internal static class TournamentModel
{
    public static void ConfigureTournaments(this ModelBuilder modelBuilder, bool isPostgres)
    {
        modelBuilder.Entity<TournamentOrganizer>(entity =>
        {
            entity.ToTable("TournamentOrganizers");
            entity.Property(o => o.Name).HasMaxLength(100);
            entity.Property(o => o.Email).HasMaxLength(255);
            entity.HasIndex(o => o.Email).IsUnique();
        });

        modelBuilder.Entity<Tournament>(entity =>
        {
            entity.ToTable("Tournaments");
            entity.Property(t => t.Name).HasMaxLength(120);
            entity.Property(t => t.Venue).HasMaxLength(200);
            entity.Property(t => t.Slug).HasMaxLength(80);
            entity.HasIndex(t => t.Slug).IsUnique();

            // Removing an organizer must not take their tournaments with them.
            entity.HasOne(t => t.Organizer)
                .WithMany()
                .HasForeignKey(t => t.OrganizerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TournamentLogo>(entity =>
        {
            entity.ToTable("TournamentLogos");
            entity.Property(l => l.Name).HasMaxLength(100);
            entity.Property(l => l.Logo).HasMaxLength(500);
            entity.Property(l => l.PublicId).HasMaxLength(200);
            entity.HasIndex(l => new { l.TournamentId, l.Name }).IsUnique();
        });

        modelBuilder.Entity<Division>(entity =>
        {
            entity.ToTable("TournamentDivisions");
            entity.Property(d => d.Name).HasMaxLength(120);
            entity.Property(d => d.Scoring).HasMaxLength(40);

            // As for WorkItem: xmin on PostgreSQL, unmapped on the SQLite test database.
            if (isPostgres)
                entity.Property(d => d.RowVersion).IsRowVersion();
            else
                entity.Ignore(d => d.RowVersion);
        });

        modelBuilder.Entity<Entry>(entity =>
        {
            entity.ToTable("TournamentEntries");
            entity.Property(e => e.TeamName).HasMaxLength(80);
        });

        modelBuilder.Entity<Player>(entity =>
        {
            entity.ToTable("TournamentPlayers");
            entity.Property(p => p.Name).HasMaxLength(100);
            entity.Property(p => p.Municipality).HasMaxLength(100);
            entity.Property(p => p.Province).HasMaxLength(100);
            entity.Property(p => p.Club).HasMaxLength(100);

            // Splitting a random pair leaves its players in the division.
            entity.HasOne(p => p.Entry)
                .WithMany(e => e.Players)
                .HasForeignKey(p => p.EntryId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(p => p.SignUp)
                .WithMany(s => s.Players)
                .HasForeignKey(p => p.SignUpId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SignUp>(entity =>
        {
            entity.ToTable("TournamentSignUps");
            entity.Property(s => s.Code).HasMaxLength(40);
            entity.Property(s => s.TeamName).HasMaxLength(80);
            entity.HasIndex(s => s.Code).IsUnique();
        });

        modelBuilder.Entity<Scoresheet>(entity =>
        {
            entity.ToTable("TournamentScoresheets");
            entity.Property(s => s.Code).HasMaxLength(40);
            entity.Property(s => s.Players).HasMaxLength(100);
            entity.HasIndex(s => s.Code).IsUnique();
            entity.HasIndex(s => new { s.MatchId, s.LineNumber }).IsUnique();
        });

        modelBuilder.Entity<Match>(entity =>
        {
            entity.ToTable("TournamentMatches");
            entity.Property(m => m.LiveScore).HasMaxLength(100);
            entity.Property(m => m.Scores).HasMaxLength(100);
            entity.Property(m => m.HomeSource).HasMaxLength(10);
            entity.Property(m => m.AwaySource).HasMaxLength(10);

            entity.HasOne(m => m.HomeEntry).WithMany()
                .HasForeignKey(m => m.HomeEntryId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(m => m.AwayEntry).WithMany()
                .HasForeignKey(m => m.AwayEntryId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BattleLine>(entity =>
        {
            entity.ToTable("TournamentBattleLines");
            entity.Property(l => l.LiveScore).HasMaxLength(100);
            entity.Property(l => l.Scores).HasMaxLength(100);
            entity.HasIndex(l => new { l.MatchId, l.Number }).IsUnique();

            entity.HasOne(l => l.HomePlayer1).WithMany()
                .HasForeignKey(l => l.HomePlayer1Id).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(l => l.HomePlayer2).WithMany()
                .HasForeignKey(l => l.HomePlayer2Id).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(l => l.AwayPlayer1).WithMany()
                .HasForeignKey(l => l.AwayPlayer1Id).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(l => l.AwayPlayer2).WithMany()
                .HasForeignKey(l => l.AwayPlayer2Id).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
