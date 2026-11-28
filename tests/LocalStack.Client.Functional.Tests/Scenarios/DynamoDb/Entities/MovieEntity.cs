namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb.Entities;

// slopwatch-ignore: SW002 AutoFixture and DynamoDB construct this model by reflection; remove if CA1812 recognizes those usages.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "AutoFixture and DynamoDB construct this model by reflection, which CA1812 cannot see.")]
public class MovieEntity
{
    [DynamoDBHashKey]
    public Guid DirectorId { get; set; }

    [DynamoDBRangeKey]
    public string? CreateDate { get; set; }

    [DynamoDBGlobalSecondaryIndexHashKey(TestConstants.MovieTableMovieIdGsi)]
    public Guid MovieId { get; set; }

    public string? MovieName { get; set; }
}
