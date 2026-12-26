namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb.Entities;

public sealed class MovieEntity
{
    [DynamoDBHashKey]
    public Guid DirectorId { get; set; }

    [DynamoDBRangeKey]
    public string? CreateDate { get; set; }

    [DynamoDBGlobalSecondaryIndexHashKey(TestConstants.MovieTableMovieIdGsi)]
    public Guid MovieId { get; set; }

    public string? MovieName { get; set; }
}
