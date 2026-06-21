using AieasyPlm.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AieasyPlm.Repository;

public class PlmDbContext : DbContext
{
    public PlmDbContext(DbContextOptions<PlmDbContext> options) : base(options) { }

    public DbSet<AUSR> AUSR { get; set; } = null!;
    public DbSet<ACLN> ACLN { get; set; } = null!;
    public DbSet<ADIC> ADIC { get; set; } = null!;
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
    public DbSet<PLOG> PLOG { get; set; } = null!;
    public DbSet<PLOGOBJ> PLOGOBJ { get; set; } = null!;
    public DbSet<PVersionView> PVersionView { get; set; } = null!;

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
    }
}
