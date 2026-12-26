using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build;

[TaskName("generate-catalog")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class GenerateCatalogTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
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
