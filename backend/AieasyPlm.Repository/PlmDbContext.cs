using AieasyPlm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Repository;

public class PlmDbContext : DbContext
{
    public PlmDbContext(DbContextOptions<PlmDbContext> options) : base(options) { }

    public DbSet<AUSR> AUSR { get; set; } = null!;
    public DbSet<ACLN> ACLN { get; set; } = null!;
    public DbSet<ADIC> ADIC { get; set; } = null!;
    public DbSet<ADICS> ADICS { get; set; } = null!;
    public DbSet<PDCNT> PDCNT { get; set; } = null!;
    public DbSet<DDTP> DDTP { get; set; } = null!;
    public DbSet<DDCL> DDCL { get; set; } = null!;
    public DbSet<HEMP> HEMP { get; set; } = null!;
    public DbSet<HDEP> HDEP { get; set; } = null!;
    public DbSet<PTASK> PTASK { get; set; } = null!;
    public DbSet<PTASKRPT> PTASKRPT { get; set; } = null!;
    public DbSet<PDMATH> PDMATH { get; set; } = null!;
    public DbSet<PDMWORK> PDMWORK { get; set; } = null!;
    public DbSet<PDDFL> PDDFL { get; set; } = null!;
    public DbSet<PDDVE> PDDVE { get; set; } = null!;
    public DbSet<PDMAT> PDMAT { get; set; } = null!;
    public DbSet<PDMVE> PDMVE { get; set; } = null!;
    public DbSet<PDPTD> PDPTD { get; set; } = null!;
    public DbSet<PDDIR> PDDIR { get; set; } = null!;
    public DbSet<PDDIROBJ> PDDIROBJ { get; set; } = null!;
    public DbSet<PDDIROBJVIEW> PDDIROBJVIEW { get; set; } = null!;
    public DbSet<PDBOM> PDBOM { get; set; } = null!;
    public DbSet<PDBOMViewForPDDFL> PDBOMViewForPDDFL { get; set; } = null!;
    public DbSet<PDBOMViewForPDMAT> PDBOMViewForPDMAT { get; set; } = null!;
    public DbSet<PDPTDViewForPDDFL> PDPTDViewForPDDFL { get; set; } = null!;
    public DbSet<PDPTDViewForPDMAT> PDPTDViewForPDMAT { get; set; } = null!;
    public DbSet<ASYS> ASYS { get; set; } = null!;
    public DbSet<PLOG> PLOG { get; set; } = null!;
    public DbSet<PLOGOBJ> PLOGOBJ { get; set; } = null!;
    public DbSet<PVersionView> PVersionView { get; set; } = null!;
    public DbSet<AFLOW> AFLOW { get; set; } = null!;
    public DbSet<AFLOWN> AFLOWN { get; set; } = null!;
    public DbSet<AROL> AROL { get; set; } = null!;
    public DbSet<AUTH> AUTH { get; set; } = null!;
    public DbSet<AUTHVAL> AUTHVAL { get; set; } = null!;
    public DbSet<CHNG> CHNG { get; set; } = null!;
    public DbSet<CHNGOBJ> CHNGOBJ { get; set; } = null!;
    public DbSet<CHNGOBJVIEW> CHNGOBJVIEW { get; set; } = null!;
    public DbSet<AMSG> AMSG { get; set; } = null!;
    public DbSet<PROJ> PROJ { get; set; } = null!;
    public DbSet<PROJOBJ> PROJOBJ { get; set; } = null!;
    public DbSet<PROJTEAM> PROJTEAM { get; set; } = null!;
    public DbSet<PSND> PSND { get; set; } = null!;
    public DbSet<PSNDOBJ> PSNDOBJ { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AUSR>(entity =>
        {
            entity.HasKey(e => e.Account);
            entity.Property(e => e.Account).HasMaxLength(255);
            entity.Property(e => e.Pwd).HasDefaultValue(" ");
            entity.Property(e => e.IsOnline).HasDefaultValue(false);
            entity.Property(e => e.State).HasDefaultValue("1");
            entity.ToTable("AUSR");
        });

        modelBuilder.Entity<ACLN>(entity =>
        {
            entity.HasKey(e => e.ID);
            entity.Property(e => e.ID).HasMaxLength(255);
            entity.Property(e => e.isvisable).HasDefaultValue(true);
            entity.Property(e => e.isfix).HasDefaultValue(false);
            entity.Property(e => e.RuleDisplay).HasDefaultValue(true);
            entity.Property(e => e.ResultDisplay).HasDefaultValue(true);
            entity.Property(e => e.IsPrice).HasDefaultValue(false);
            entity.ToTable("ACLN");
        });

        modelBuilder.Entity<ADIC>(entity =>
        {
            entity.HasKey(e => e.DicCode);
            entity.Property(e => e.DicCode).HasMaxLength(255);
            entity.Property(e => e.DicName).HasDefaultValue(" ");
            entity.Property(e => e.EnName).HasDefaultValue(" ");
            entity.Property(e => e.IsDefault).HasDefaultValue(false);
            entity.Property(e => e.IsUse).HasDefaultValue(true);
            entity.Property(e => e.IsSystem).HasDefaultValue(false);
            entity.ToTable("ADIC");
        });

        modelBuilder.Entity<ADICS>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DicName).HasMaxLength(255);
            entity.Property(e => e.DicClass).HasMaxLength(255);
            entity.Property(e => e.Remark).HasMaxLength(255);
            entity.ToTable("ADICS");
        });

        modelBuilder.Entity<DDCL>(entity =>
        {
            entity.HasKey(e => e.FileClassCode);
            entity.Property(e => e.FileClassCode).HasMaxLength(255);
            entity.Property(e => e.FileClassName).HasDefaultValue(" ");
            entity.ToTable("DDCL");
        });

        modelBuilder.Entity<HEMP>(entity =>
        {
            entity.HasKey(e => e.EmpNo);
            entity.Property(e => e.EmpNo).HasMaxLength(50);
            entity.Property(e => e.EmpName).HasDefaultValue(" ");
            entity.ToTable("HEMP");
        });

        modelBuilder.Entity<HDEP>(entity =>
        {
            entity.HasKey(e => e.DepNo);
            entity.Property(e => e.DepNo).HasMaxLength(50);
            entity.Property(e => e.DepName).HasDefaultValue(" ");
            entity.ToTable("HDEP");
        });

        modelBuilder.Entity<PDDIR>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DirName).HasDefaultValue(" ");
            entity.Property(e => e.IsSystem).HasDefaultValue(false);
            entity.ToTable("PDDIR");
        });

        modelBuilder.Entity<PDDIROBJVIEW>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("PDDIROBJVIEW", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<PDBOMViewForPDDFL>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("pdbomviewforpddfl", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<PDBOMViewForPDMAT>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("pdbomviewforpdmat", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<PDPTDViewForPDDFL>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("pdptdviewforpddfl", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<PDPTDViewForPDMAT>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("pdptdviewforpdmat", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<PVersionView>(entity =>
        {
            entity.HasKey(e => new { e.ObjectId, e.ObjectClass, e.Version });
            entity.ToTable("pversionview", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<AFLOW>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FlowName).HasDefaultValue(" ");
            entity.Property(e => e.IsPublic).HasDefaultValue(false);
            entity.Property(e => e.IsTemplete).HasDefaultValue(false);
            entity.Property(e => e.IsHaveObject).HasDefaultValue(false);
            entity.ToTable("aflow");
        });

        modelBuilder.Entity<AFLOWN>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FNodeName).HasDefaultValue(" ");
            entity.Property(e => e.HaveTask).HasDefaultValue(false);
            entity.Property(e => e.IsCanSelect).HasDefaultValue(false);
            entity.Property(e => e.FNodeState).HasDefaultValue("0");
            entity.ToTable("aflown");
        });

        modelBuilder.Entity<AROL>(entity =>
        {
            entity.HasKey(e => e.RoleCode);
            entity.Property(e => e.RoleCode).HasMaxLength(255);
            entity.Property(e => e.RoleName).HasDefaultValue(" ");
            entity.Property(e => e.State).HasDefaultValue("1");
            entity.Property(e => e.RType).HasDefaultValue("1");
            entity.ToTable("AROL");
        });

        modelBuilder.Entity<AUTH>(entity =>
        {
            entity.HasKey(e => e.AuthCode);
            entity.Property(e => e.AuthCode).HasMaxLength(45);
            entity.Property(e => e.State).HasDefaultValue(true);
            entity.ToTable("auth");
        });

        modelBuilder.Entity<AUTHVAL>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AuthCode).HasMaxLength(45);
            entity.Property(e => e.Account).HasMaxLength(45);
            entity.ToTable("authval");
        });

        modelBuilder.Entity<CHNG>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.IsComplete).HasDefaultValue(false);
            entity.ToTable("chng");
        });

        modelBuilder.Entity<CHNGOBJ>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("chngobj");
        });

        modelBuilder.Entity<CHNGOBJVIEW>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("chngobjview", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity<AMSG>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.IsSend).HasDefaultValue(false);
            entity.Property(e => e.IsRead).HasDefaultValue(false);
            entity.ToTable("amsg");
        });

        modelBuilder.Entity<PROJ>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.IsColse).HasDefaultValue(false);
            entity.ToTable("PROJ");
        });

        modelBuilder.Entity<PROJOBJ>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("PROJOBJ");
        });

        modelBuilder.Entity<PROJTEAM>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("PROJTEAM");
        });

        modelBuilder.Entity<PSND>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("PSND");
        });

        modelBuilder.Entity<PSNDOBJ>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("PSNDOBJ");
        });

        // PostgreSQL: 表名统一为小写（列名保留原大小写），全局将实体映射表名转为小写
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var tableName = entityType.GetTableName();
            if (tableName != null) entityType.SetTableName(tableName.ToLowerInvariant());
        }
    }
}
