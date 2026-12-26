using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build.CakeTasks;

/// <summary>Fails when a generated file of the service list differs from the pinned ledger.</summary>
[TaskName("check-catalog")]
public sealed class CheckCatalogTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var catalog = new ServiceCatalogFiles(context);
        string[] stale =
        [
            .. catalog.Generate()
                      .Where(file => !string.Equals(catalog.Read(file.Key), file.Value, StringComparison.Ordinal))
                      .Select(file => file.Key),
        ];

        if (stale.Length > 0)
        {
            throw new CakeException($"These files differ from catalog/ledger.json: {string.Join(", ", stale)}. Run the target generate-catalog.");
        }

        context.Information("The service list matches catalog/ledger.json.");
    }
}
