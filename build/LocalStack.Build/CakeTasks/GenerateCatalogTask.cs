using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build;

[TaskName("generate-catalog")]
public sealed class GenerateCatalogTask : FrostingTask<BuildContext>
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
