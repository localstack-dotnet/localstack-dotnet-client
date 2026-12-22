using JsonSerializer = System.Text.Json.JsonSerializer;

namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

public abstract class BaseDynamoDbScenario : BaseScenario
{
    protected BaseDynamoDbScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                                   bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        DynamoDb = GetScenarioClient<IAmazonDynamoDB>();
        DynamoDbContext = new DynamoDBContextBuilder().WithDynamoDBClient(() => DynamoDb).Build();
    }

    protected IAmazonDynamoDB DynamoDb { get; private set; }

    protected IDynamoDBContext DynamoDbContext { get; private set; }

    [Fact]
    public virtual async Task DynamoDbService_Should_Add_A_Record_To_A_DynamoDb_Table_Async()
    {
        var tableName = Guid.NewGuid().ToString();

        var getTargetTableConfig = new GetTargetTableConfig() { OverrideTableName = tableName };

        await CreateTestTableAsync(tableName, TestContext.Current.CancellationToken);

        var describeResponse = await DynamoDb.DescribeTableAsync(new DescribeTableRequest(tableName), TestContext.Current.CancellationToken);
        var gsiExists = describeResponse.Table.GlobalSecondaryIndexes?.Exists(gsi => string.Equals(gsi.IndexName, TestConstants.MovieTableMovieIdGsi, StringComparison.Ordinal)) == true;

        if (!gsiExists)
        {
            var availableGsis = describeResponse.Table.GlobalSecondaryIndexes?.Select(g => g.IndexName).ToArray() ?? ["none"];

            throw new System.InvalidOperationException($"GSI '{TestConstants.MovieTableMovieIdGsi}' was not found on table '{tableName}'. " +
                                                       $"Available GSIs: {string.Join(", ", availableGsis)}");
        }

        var targetTable = (Table)DynamoDbContext.GetTargetTable<MovieEntity>(getTargetTableConfig);

        var movieEntity = new Fixture().Create<MovieEntity>();
        string modelJson = JsonSerializer.Serialize(movieEntity);
        Document item = Document.FromJson(modelJson);

        await targetTable.PutItemAsync(item, TestContext.Current.CancellationToken);

        var queryConfig = new QueryConfig() { OverrideTableName = tableName, IndexName = TestConstants.MovieTableMovieIdGsi };

        List<MovieEntity> movieEntities = await DynamoDbContext.QueryAsync<MovieEntity>(movieEntity.MovieId, queryConfig).GetRemainingAsync(TestContext.Current.CancellationToken);

        Assert.True(movieEntity.DeepEquals(movieEntities[0]));
    }

    private async Task CreateTestTableAsync(string tableName, CancellationToken cancellationToken)
    {
        var postTableCreateRequest = new CreateTableRequest
        {
            AttributeDefinitions =
            [
                new AttributeDefinition { AttributeName = nameof(MovieEntity.DirectorId), AttributeType = ScalarAttributeType.S },
                new AttributeDefinition { AttributeName = nameof(MovieEntity.CreateDate), AttributeType = ScalarAttributeType.S },
                new AttributeDefinition { AttributeName = nameof(MovieEntity.MovieId), AttributeType = ScalarAttributeType.S },
            ],
            TableName = tableName,
            KeySchema =
            [
                new KeySchemaElement { AttributeName = nameof(MovieEntity.DirectorId), KeyType = KeyType.HASH },
                new KeySchemaElement { AttributeName = nameof(MovieEntity.CreateDate), KeyType = KeyType.RANGE },
            ],
            GlobalSecondaryIndexes =
            [
                new GlobalSecondaryIndex
                {
                    Projection = new Projection { ProjectionType = ProjectionType.ALL },
                    IndexName = TestConstants.MovieTableMovieIdGsi,
                    KeySchema = [new KeySchemaElement { AttributeName = nameof(MovieEntity.MovieId), KeyType = KeyType.HASH }],
                    ProvisionedThroughput = new ProvisionedThroughput { ReadCapacityUnits = 5, WriteCapacityUnits = 5 },
                },

            ],
            ProvisionedThroughput = new ProvisionedThroughput { ReadCapacityUnits = 5, WriteCapacityUnits = 6 },
        };

        await DynamoDb.CreateTableAsync(postTableCreateRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(tableName, () => DynamoDb.DeleteTableAsync(new DeleteTableRequest(tableName), CancellationToken.None));
    }
}
