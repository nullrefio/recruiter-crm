// Program/Startup bind a Serilog ReloadableLogger to the process-wide static Log.Logger
// ("The logger is already frozen" / "Application terminated unexpectedly").
// CustomWebApplicationFactory boots one full host per IT test class, so parallel collections race
// on that shared instance. Serialize the controller integration tests.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
