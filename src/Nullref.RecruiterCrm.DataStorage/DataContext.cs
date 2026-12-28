namespace Nullref.RecruiterCrm.DataStorage;

public class DataContext : Nullref.EFCore.Extensions.ContextBase
{
    // EntityDebugValidator runs on every SaveChanges in Debug builds only (standards.md §5): the
    // database never stores Guid.Empty or DateTime.MinValue / an Unspecified-kind DateTime.
#if DEBUG
    private const bool ValidateData = true;
#else
    private const bool ValidateData = false;
#endif

    public DataContext(IContextStartup startup, DbContextOptions options) : base(startup, options)
    {
        ChangeTracker.LazyLoadingEnabled = false;
    }

    public virtual DbSet<Activity> Activity { get; protected set; } = null!;
    public virtual DbSet<AppUser> AppUser { get; protected set; } = null!;
    public virtual DbSet<Brand> Brand { get; protected set; } = null!;
    public virtual DbSet<ConsentRecord> ConsentRecord { get; protected set; } = null!;
    public virtual DbSet<ContactPoint> ContactPoint { get; protected set; } = null!;
    public virtual DbSet<Enrollment> Enrollment { get; protected set; } = null!;
    public virtual DbSet<FollowUpTask> FollowUpTask { get; protected set; } = null!;
    public virtual DbSet<Handoff> Handoff { get; protected set; } = null!;
    public virtual DbSet<Message> Message { get; protected set; } = null!;
    public virtual DbSet<MessageTemplate> MessageTemplate { get; protected set; } = null!;
    public virtual DbSet<Prospect> Prospect { get; protected set; } = null!;
    public virtual DbSet<SavedSearch> SavedSearch { get; protected set; } = null!;
    public virtual DbSet<Sequence> Sequence { get; protected set; } = null!;
    public virtual DbSet<SequenceStep> SequenceStep { get; protected set; } = null!;
    public virtual DbSet<Suppression> Suppression { get; protected set; } = null!;
    public virtual DbSet<Team> Team { get; protected set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseLazyLoadingProxies(false);
        optionsBuilder.UseSnakeCaseNamingConvention();
        base.OnConfiguring(optionsBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Case- and accent-insensitive by default, so "o'brien" finds "O'Brien" and the email
        // uniqueness index means what a user assumes it means.
        modelBuilder.HasCollation(DatabaseConstantValues.CollationName, locale: "en-u-ks-primary", provider: "icu", deterministic: false);
        modelBuilder.UseCollation(DatabaseConstantValues.CollationName);

        modelBuilder.ApplyIgnoreConfigurations([System.Reflection.Assembly.GetExecutingAssembly()]);
        modelBuilder.ApplyConfigurationsFromAssembly(System.Reflection.Assembly.GetExecutingAssembly());

        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<string>().UseCollation(DatabaseConstantValues.CollationName);

        //Set all floating point precision to numeric(18,4)
        const string NumericSetting = "numeric(18,4)";
        configurationBuilder.Properties<decimal>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<decimal?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<double?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<Single?>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float>().HaveColumnType(NumericSetting);
        configurationBuilder.Properties<float?>().HaveColumnType(NumericSetting);

        base.ConfigureConventions(configurationBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Validate();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Validate();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void Validate()
    {
        if (!ValidateData) return;
        var list = ChangeTracker.Entries()
            .Where(x => x.State is EntityState.Added or EntityState.Modified)
            .Select(x => x.Entity)
            .OfType<IEntity>()
            .ToList();
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateDates(list);    // no DateTime.MinValue / Unspecified kind
        Nullref.Common.EFFunctional.EntityDebugValidator.ValidateGuids(list);    // no Guid.Empty
    }

    public virtual void DeleteItem<T>(T entity)
        where T : class, IEntity
    {
        if (entity == null) return;

        // Use the non-generic DbSet to remove the entity regardless of its runtime type.
        // This will attach the entity if it's not being tracked and mark it as Deleted.
        var set = Set<T>();
        set.Remove(entity);
    }
}
