using System;
using System.Collections.Generic;
using ContactTogetherApi.Models;
using Microsoft.EntityFrameworkCore;

namespace ContactTogetherApi.Data;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<TblAccount> TblAccounts { get; set; }

    public virtual DbSet<TblAccountDetail> TblAccountDetails { get; set; }

    public virtual DbSet<TblAccountType> TblAccountTypes { get; set; }

    public virtual DbSet<TblActivity> TblActivities { get; set; }

    public virtual DbSet<TblArea> TblAreas { get; set; }

    public virtual DbSet<TblAreaImportFromUat> TblAreaImportFromUats { get; set; }

    public virtual DbSet<TblAttachment> TblAttachments { get; set; }

    public virtual DbSet<TblBroadcast> TblBroadcasts { get; set; }

    public virtual DbSet<TblBroadcastGroup> TblBroadcastGroups { get; set; }

    public virtual DbSet<TblCategory> TblCategories { get; set; }

    public virtual DbSet<TblChannel> TblChannels { get; set; }

    public virtual DbSet<TblContact> TblContacts { get; set; }

    public virtual DbSet<TblDistrict> TblDistricts { get; set; }

    public virtual DbSet<TblEmployee> TblEmployees { get; set; }

    public virtual DbSet<TblEmployeeGroup> TblEmployeeGroups { get; set; }

    public virtual DbSet<TblErrorLog> TblErrorLogs { get; set; }

    public virtual DbSet<TblGender> TblGenders { get; set; }

    public virtual DbSet<TblLevel> TblLevels { get; set; }

    public virtual DbSet<TblLoginHistory> TblLoginHistories { get; set; }

    public virtual DbSet<TblNotification> TblNotifications { get; set; }

    public virtual DbSet<TblOrganization> TblOrganizations { get; set; }

    public virtual DbSet<TblOrganizationGroup> TblOrganizationGroups { get; set; }

    public virtual DbSet<TblPage> TblPages { get; set; }

    public virtual DbSet<TblPhoneRegion> TblPhoneRegions { get; set; }

    public virtual DbSet<TblProvince> TblProvinces { get; set; }

    public virtual DbSet<TblReOpenService> TblReOpenServices { get; set; }

    public virtual DbSet<TblReference> TblReferences { get; set; }

    public virtual DbSet<TblRegion> TblRegions { get; set; }

    public virtual DbSet<TblRemark> TblRemarks { get; set; }

    public virtual DbSet<TblReopenedLog> TblReopenedLogs { get; set; }

    public virtual DbSet<TblReport> TblReports { get; set; }

    public virtual DbSet<TblReportParameter> TblReportParameters { get; set; }

    public virtual DbSet<TblRole> TblRoles { get; set; }

    public virtual DbSet<TblRolePage> TblRolePages { get; set; }

    public virtual DbSet<TblRunning> TblRunnings { get; set; }

    public virtual DbSet<TblService> TblServices { get; set; }

    public virtual DbSet<TblServiceTitle> TblServiceTitles { get; set; }

    public virtual DbSet<TblServiceTransfer> TblServiceTransfers { get; set; }

    public virtual DbSet<TblSession> TblSessions { get; set; }

    public virtual DbSet<TblStatus> TblStatuses { get; set; }

    public virtual DbSet<TblSubDistrict> TblSubDistricts { get; set; }

    public virtual DbSet<TblTmpSr> TblTmpSrs { get; set; }

    public virtual DbSet<TblTransferStatus> TblTransferStatuses { get; set; }

    public virtual DbSet<TblUserGroup> TblUserGroups { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.UseCollation("Thai_100_CS_AI");

        modelBuilder.Entity<TblAccount>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblAccount");

            entity.Property(e => e.AreaId).HasMaxLength(50);
            entity.Property(e => e.Birthdate).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.FirstnameEn).HasMaxLength(200);
            entity.Property(e => e.FirstnameTh).HasMaxLength(200);
            entity.Property(e => e.GenderId).HasMaxLength(50);
            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.IsEnable).HasMaxLength(50);
            entity.Property(e => e.IsScret).HasMaxLength(10);
            entity.Property(e => e.LastnameEn).HasMaxLength(200);
            entity.Property(e => e.LastnameTh).HasMaxLength(200);
            entity.Property(e => e.SalutationEn).HasMaxLength(100);
            entity.Property(e => e.SalutationTh).HasMaxLength(100);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
            entity.Property(e => e.Zipcode).HasMaxLength(100);
        });

        modelBuilder.Entity<TblAccountDetail>(entity =>
        {
            entity.ToTable("TblAccountDetail");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.AccountId).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(20);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.DetailType).HasMaxLength(50);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.Updated).HasMaxLength(20);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblAccountType>(entity =>
        {
            entity.ToTable("TblAccountType");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblActivity>(entity =>
        {
            entity.ToTable("TblActivity");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_TblActivityId");
            entity.Property(e => e.CategoryId).HasMaxLength(50);
            entity.Property(e => e.Code).HasMaxLength(50);
            entity.Property(e => e.ContactId).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.FileName).HasMaxLength(255);
            entity.Property(e => e.GroupId).HasMaxLength(50);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.IsReceived).HasMaxLength(10);
            entity.Property(e => e.OwnerId).HasMaxLength(50);
            entity.Property(e => e.ServiceId).HasMaxLength(50);
            entity.Property(e => e.StatusId).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblArea>(entity =>
        {
            entity.ToTable("TblArea");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.AreaType).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.RefId).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
            entity.Property(e => e.Zipcode).HasMaxLength(50);

            entity.HasOne(d => d.Ref).WithMany(p => p.InverseRef)
                .HasForeignKey(d => d.RefId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<TblAreaImportFromUat>(entity =>
        {
            entity.ToTable("tbl_area_import_from_uat");

            entity.Property(e => e.Id)
                .HasMaxLength(50)
                .HasColumnName("ID");
            entity.Property(e => e.AreaType)
                .HasMaxLength(50)
                .HasColumnName("Area_Type");
            entity.Property(e => e.CreatedBy)
                .HasMaxLength(100)
                .HasColumnName("Created_By");
            entity.Property(e => e.IsDefault)
                .HasMaxLength(10)
                .HasColumnName("Is_Default");
            entity.Property(e => e.IsEnable)
                .HasMaxLength(10)
                .HasColumnName("Is_Enable");
            entity.Property(e => e.NameEn)
                .HasMaxLength(200)
                .HasColumnName("Name_EN");
            entity.Property(e => e.NameTh)
                .HasMaxLength(200)
                .HasColumnName("Name_TH");
            entity.Property(e => e.RefId)
                .HasMaxLength(50)
                .HasColumnName("Ref_ID");
            entity.Property(e => e.UpdatedBy)
                .HasMaxLength(100)
                .HasColumnName("Updated_By");
            entity.Property(e => e.Zipcode).HasMaxLength(50);
        });

        modelBuilder.Entity<TblAttachment>(entity =>
        {
            entity.ToTable("TblAttachment");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.FileName).HasMaxLength(255);
            entity.Property(e => e.FileType).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.ServiceId).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblBroadcast>(entity =>
        {
            entity.ToTable("TblBroadcast");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.BroadcastType)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.HaveGroup).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.TitleEn).HasMaxLength(250);
            entity.Property(e => e.TitleTh).HasMaxLength(250);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblBroadcastGroup>(entity =>
        {
            entity.ToTable("TblBroadcastGroup");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.BroadcastId).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);

            entity.HasOne(d => d.Broadcast).WithMany(p => p.TblBroadcastGroups).HasForeignKey(d => d.BroadcastId);
        });

        modelBuilder.Entity<TblCategory>(entity =>
        {
            entity.ToTable("TblCategory");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CategoryType).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.RefId).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);

            entity.HasOne(d => d.Ref).WithMany(p => p.InverseRef)
                .HasForeignKey(d => d.RefId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<TblChannel>(entity =>
        {
            entity.ToTable("TblChannel");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(150);
        });

        modelBuilder.Entity<TblContact>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblContact");

            entity.Property(e => e.CategoryId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ChannelId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ContactDetail)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ContactEnd).HasPrecision(0);
            entity.Property(e => e.ContactStart).HasPrecision(0);
            entity.Property(e => e.CreatedBy)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Id)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("ID");
            entity.Property(e => e.IsService)
                .HasMaxLength(1)
                .IsUnicode(false);
            entity.Property(e => e.MenuIvr)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("MenuIVR");
        });

        modelBuilder.Entity<TblDistrict>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblDistr__3214EC0748D4CD2B");

            entity.ToTable("TblDistrict");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_District_UUID");
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.DistrictId).HasMaxLength(10);
            entity.Property(e => e.DistrictName).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(1);
            entity.Property(e => e.ProvinceId).HasMaxLength(10);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(50);
        });

        modelBuilder.Entity<TblEmployee>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblEmployee");

            entity.Property(e => e.Birthdate)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.ContactDetail)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Created)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CreatedBy)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.DateExpire)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.DateHire)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.DefaultLanguage)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.DefaultRowPerPage)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.FirstnameEn)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.FirstnameTh)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.GenderId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Id)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.LastnameEn)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.LastnameTh)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.OrganizationId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.PictureProfile)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Position)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.RoleId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.SalutationEn)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.SalutationTh)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Updated)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.UpdatedBy)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.UserName)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.UserPassword)
                .HasMaxLength(255)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TblEmployeeGroup>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblEmployeeGroup");

            entity.Property(e => e.EmployeeId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.GroupId)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TblErrorLog>(entity =>
        {
            entity.ToTable("TblErrorLog");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.ErrorCode).HasMaxLength(50);
            entity.Property(e => e.ErrorOnFunction).HasMaxLength(255);
            entity.Property(e => e.ErrorOnPage).HasMaxLength(255);
            entity.Property(e => e.UserId).HasMaxLength(50);
        });

        modelBuilder.Entity<TblGender>(entity =>
        {
            entity.ToTable("TblGender");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblLevel>(entity =>
        {
            entity.ToTable("TblLevel");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.LevelType).HasMaxLength(50);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblLoginHistory>(entity =>
        {
            entity.ToTable("TblLoginHistory");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_TblLoginHistory_Id");
            entity.Property(e => e.EmployeeId).HasMaxLength(50);
            entity.Property(e => e.IpAddress).HasMaxLength(50);
            entity.Property(e => e.UserName).HasMaxLength(100);
        });

        modelBuilder.Entity<TblNotification>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblNotif__3214EC07DD6053B8");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_NotificationId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.EmployeeId).HasMaxLength(50);
            entity.Property(e => e.IsRead)
                .HasMaxLength(1)
                .IsUnicode(false)
                .HasDefaultValue("F");
            entity.Property(e => e.TransferId).HasMaxLength(50);
        });

        modelBuilder.Entity<TblOrganization>(entity =>
        {
            entity.ToTable("TblOrganization");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.RefId).HasMaxLength(50);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);

            entity.HasOne(d => d.Ref).WithMany(p => p.InverseRef)
                .HasForeignKey(d => d.RefId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<TblOrganizationGroup>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblOrganizationGroup");

            entity.Property(e => e.Created)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.CreatedBy)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.GroupId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.GroupName)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.IsDefault)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.RefGroupId)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Updated)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.UpdatedBy)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TblPage>(entity =>
        {
            entity.ToTable("TblPage");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.ControlId).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.PageAdmin).HasMaxLength(10);
            entity.Property(e => e.PageFileName).HasMaxLength(255);
            entity.Property(e => e.PageNameEn).HasMaxLength(200);
            entity.Property(e => e.PageNameTh).HasMaxLength(200);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblPhoneRegion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblPhone__3214EC07446B1D20");

            entity.ToTable("TblPhoneRegion");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_PhoneRegionId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(1)
                .IsUnicode(false)
                .HasDefaultValue("T");
            entity.Property(e => e.Number)
                .HasMaxLength(3)
                .IsUnicode(false);
        });

        modelBuilder.Entity<TblProvince>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__Province__3214EC077211B2D9");

            entity.ToTable("TblProvince");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_Province_UUID");
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(1);
            entity.Property(e => e.ProvinceId).HasMaxLength(10);
            entity.Property(e => e.ProvinceName).HasMaxLength(100);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(50);
        });

        modelBuilder.Entity<TblReOpenService>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblReOpe__3214EC079B97819F");

            entity.ToTable("TblReOpenService");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_ReOpenServiceId");
            entity.Property(e => e.ClosedBy).HasMaxLength(50);
            entity.Property(e => e.ReOpenComment).HasMaxLength(100);
            entity.Property(e => e.ReOpenedBy).HasMaxLength(50);
            entity.Property(e => e.ServiceId).HasMaxLength(50);
        });

        modelBuilder.Entity<TblReference>(entity =>
        {
            entity.ToTable("TblReference");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblRegion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblRegio__3214EC079D5BD71D");

            entity.ToTable("TblRegion");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_RegionId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(1)
                .IsUnicode(false)
                .HasDefaultValue("T");
            entity.Property(e => e.RegionName).HasMaxLength(50);
        });

        modelBuilder.Entity<TblRemark>(entity =>
        {
            entity.ToTable("TblRemark");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Abbreviation).HasMaxLength(100);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblReopenedLog>(entity =>
        {
            entity.HasKey(e => new { e.SrId, e.Line });

            entity.ToTable("TblReopenedLog");

            entity.Property(e => e.SrId).HasMaxLength(50);
            entity.Property(e => e.ClosedBy).HasMaxLength(100);
            entity.Property(e => e.ReopenedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblReport>(entity =>
        {
            entity.HasKey(e => e.ReportId);

            entity.ToTable("TblReport");

            entity.Property(e => e.ReportId).HasMaxLength(50);
            entity.Property(e => e.Displaygrouptree).HasMaxLength(10);
            entity.Property(e => e.Enable).HasMaxLength(10);
            entity.Property(e => e.Recuser).HasMaxLength(100);
            entity.Property(e => e.ReportDatabasename).HasMaxLength(100);
            entity.Property(e => e.ReportFileName).HasMaxLength(255);
            entity.Property(e => e.ReportIntegratedsecurity).HasMaxLength(50);
            entity.Property(e => e.ReportName).HasMaxLength(200);
            entity.Property(e => e.ReportPassword).HasMaxLength(255);
            entity.Property(e => e.ReportServername).HasMaxLength(100);
            entity.Property(e => e.ReportUsername).HasMaxLength(100);
            entity.Property(e => e.Target).HasMaxLength(100);
            entity.Property(e => e.Updateuser).HasMaxLength(100);
        });

        modelBuilder.Entity<TblReportParameter>(entity =>
        {
            entity.ToTable("TblReportParameter");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.DatabaseType).HasMaxLength(50);
            entity.Property(e => e.Enable).HasMaxLength(10);
            entity.Property(e => e.ObjectType).HasMaxLength(50);
            entity.Property(e => e.ParameterDefault).HasMaxLength(255);
            entity.Property(e => e.ParameterName).HasMaxLength(100);
            entity.Property(e => e.ParameterType).HasMaxLength(50);
            entity.Property(e => e.Postback).HasMaxLength(10);
            entity.Property(e => e.Recuser).HasMaxLength(100);
            entity.Property(e => e.ReportId).HasMaxLength(50);
            entity.Property(e => e.Updateuser).HasMaxLength(100);

            entity.HasOne(d => d.Report).WithMany(p => p.TblReportParameters).HasForeignKey(d => d.ReportId);
        });

        modelBuilder.Entity<TblRole>(entity =>
        {
            entity.ToTable("TblRole");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsAdmin).HasMaxLength(10);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.LevelSecretId).HasMaxLength(50);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblRolePage>(entity =>
        {
            entity.ToTable("TblRolePage");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsAdmin).HasMaxLength(10);
            entity.Property(e => e.IsDelete).HasMaxLength(10);
            entity.Property(e => e.IsDownload).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.IsInsert).HasMaxLength(10);
            entity.Property(e => e.IsOpen).HasMaxLength(10);
            entity.Property(e => e.IsPrint).HasMaxLength(10);
            entity.Property(e => e.IsSearch).HasMaxLength(10);
            entity.Property(e => e.IsUpdate).HasMaxLength(10);
            entity.Property(e => e.PageId).HasMaxLength(50);
            entity.Property(e => e.RoleId).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);

            entity.HasOne(d => d.Role).WithMany(p => p.TblRolePages).HasForeignKey(d => d.RoleId);
        });

        modelBuilder.Entity<TblRunning>(entity =>
        {
            entity.ToTable("TblRunning");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.RunningCode).HasMaxLength(50);
            entity.Property(e => e.RunningFormat).HasMaxLength(100);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);
        });

        modelBuilder.Entity<TblService>(entity =>
        {
            entity.HasKey(e => e.Id).IsClustered(false);

            entity.ToTable("TblService");

            entity.Property(e => e.Id)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.AccountId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Account_ID");
            entity.Property(e => e.AreaId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Area_ID");
            entity.Property(e => e.CallBack)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Call_Back");
            entity.Property(e => e.CategoryId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Category_ID");
            entity.Property(e => e.ChannelIncomingId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Channel_Incoming_ID");
            entity.Property(e => e.ChannelOutgoingId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Channel_Outgoing_ID");
            entity.Property(e => e.Code)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Created).HasPrecision(0);
            entity.Property(e => e.CreatedBy)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Created_By");
            entity.Property(e => e.DateClosed)
                .HasPrecision(0)
                .HasColumnName("Date_Closed");
            entity.Property(e => e.DateOpened)
                .HasPrecision(0)
                .HasColumnName("Date_Opened");
            entity.Property(e => e.IsEnable)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("Is_Enable");
            entity.Property(e => e.LevelPriorityId)
                .HasMaxLength(500)
                .IsUnicode(false)
                .HasColumnName("Level_Priority_ID");
            entity.Property(e => e.LevelSecretId)
                .HasMaxLength(500)
                .IsUnicode(false)
                .HasColumnName("Level_Secret_ID");
            entity.Property(e => e.LevelSeverityId)
                .HasMaxLength(500)
                .IsUnicode(false)
                .HasColumnName("Level_Severity_ID");
            entity.Property(e => e.OnScene)
                .HasPrecision(0)
                .HasColumnName("On_Scene");
            entity.Property(e => e.OrganizationId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Organization_ID");
            entity.Property(e => e.OwnerId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Owner_ID");
            entity.Property(e => e.Remark).HasMaxLength(500);
            entity.Property(e => e.ServiceArea)
                .HasMaxLength(2000)
                .IsUnicode(false)
                .HasColumnName("Service_Area");
            entity.Property(e => e.ServiceReference)
                .HasMaxLength(500)
                .IsUnicode(false)
                .HasColumnName("Service_Reference");
            entity.Property(e => e.ServiceReferenceLink).HasColumnName("Service_Reference_Link");
            entity.Property(e => e.ServiceTitleId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("81EE380A-96E2-F111-8E93-96F1F7A12F5E", "DF__TblServic__Servi__208CD6FA");
            entity.Property(e => e.StatusId)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Status_ID");
            entity.Property(e => e.Updated).HasPrecision(0);
            entity.Property(e => e.UpdatedBy)
                .HasMaxLength(200)
                .IsUnicode(false)
                .HasColumnName("Updated_By");
        });

        modelBuilder.Entity<TblServiceTitle>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblServi__3214EC07026D556C");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_ServiceTitleId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(1)
                .IsUnicode(false)
                .HasDefaultValue("T");
            entity.Property(e => e.ServiceTitleText).HasMaxLength(100);
        });

        modelBuilder.Entity<TblServiceTransfer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblServi__3214EC073DE6064C");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_TransferId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.FromEmployeeId).HasMaxLength(50);
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.Property(e => e.ServiceId).HasMaxLength(50);
            entity.Property(e => e.ToEmployeeId).HasMaxLength(50);
            entity.Property(e => e.TransferStatusId)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasDefaultValue("A203CAF6-6CDF-F111-8E93-96F1F7A12F5E");
        });

        modelBuilder.Entity<TblSession>(entity =>
        {
            entity.ToTable("TblSession");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_TblSession_Id");
            entity.Property(e => e.EmployeeId).HasMaxLength(50);
            entity.Property(e => e.IpAddress).HasMaxLength(50);
            entity.Property(e => e.ServerName).HasMaxLength(100);
            entity.Property(e => e.TokenHash).IsUnicode(false);
        });

        modelBuilder.Entity<TblStatus>(entity =>
        {
            entity.ToTable("TblStatus");

            entity.Property(e => e.Id).HasMaxLength(50);
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.IsDefault).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(10);
            entity.Property(e => e.IsType).HasMaxLength(10);
            entity.Property(e => e.NameEn).HasMaxLength(200);
            entity.Property(e => e.NameTh).HasMaxLength(200);
            entity.Property(e => e.RefId).HasMaxLength(50);
            entity.Property(e => e.StatusType).HasMaxLength(50);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(100);

            entity.HasOne(d => d.Ref).WithMany(p => p.InverseRef)
                .HasForeignKey(d => d.RefId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<TblSubDistrict>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblSubDi__3214EC07F6160D26");

            entity.ToTable("TblSubDistrict");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_SubDistrict_UUID");
            entity.Property(e => e.Created).HasMaxLength(50);
            entity.Property(e => e.CreatedBy).HasMaxLength(100);
            entity.Property(e => e.DistrictId).HasMaxLength(10);
            entity.Property(e => e.IsEnable).HasMaxLength(1);
            entity.Property(e => e.SubDistrictId).HasMaxLength(10);
            entity.Property(e => e.SubDistrictName).HasMaxLength(100);
            entity.Property(e => e.Updated).HasMaxLength(50);
            entity.Property(e => e.UpdatedBy).HasMaxLength(50);
            entity.Property(e => e.ZipCode).HasMaxLength(5);
        });

        modelBuilder.Entity<TblTmpSr>(entity =>
        {
            entity
                .HasNoKey()
                .ToTable("TblTmpSr");

            entity.Property(e => e.SrId).HasMaxLength(50);
        });

        modelBuilder.Entity<TblTransferStatus>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK__TblTrans__3214EC07E7C237E4");

            entity.ToTable("TblTransferStatus");

            entity.Property(e => e.Id).HasDefaultValueSql("(newsequentialid())", "DF_TransferStatusId");
            entity.Property(e => e.Created).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.IsEnable)
                .HasMaxLength(1)
                .IsUnicode(false)
                .HasDefaultValue("T");
            entity.Property(e => e.TransferStatusText).HasMaxLength(50);
        });

        modelBuilder.Entity<TblUserGroup>(entity =>
        {
            entity.HasKey(e => e.GroupId);

            entity.ToTable("TblUserGroup");

            entity.Property(e => e.GroupId).ValueGeneratedNever();
            entity.Property(e => e.Created).HasColumnType("datetime");
            entity.Property(e => e.CreatedBy).HasMaxLength(50);
            entity.Property(e => e.Enable)
                .HasMaxLength(1)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.GroupName).HasMaxLength(100);
            entity.Property(e => e.IsDefault)
                .HasMaxLength(1)
                .IsUnicode(false)
                .IsFixedLength();
            entity.Property(e => e.LastUpdatedBy).HasMaxLength(50);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
