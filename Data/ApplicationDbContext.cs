using Microsoft.EntityFrameworkCore;
using ResidentPortal.Models;

namespace ResidentPortal.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Resident> Residents => Set<Resident>();

    public DbSet<ResidentFamilyMember> ResidentFamilyMembers => Set<ResidentFamilyMember>();
    public DbSet<ResidentDueBill> ResidentDueBills => Set<ResidentDueBill>();
    public DbSet<OperatorBillingProfile> OperatorBillingProfiles => Set<OperatorBillingProfile>();
    public DbSet<MaintenanceBill> MaintenanceBills => Set<MaintenanceBill>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    public DbSet<Receptionist> Receptionists => Set<Receptionist>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<VisitorRequest> VisitorRequests => Set<VisitorRequest>();

    public DbSet<VisitorPhoto> VisitorPhotos => Set<VisitorPhoto>();

    public DbSet<ComplaintCategory> ComplaintCategories => Set<ComplaintCategory>();

    public DbSet<Complaint> Complaints => Set<Complaint>();

    public DbSet<ComplaintHistory> ComplaintHistory => Set<ComplaintHistory>();

    public DbSet<ComplaintPhoto> ComplaintPhotos => Set<ComplaintPhoto>();

    public DbSet<SmtpSettings> SmtpSettings => Set<SmtpSettings>();

    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    public DbSet<PortalNotification> PortalNotifications => Set<PortalNotification>();

    public DbSet<GatePassRequest> GatePassRequests => Set<GatePassRequest>();

    public DbSet<PlazaUnit> PlazaUnits => Set<PlazaUnit>();
    public DbSet<PlazaTenant> PlazaTenants => Set<PlazaTenant>();
    public DbSet<PlazaLease> PlazaLeases => Set<PlazaLease>();
    public DbSet<RentCharge> RentCharges => Set<RentCharge>();
    public DbSet<RentPayment> RentPayments => Set<RentPayment>();
    public DbSet<SecurityDepositEntry> SecurityDepositEntries => Set<SecurityDepositEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Resident>(entity =>
        {
            entity.ToTable("Residents", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.ResidentName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
            entity.Property(e => e.CustomerId).HasColumnName("CustomerID").HasMaxLength(50).IsRequired();
            entity.Property(e => e.ResidentNo).HasMaxLength(50);
            entity.Property(e => e.PasswordHash).HasMaxLength(500).IsRequired();
            entity.HasIndex(e => e.ResidentNo).IsUnique().HasFilter("[ResidentNo] IS NOT NULL").HasDatabaseName("IX_Residents_ResidentNo");
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.Mobile).HasMaxLength(30);
            entity.Property(e => e.Mobile2).HasMaxLength(30);
            entity.Property(e => e.UnitNo).HasMaxLength(50);
            entity.Property(e => e.Street).HasMaxLength(150);
            entity.Property(e => e.Tower).HasMaxLength(50);
            entity.Property(e => e.PropertyZone).HasMaxLength(50);
            entity.Property(e => e.Floor).HasColumnName("Floor").HasMaxLength(20);
            entity.Property(e => e.Block).HasMaxLength(50);
            entity.Property(e => e.Occupancy).HasMaxLength(20).IsRequired().HasDefaultValue("Residing");
            entity.Property(e => e.ResidencyType).HasMaxLength(20).IsRequired().HasDefaultValue("Owner");
            entity.Property(e => e.MoveInDate).HasColumnType("date");
            entity.Property(e => e.OwnerName).HasMaxLength(150);
            entity.Property(e => e.OwnerContact).HasMaxLength(256);
            entity.Property(e => e.LeaseEndDate).HasColumnType("date");
            entity.Property(e => e.Status).HasColumnName("Status").HasMaxLength(30).HasDefaultValue("Active");
            entity.Property(e => e.FixedBillingAmount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.BillingStatus).HasMaxLength(20).IsRequired().HasDefaultValue(ResidentBillingStatuses.Active);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.MustChangePassword).HasDefaultValue(false);
            entity.Property(e => e.SecurityStamp).HasMaxLength(36);
            entity.Property(e => e.FailedLoginAttempts).HasDefaultValue(0);
            entity.Property(e => e.LockoutEndUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.CustomerId).IsUnique().HasDatabaseName("IX_Residents_CustomerID");
            entity.HasMany(e => e.VisitorRequests).WithOne(v => v.Resident).HasForeignKey(v => v.ResidentId);
            entity.HasMany(e => e.FamilyMembers).WithOne(m => m.Resident).HasForeignKey(m => m.ResidentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(e => e.DueBills).WithOne(b => b.Resident).HasForeignKey(b => b.ResidentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany<Complaint>().WithOne(c => c.Resident).HasForeignKey(c => c.ResidentId);
        });

        modelBuilder.Entity<ResidentFamilyMember>(entity =>
        {
            entity.ToTable("ResidentFamilyMembers", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Relationship).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Gender).HasMaxLength(20);
            entity.Property(e => e.DateOfBirth).HasColumnType("date");
            entity.Property(e => e.CNIC).HasMaxLength(30);
            entity.Property(e => e.Phone).HasMaxLength(30);
            entity.Property(e => e.CardNumber).HasMaxLength(50);
            entity.Property(e => e.CardIssuedAt).HasColumnType("date");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.ResidentId).HasDatabaseName("IX_ResidentFamilyMembers_ResidentId");
        });

        modelBuilder.Entity<ResidentDueBill>(entity =>
        {
            entity.ToTable("ResidentDueBills", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.BillName).HasMaxLength(50).IsRequired();
            entity.Property(e => e.BillAmount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.BillDiscount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.BillTotal).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired().HasDefaultValue(DueBillStatuses.Active);
            entity.Property(e => e.CreatedOn).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.CreatedBy).HasMaxLength(150);
            entity.Property(e => e.UpdatedOn).HasColumnType("datetime2");
            entity.Property(e => e.UpdatedBy).HasMaxLength(150);
            entity.HasIndex(e => new { e.ResidentId, e.BillName }).IsUnique().HasDatabaseName("UX_ResidentDueBills_Resident_BillName");
            entity.HasIndex(e => e.ResidentId).HasDatabaseName("IX_ResidentDueBills_ResidentId");
        });

        modelBuilder.Entity<MaintenanceBill>(entity =>
        {
            entity.ToTable("Bills", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).UseIdentityColumn();
            entity.Property(e => e.ResidentNo).HasMaxLength(50);
            entity.Property(e => e.BillMonth).HasColumnType("date");
            entity.Property(e => e.BillingYear).IsRequired();
            entity.Property(e => e.BillingMonthNumber).IsRequired();
            entity.Property(e => e.BillName).HasMaxLength(50).IsRequired().HasDefaultValue(DueBillNames.Maintenance);
            entity.Property(e => e.ReferenceNo).HasMaxLength(80).IsRequired();
            entity.Property(e => e.IssueDate).HasColumnType("date");
            entity.Property(e => e.DueDate).HasColumnType("date");
            entity.Property(e => e.Amount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Arrears).HasColumnType("decimal(12,2)");
            entity.Property(e => e.LateCharge).HasColumnType("decimal(12,2)");
            entity.Property(e => e.TotalWithinDue).HasColumnType("decimal(12,2)");
            entity.Property(e => e.TotalAfterDue).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired().HasDefaultValue(BillStatuses.Unpaid);
            entity.Property(e => e.PaidAmount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.PaidAt).HasColumnType("date");
            entity.Property(e => e.PaymentMethod).HasMaxLength(40);
            entity.Property(e => e.PaidRemarks).HasMaxLength(300);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.CreatedBy).HasMaxLength(150);
            entity.HasIndex(e => new { e.ResidentId, e.BillMonth, e.BillName }).IsUnique().HasDatabaseName("UX_Bills_Resident_Month_BillName");
            entity.HasIndex(e => e.ReferenceNo).IsUnique().HasDatabaseName("UX_Bills_ReferenceNo");
            entity.HasIndex(e => new { e.BillMonth, e.Status }).HasDatabaseName("IX_Bills_BillMonth");
            entity.HasIndex(e => e.DueBillId).HasDatabaseName("IX_Bills_DueBillId");
            entity.HasIndex(e => e.ResidentNo).HasDatabaseName("IX_Bills_ResidentNo");
            entity.HasIndex(e => new { e.BillingYear, e.BillingMonthNumber, e.Status }).HasDatabaseName("IX_Bills_Year_Month");
            entity.HasOne(e => e.Resident).WithMany().HasForeignKey(e => e.ResidentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ResidentDueBill>().WithMany().HasForeignKey(e => e.DueBillId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<OperatorBillingProfile>(entity =>
        {
            entity.ToTable("OperatorBillingProfile", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.BillingMonth).HasColumnType("date");
            entity.Property(e => e.IssueDate).HasColumnType("date");
            entity.Property(e => e.DueDate).HasColumnType("date");
            entity.Property(e => e.LateChargePercent).HasColumnType("decimal(5,2)");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.UpdatedBy).HasMaxLength(150);
        });

        modelBuilder.Entity<AdminUser>(entity =>
        {
            entity.ToTable("AdminUsers", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.MustChangePassword).HasDefaultValue(false);
            entity.Property(e => e.SecurityStamp).HasMaxLength(36);
            entity.Property(e => e.FailedLoginAttempts).HasDefaultValue(0);
            entity.Property(e => e.LockoutEndUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.Username).IsUnique();
        });

        modelBuilder.Entity<Receptionist>(entity =>
        {
            entity.ToTable("Receptionists", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
            entity.Property(e => e.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.MustChangePassword).HasDefaultValue(false);
            entity.Property(e => e.SecurityStamp).HasMaxLength(36);
            entity.Property(e => e.FailedLoginAttempts).HasDefaultValue(0);
            entity.Property(e => e.LockoutEndUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.Username).IsUnique();
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.RoleName).HasMaxLength(50).IsRequired();
            entity.HasIndex(e => e.RoleName).IsUnique();
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.UserType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Action).HasMaxLength(300).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.CreatedAt);
        });

        modelBuilder.Entity<VisitorRequest>(entity =>
        {
            entity.ToTable("VisitorRequests", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.VisitorName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Phone).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Purpose).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Duration).HasMaxLength(30).IsRequired();
            entity.Property(e => e.ArrivalDate).HasColumnType("date");
            entity.Property(e => e.NumberOfGuests).HasDefaultValue(1);
            entity.Property(e => e.CNIC).HasMaxLength(30);
            entity.Property(e => e.VehicleRegistrationNo).HasMaxLength(30);
            entity.Property(e => e.Status).HasColumnName("Status").HasMaxLength(30).HasDefaultValue(VisitorStatus.Pending);
            entity.Property(e => e.IsWalkIn).HasDefaultValue(false);
            entity.Property(e => e.CheckedInAt).HasColumnType("datetime2");
            entity.Property(e => e.CheckedOutAt).HasColumnType("datetime2");
            entity.Property(e => e.CheckedInByUserType).HasMaxLength(20);
            entity.Property(e => e.ApprovedAt).HasColumnType("datetime2");
            entity.Property(e => e.DeclinedAt).HasColumnType("datetime2");
            entity.Property(e => e.DeclineReason).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.ResidentId);
            entity.HasIndex(e => e.ArrivalDate);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasMany<VisitorPhoto>().WithOne(p => p.VisitorRequest).HasForeignKey(p => p.VisitorRequestId);
        });

        modelBuilder.Entity<VisitorPhoto>(entity =>
        {
            entity.ToTable("VisitorPhotos", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Kind).HasMaxLength(20).IsRequired();
            entity.Property(e => e.FilePath).HasMaxLength(80).IsRequired();
            entity.Property(e => e.ContentType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.CapturedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.VisitorRequestId);
            entity.HasIndex(e => e.CapturedAtUtc);
        });

        modelBuilder.Entity<ComplaintCategory>(entity =>
        {
            entity.ToTable("ComplaintCategories", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.SortOrder).HasDefaultValue(0);
            entity.Property(e => e.CreatedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.Name).IsUnique();
        });

        modelBuilder.Entity<Complaint>(entity =>
        {
            entity.ToTable("Complaints", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Priority).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.PreferredVisitTime).HasMaxLength(200);
            entity.Property(e => e.Projects).HasMaxLength(1000);
            entity.Property(e => e.Status).HasColumnName("Status").HasMaxLength(30).HasDefaultValue(ComplaintStatus.Initiated);
            entity.Property(e => e.DeclineReason).HasMaxLength(500);
            entity.Property(e => e.WorkerName).HasMaxLength(150);
            entity.Property(e => e.WorkerPhone).HasMaxLength(30);
            entity.Property(e => e.AssignedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.ResolvedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.ClosedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.SlaDueAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.UpdatedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(e => e.ChargeAmount).HasColumnType("decimal(12,2)");
            entity.HasOne(e => e.Category).WithMany(c => c.Complaints).HasForeignKey(e => e.CategoryId);
            entity.HasOne<MaintenanceBill>().WithMany().HasForeignKey(e => e.ServiceChargesBillId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(e => e.ResidentId);
            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAtUtc);
            entity.HasIndex(e => new { e.ResidentId, e.ChargeBillingYear, e.ChargeBillingMonth })
                .HasDatabaseName("IX_Complaints_ServiceChargesPending")
                .HasFilter("[ChargeAmount] IS NOT NULL AND [ChargeAmount] > 0 AND [ServiceChargesBillId] IS NULL");
        });

        modelBuilder.Entity<ComplaintHistory>(entity =>
        {
            entity.ToTable("ComplaintHistory", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.ActorUserType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.ActorDisplayName).HasMaxLength(150);
            entity.Property(e => e.FromStatus).HasMaxLength(30);
            entity.Property(e => e.ToStatus).HasMaxLength(30);
            entity.Property(e => e.Note).HasMaxLength(1000);
            entity.Property(e => e.CreatedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(e => e.Complaint).WithMany(c => c.History).HasForeignKey(e => e.ComplaintId);
            entity.HasIndex(e => e.ComplaintId);
        });

        modelBuilder.Entity<ComplaintPhoto>(entity =>
        {
            entity.ToTable("ComplaintPhotos", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.FilePath).HasMaxLength(80).IsRequired();
            entity.Property(e => e.ContentType).HasMaxLength(50).IsRequired();
            entity.Property(e => e.UploadedByUserType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.CapturedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasOne(e => e.Complaint).WithMany(c => c.Photos).HasForeignKey(e => e.ComplaintId);
            entity.HasIndex(e => e.ComplaintId);
        });

        modelBuilder.Entity<SmtpSettings>(entity =>
        {
            entity.ToTable("SmtpSettings", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Host).HasMaxLength(256);
            entity.Property(e => e.Port).HasDefaultValue(587);
            entity.Property(e => e.UseSsl).HasDefaultValue(true);
            entity.Property(e => e.Username).HasMaxLength(256);
            entity.Property(e => e.PasswordProtected).HasMaxLength(2000);
            entity.Property(e => e.FromEmail).HasMaxLength(256);
            entity.Property(e => e.FromName).HasMaxLength(150);
            entity.Property(e => e.EmailNotificationsEnabled).HasDefaultValue(false);
            entity.Property(e => e.UpdatedAtUtc).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        });

        modelBuilder.Entity<AppSetting>(entity =>
        {
            entity.ToTable("AppSettings", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.SettingKey).HasMaxLength(100).IsRequired();
            entity.Property(e => e.SettingValue).HasMaxLength(500).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(500);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(e => e.SettingKey).IsUnique();
        });

        modelBuilder.Entity<PortalNotification>(entity =>
        {
            entity.ToTable("PortalNotifications", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Body).HasMaxLength(4000).IsRequired();
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            entity.Property(e => e.PublishedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.ExpiresAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.CreatedBy).HasMaxLength(150);
            entity.HasIndex(e => new { e.IsActive, e.PublishedAtUtc }).HasDatabaseName("IX_PortalNotifications_Published");
        });

        modelBuilder.Entity<GatePassRequest>(entity =>
        {
            entity.ToTable("GatePassRequests", "dbo");
            entity.HasKey(e => e.Uid);
            entity.Property(e => e.Uid).HasColumnName("uid").UseIdentityColumn();
            entity.Property(e => e.Purpose).HasMaxLength(500).IsRequired();
            entity.Property(e => e.VehicleRegistrationNo).HasMaxLength(50);
            entity.Property(e => e.ValidFromDate).HasColumnType("date");
            entity.Property(e => e.ValidToDate).HasColumnType("date");
            entity.Property(e => e.NumberOfPersons).HasDefaultValue(1);
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired().HasDefaultValue(GatePassStatuses.Pending);
            entity.Property(e => e.ResidentNotes).HasMaxLength(1000);
            entity.Property(e => e.StaffNotes).HasMaxLength(1000);
            entity.Property(e => e.DeclineReason).HasMaxLength(500);
            entity.Property(e => e.PassCode).HasMaxLength(30);
            entity.Property(e => e.CreatedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.UpdatedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.ReviewedAtUtc).HasColumnType("datetime2");
            entity.Property(e => e.ReviewedBy).HasMaxLength(150);
            entity.Property(e => e.CreatedBy).HasMaxLength(150);
            entity.HasOne(e => e.Resident).WithMany().HasForeignKey(e => e.ResidentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.ResidentId, e.CreatedAtUtc }).HasDatabaseName("IX_GatePassRequests_ResidentId");
            entity.HasIndex(e => new { e.Status, e.ValidFromDate }).HasDatabaseName("IX_GatePassRequests_Status");
        });

        modelBuilder.Entity<PlazaUnit>(entity =>
        {
            entity.ToTable("PlazaUnits", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UnitCode).HasMaxLength(40).IsRequired();
            entity.Property(e => e.PropertyZone).HasMaxLength(50);
            entity.Property(e => e.Floor).HasMaxLength(20);
            entity.Property(e => e.Block).HasMaxLength(50);
            entity.Property(e => e.UnitNo).HasMaxLength(50).IsRequired();
            entity.Property(e => e.UnitType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.AreaSqFt).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Status).HasMaxLength(30).IsRequired();
            entity.Property(e => e.OwnerName).HasMaxLength(150);
            entity.Property(e => e.OwnerContact).HasMaxLength(50);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(e => e.UnitCode).IsUnique();
        });

        modelBuilder.Entity<PlazaTenant>(entity =>
        {
            entity.ToTable("PlazaTenants", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.TenantCode).HasMaxLength(40).IsRequired();
            entity.Property(e => e.Kind).HasMaxLength(20).IsRequired();
            entity.Property(e => e.DisplayName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.BusinessName).HasMaxLength(150);
            entity.Property(e => e.ContactName).HasMaxLength(150);
            entity.Property(e => e.IdentityNo).HasMaxLength(50);
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.Mobile).HasMaxLength(30);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(e => e.TenantCode).IsUnique();
            entity.HasOne(e => e.Resident).WithMany().HasForeignKey(e => e.ResidentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlazaLease>(entity =>
        {
            entity.ToTable("PlazaLeases", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.StartDate).HasColumnType("date");
            entity.Property(e => e.EndDate).HasColumnType("date");
            entity.Property(e => e.MonthlyRent).HasColumnType("decimal(12,2)");
            entity.Property(e => e.SecurityDepositAmount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.Property(e => e.EndedAt).HasColumnType("datetime2");
            entity.HasOne(e => e.Unit).WithMany(u => u.Leases).HasForeignKey(e => e.UnitId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Tenant).WithMany(t => t.Leases).HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RentCharge>(entity =>
        {
            entity.ToTable("RentCharges", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ChargeMonth).HasColumnType("date");
            entity.Property(e => e.ReferenceNo).HasMaxLength(40).IsRequired();
            entity.Property(e => e.RentAmount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.LateFee).HasColumnType("decimal(12,2)");
            entity.Property(e => e.TotalDue).HasColumnType("decimal(12,2)");
            entity.Property(e => e.AmountPaid).HasColumnType("decimal(12,2)");
            entity.Property(e => e.Balance).HasColumnType("decimal(12,2)");
            entity.Property(e => e.DueDate).HasColumnType("date");
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(e => new { e.LeaseId, e.ChargeMonth }).IsUnique();
            entity.HasIndex(e => e.ReferenceNo).IsUnique();
            entity.HasOne(e => e.Lease).WithMany(l => l.Charges).HasForeignKey(e => e.LeaseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Unit).WithMany().HasForeignKey(e => e.UnitId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Tenant).WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RentPayment>(entity =>
        {
            entity.ToTable("RentPayments", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ReceiptNo).HasMaxLength(40).IsRequired();
            entity.Property(e => e.Amount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.PaidAt).HasColumnType("date");
            entity.Property(e => e.PaymentMethod).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Remarks).HasMaxLength(300);
            entity.Property(e => e.CollectedBy).HasMaxLength(150);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.HasOne(e => e.Charge).WithMany(c => c.Payments).HasForeignKey(e => e.ChargeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Tenant).WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SecurityDepositEntry>(entity =>
        {
            entity.ToTable("SecurityDepositEntries", "dbo");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EntryType).HasMaxLength(20).IsRequired();
            entity.Property(e => e.Amount).HasColumnType("decimal(12,2)");
            entity.Property(e => e.EntryDate).HasColumnType("date");
            entity.Property(e => e.PaymentMethod).HasMaxLength(30);
            entity.Property(e => e.Remarks).HasMaxLength(300);
            entity.Property(e => e.RecordedBy).HasMaxLength(150);
            entity.Property(e => e.CreatedAt).HasColumnType("datetime2");
            entity.HasOne(e => e.Lease).WithMany(l => l.DepositEntries).HasForeignKey(e => e.LeaseId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
