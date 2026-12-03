using Jhinuk.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Jhinuk.Infrastructure.Persistence.Configurations;

public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.ToTable("users");
        b.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        b.Property(x => x.PreferredLanguage).HasMaxLength(5);
        b.Property(x => x.AvatarUrl).HasMaxLength(500);
        b.Property(x => x.Bio).HasMaxLength(1000);
        b.Property(x => x.PhoneNumber).HasMaxLength(20);
        b.Property(x => x.UserType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Gender).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.PhoneNumber).IsUnique().HasFilter("phone_number IS NOT NULL");
        b.HasIndex(x => x.EmployeeCode).IsUnique().HasFilter("employee_code IS NOT NULL");
    }
}

public sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> b)
    {
        b.ToTable("roles");
        b.Property(x => x.Description).HasMaxLength(300);
    }
}

public sealed class IdentityTablesConfiguration :
    IEntityTypeConfiguration<IdentityUserRole<Guid>>, IEntityTypeConfiguration<IdentityUserClaim<Guid>>,
    IEntityTypeConfiguration<IdentityUserLogin<Guid>>, IEntityTypeConfiguration<IdentityRoleClaim<Guid>>,
    IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> b) => b.ToTable("user_roles");
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> b) => b.ToTable("user_claims");
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> b) => b.ToTable("user_logins");
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> b) => b.ToTable("role_claims");
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> b) => b.ToTable("user_tokens");
}

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>, IEntityTypeConfiguration<RolePermission>,
    IEntityTypeConfiguration<UserPermission>, IEntityTypeConfiguration<AppModule>
{
    public void Configure(EntityTypeBuilder<Permission> b)
    {
        b.Property(x => x.Code).HasMaxLength(100);
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Module).HasMaxLength(50);
        b.Property(x => x.Group).HasMaxLength(100);
        b.HasIndex(x => x.Code).IsUnique();
    }

    public void Configure(EntityTypeBuilder<RolePermission> b)
    {
        b.HasKey(x => new { x.RoleId, x.PermissionId });
        b.HasOne<ApplicationRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<UserPermission> b)
    {
        b.HasKey(x => new { x.UserId, x.PermissionId });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<AppModule> b)
    {
        b.ToTable("app_modules");
        b.Property(x => x.Code).HasMaxLength(50);
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.Icon).HasMaxLength(60);
        b.HasIndex(x => x.Code).IsUnique();
    }
}

public sealed class SessionConfiguration : IEntityTypeConfiguration<UserSession>, IEntityTypeConfiguration<RefreshToken>,
    IEntityTypeConfiguration<LoginHistory>, IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<UserSession> b)
    {
        b.Property(x => x.DeviceId).HasMaxLength(100);
        b.Property(x => x.DeviceName).HasMaxLength(150);
        b.Property(x => x.Platform).HasMaxLength(20);
        b.Property(x => x.Browser).HasMaxLength(60);
        b.Property(x => x.OperatingSystem).HasMaxLength(60);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.Location).HasMaxLength(150);
        b.Property(x => x.LoginMethod).HasMaxLength(30);
        b.Property(x => x.RevokedReason).HasMaxLength(60);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UserId, x.RevokedAt });
        b.HasIndex(x => x.LastSeenAt);
    }

    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.Property(x => x.TokenHash).HasMaxLength(128);
        b.Property(x => x.RevokedReason).HasMaxLength(60);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.SessionId);
        b.HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<LoginHistory> b)
    {
        b.ToTable("login_history");
        b.Property(x => x.Login).HasMaxLength(256);
        b.Property(x => x.FailureReason).HasMaxLength(60);
        b.Property(x => x.Method).HasMaxLength(30);
        b.Property(x => x.Platform).HasMaxLength(20);
        b.Property(x => x.DeviceName).HasMaxLength(150);
        b.Property(x => x.Browser).HasMaxLength(60);
        b.Property(x => x.OperatingSystem).HasMaxLength(60);
        b.Property(x => x.IpAddress).HasMaxLength(64);
        b.Property(x => x.Location).HasMaxLength(150);
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasIndex(x => x.CreatedAt);
    }

    public void Configure(EntityTypeBuilder<OtpCode> b)
    {
        b.Property(x => x.Destination).HasMaxLength(256);
        b.Property(x => x.CodeHash).HasMaxLength(128);
        b.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(30);
        b.HasIndex(x => new { x.Destination, x.Purpose, x.CreatedAt });
    }
}
