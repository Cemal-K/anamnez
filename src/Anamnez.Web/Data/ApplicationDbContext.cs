using Anamnez.Web.Domain.Common;
using Anamnez.Web.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Anamnez.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Clinic> Clinics => Set<Clinic>();

    public DbSet<ServiceItem> ServiceItems => Set<ServiceItem>();

    public DbSet<Veterinarian> Veterinarians => Set<Veterinarian>();

    public DbSet<VeterinarianService> VeterinarianServices => Set<VeterinarianService>();

    public DbSet<VetAvailability> VetAvailabilities => Set<VetAvailability>();

    public DbSet<Pet> Pets => Set<Pet>();

    public DbSet<VaccinationRecord> VaccinationRecords => Set<VaccinationRecord>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(u => u.McpTokenHash)
                .IsUnique()
                .HasFilter("[McpTokenHash] IS NOT NULL");
        });

        builder.Entity<Clinic>(entity =>
        {
            entity.HasIndex(c => c.Name);
        });

        builder.Entity<ServiceItem>(entity =>
        {
            entity.Property(s => s.Price)
                .HasPrecision(DatabaseConstants.MoneyPrecision, DatabaseConstants.MoneyScale);

            entity.HasIndex(s => s.ClinicId);

            entity.HasOne(s => s.Clinic)
                .WithMany(c => c.Services)
                .HasForeignKey(s => s.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Veterinarian>(entity =>
        {
            entity.HasIndex(v => v.ClinicId);

            entity.HasIndex(v => v.UserId)
                .IsUnique()
                .HasFilter("[UserId] IS NOT NULL");

            entity.HasOne(v => v.Clinic)
                .WithMany(c => c.Veterinarians)
                .HasForeignKey(v => v.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(v => v.User)
                .WithOne(u => u.VeterinarianProfile)
                .HasForeignKey<Veterinarian>(v => v.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<VeterinarianService>(entity =>
        {
            entity.HasKey(vs => new { vs.VeterinarianId, vs.ServiceItemId });
            entity.HasIndex(vs => vs.ServiceItemId);

            entity.HasOne(vs => vs.Veterinarian)
                .WithMany(v => v.VeterinarianServices)
                .HasForeignKey(vs => vs.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(vs => vs.ServiceItem)
                .WithMany(s => s.VeterinarianServices)
                .HasForeignKey(vs => vs.ServiceItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VetAvailability>(entity =>
        {
            entity.HasIndex(va => new { va.VeterinarianId, va.DayOfWeek })
                .IsUnique();

            entity.HasOne(va => va.Veterinarian)
                .WithMany(v => v.Availabilities)
                .HasForeignKey(va => va.VeterinarianId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Pet>(entity =>
        {
            entity.Property(p => p.WeightKg).HasPrecision(6, 2);
            entity.HasIndex(p => p.OwnerId);
            entity.HasIndex(p => new { p.OwnerId, p.Name });

            entity.HasOne(p => p.Owner)
                .WithMany(u => u.Pets)
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<VaccinationRecord>(entity =>
        {
            entity.HasIndex(vr => vr.PetId);
            entity.HasIndex(vr => vr.VeterinarianId);
            entity.HasIndex(vr => vr.NextDueDate);

            entity.HasOne(vr => vr.Pet)
                .WithMany(p => p.VaccinationRecords)
                .HasForeignKey(vr => vr.PetId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(vr => vr.Veterinarian)
                .WithMany()
                .HasForeignKey(vr => vr.VeterinarianId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Appointment>(entity =>
        {
            entity.Property(a => a.Price)
                .HasPrecision(DatabaseConstants.MoneyPrecision, DatabaseConstants.MoneyScale);

            entity.HasIndex(a => a.ClinicId);
            entity.HasIndex(a => a.PetId);
            entity.HasIndex(a => a.ServiceItemId);
            entity.HasIndex(a => new { a.VeterinarianId, a.StartAt, a.EndAt });

            entity.HasOne(a => a.Clinic)
                .WithMany(c => c.Appointments)
                .HasForeignKey(a => a.ClinicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Pet)
                .WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PetId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Veterinarian)
                .WithMany(v => v.Appointments)
                .HasForeignKey(a => a.VeterinarianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.ServiceItem)
                .WithMany(s => s.Appointments)
                .HasForeignKey(a => a.ServiceItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override int SaveChanges()
    {
        ApplyAuditTimestamps();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyAuditTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added && entry.Entity.CreatedAtUtc == default)
            {
                entry.Entity.CreatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }
    }
}
