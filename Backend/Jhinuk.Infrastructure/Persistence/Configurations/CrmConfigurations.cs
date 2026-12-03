using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jhinuk.Infrastructure.Persistence.Configurations;

public sealed class LeadStatusConfiguration : IEntityTypeConfiguration<LeadStatus>, IEntityTypeConfiguration<LeadSource>
{
    public void Configure(EntityTypeBuilder<LeadStatus> b)
    {
        b.ToTable("lead_statuses");
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(60);
        b.Property(x => x.NameBn).HasMaxLength(60);
        b.Property(x => x.Color).HasMaxLength(7);
        b.HasIndex(x => x.Code).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }

    public void Configure(EntityTypeBuilder<LeadSource> b)
    {
        b.ToTable("lead_sources");
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(60);
        b.Property(x => x.Icon).HasMaxLength(60);
        b.Property(x => x.Color).HasMaxLength(7);
        b.HasIndex(x => x.Code).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }
}

public sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> b)
    {
        b.Ignore(x => x.DomainEvents);
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.BusinessName).HasMaxLength(200);
        b.Property(x => x.PageUrl).HasMaxLength(1000);
        b.Property(x => x.PageUrlNormalized).HasMaxLength(1000);
        b.Property(x => x.Website).HasMaxLength(500);
        b.Property(x => x.Phone).HasMaxLength(40);
        b.Property(x => x.PhoneNormalized).HasMaxLength(40);
        b.Property(x => x.AlternatePhone).HasMaxLength(40);
        b.Property(x => x.WhatsApp).HasMaxLength(40);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.EmailNormalized).HasMaxLength(256);
        b.Property(x => x.City).HasMaxLength(100);
        b.Property(x => x.Category).HasMaxLength(150);
        b.Property(x => x.Notes).HasMaxLength(4000);
        b.Property(x => x.SourceDetail).HasMaxLength(300);
        b.Property(x => x.ExternalId).HasMaxLength(200);
        b.Property(x => x.Rating).HasPrecision(3, 1);
        b.Property(x => x.RawData).HasColumnType("jsonb");
        b.Property(x => x.Tags).HasColumnType("text[]");

        b.HasOne(x => x.Status).WithMany().HasForeignKey(x => x.StatusId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.SetNull);
        b.HasMany(x => x.Activities).WithOne().HasForeignKey(a => a.LeadId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.FollowUps).WithOne(f => f.Lead).HasForeignKey(f => f.LeadId).OnDelete(DeleteBehavior.Cascade);

        b.HasIndex(x => new { x.AssignedToId, x.StatusId }).HasFilter("is_deleted = false");
        b.HasIndex(x => x.PhoneNormalized).HasFilter("is_deleted = false");
        b.HasIndex(x => x.PageUrlNormalized).HasFilter("is_deleted = false");
        b.HasIndex(x => x.EmailNormalized).HasFilter("is_deleted = false");
        b.HasIndex(x => x.NextFollowUpAt).HasFilter("is_deleted = false");
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => x.ImportJobId);
        b.HasIndex(x => x.Tags).HasMethod("gin");
    }
}

public sealed class LeadActivityConfiguration : IEntityTypeConfiguration<LeadActivity>
{
    public void Configure(EntityTypeBuilder<LeadActivity> b)
    {
        b.Ignore(x => x.DomainEvents);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Direction).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Notes).HasMaxLength(4000);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.LeadId, x.OccurredAt });
        b.HasIndex(x => new { x.UserId, x.OccurredAt });
    }
}

public sealed class FollowUpConfiguration : IEntityTypeConfiguration<FollowUp>
{
    public void Configure(EntityTypeBuilder<FollowUp> b)
    {
        b.Ignore(x => x.DomainEvents);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Location).HasMaxLength(300);
        b.Property(x => x.MeetingLink).HasMaxLength(500);
        b.Property(x => x.Notes).HasMaxLength(2000);
        b.Property(x => x.Outcome).HasMaxLength(2000);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AssignedToId, x.StartAt });
        b.HasIndex(x => new { x.Status, x.StartAt });
    }
}

public sealed class LeadImportJobConfiguration : IEntityTypeConfiguration<LeadImportJob>
{
    public void Configure(EntityTypeBuilder<LeadImportJob> b)
    {
        b.ToTable("lead_import_jobs");
        b.Ignore(x => x.DomainEvents);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Preset).HasMaxLength(40);
        b.Property(x => x.ActorId).HasMaxLength(150);
        b.Property(x => x.RunId).HasMaxLength(100);
        b.Property(x => x.DatasetId).HasMaxLength(100);
        b.Property(x => x.FileName).HasMaxLength(260);
        b.Property(x => x.Error).HasMaxLength(1000);
        b.Property(x => x.Tags).HasColumnType("text[]");
        b.HasIndex(x => x.Status);
    }
}

public sealed class PlatformConfiguration : IEntityTypeConfiguration<AuditLog>, IEntityTypeConfiguration<AppSetting>,
    IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Action).HasMaxLength(100);
        b.Property(x => x.EntityType).HasMaxLength(100);
        b.Property(x => x.EntityId).HasMaxLength(64);
        b.Property(x => x.Summary).HasMaxLength(1000);
        b.Property(x => x.Changes).HasColumnType("jsonb");
        b.Property(x => x.UserEmail).HasMaxLength(256);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.CorrelationId).HasMaxLength(64);
        b.HasIndex(x => x.CreatedAt);
        b.HasIndex(x => new { x.EntityType, x.EntityId });
    }

    public void Configure(EntityTypeBuilder<AppSetting> b)
    {
        b.ToTable("app_settings");
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(50);
        b.Property(x => x.Value).HasColumnType("jsonb");
    }

    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Body).HasMaxLength(1000);
        b.Property(x => x.Link).HasMaxLength(300);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UserId, x.ReadAt, x.CreatedAt });
    }
}
