using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build.CakeTasks;

/// <summary>Writes the service list of the library from the pinned ledger.</summary>
[TaskName("generate-catalog")]
public sealed class GenerateCatalogTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var catalog = new ServiceCatalogFiles(context);

        foreach ((string path, string content) in catalog.Generate())
        {
            catalog.Write(path, content);
            context.Information($"Wrote {path}");
        }
    }
}
