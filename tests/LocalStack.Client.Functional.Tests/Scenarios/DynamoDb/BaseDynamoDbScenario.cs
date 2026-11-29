using JsonSerializer = System.Text.Json.JsonSerializer;

namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

public abstract class BaseDynamoDbScenario : BaseScenario
{
    protected const string TestTableName = "Movies";

    protected BaseDynamoDbScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                                   bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        DynamoDb = GetScenarioClient<IAmazonDynamoDB>();
        DynamoDbContext = new DynamoDBContextBuilder().WithDynamoDBClient(() => DynamoDb).Build();
    }

    protected IAmazonDynamoDB DynamoDb { get; private set; }

    protected IDynamoDBContext DynamoDbContext { get; private set; }

    [Fact]
    public virtual async Task DynamoDbService_Should_Create_A_DynamoDb_Table_Async()
    {
        var tableName = Guid.NewGuid().ToString();
        CreateTableResponse createTableResponse = await CreateTestTableAsync(tableName, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, createTableResponse.HttpStatusCode);
    }

    [Fact]
    public virtual async Task DynamoDbService_Should_Delete_A_DynamoDb_Table_Async()
    {
        var tableName = Guid.NewGuid().ToString();
        await CreateTestTableAsync(tableName, TestContext.Current.CancellationToken);

        DeleteTableResponse deleteTableResponse = await DeleteTestTableAsync(tableName, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, deleteTableResponse.HttpStatusCode);
    }

    [Fact]
    public virtual async Task DynamoDbService_Should_Add_A_Record_To_A_DynamoDb_Table_Async()
    {
        var tableName = Guid.NewGuid().ToString();

        // Fix: Use GetTargetTableConfig instead of DynamoDBOperationConfig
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

        // Fix: Cast to Table and use GetTargetTableConfig
        var targetTable = (Table)DynamoDbContext.GetTargetTable<MovieEntity>(getTargetTableConfig);

        var movieEntity = new Fixture().Create<MovieEntity>();
        string modelJson = JsonSerializer.Serialize(movieEntity);
        Document item = Document.FromJson(modelJson);

        await targetTable.PutItemAsync(item, TestContext.Current.CancellationToken);

        // Fix: Use QueryConfig instead of DynamoDBOperationConfig
        var queryConfig = new QueryConfig() { OverrideTableName = tableName, IndexName = TestConstants.MovieTableMovieIdGsi };

        List<MovieEntity> movieEntities = await DynamoDbContext.QueryAsync<MovieEntity>(movieEntity.MovieId, queryConfig).GetRemainingAsync(TestContext.Current.CancellationToken);

        Assert.True(movieEntity.DeepEquals(movieEntities[0]));
    }

    [Fact]
    public virtual async Task DynamoDbService_Should_List_Records_In_A_DynamoDb_Table_Async()
    {
        var tableName = Guid.NewGuid().ToString();
        const int recordCount = 5;

        // Fix: Use GetTargetTableConfig instead of DynamoDBOperationConfig
        var getTargetTableConfig = new GetTargetTableConfig() { OverrideTableName = tableName };
        await CreateTestTableAsync(tableName, TestContext.Current.CancellationToken);

        // Fix: Cast to Table and use GetTargetTableConfig
        var targetTable = (Table)DynamoDbContext.GetTargetTable<MovieEntity>(getTargetTableConfig);
        List<MovieEntity> movieEntities = [.. new Fixture().CreateMany<MovieEntity>(recordCount)];
        List<Document> documents = [.. movieEntities.Select(entity =>
                                                {
                                                    string serialize = JsonSerializer.Serialize(entity);
                                                    Document item = Document.FromJson(serialize);

                                                    return item;
                                                }),];

        foreach (Document document in documents)
        {
            await targetTable.PutItemAsync(document, TestContext.Current.CancellationToken);
        }

        // Fix: Use ScanConfig instead of DynamoDBOperationConfig
        var scanConfig = new ScanConfig() { OverrideTableName = tableName, IndexName = TestConstants.MovieTableMovieIdGsi };

        List<MovieEntity> returnedMovieEntities = await DynamoDbContext.ScanAsync<MovieEntity>(new List<ScanCondition>(), scanConfig).GetRemainingAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(movieEntities);
        Assert.NotEmpty(movieEntities);
        Assert.Equal(recordCount, movieEntities.Count);
        Assert.All(returnedMovieEntities, movieEntity =>
        {
            MovieEntity entity = movieEntities.First(e => e.MovieId == movieEntity.MovieId);

            Assert.True(movieEntity.DeepEquals(entity));
        });
    }

    protected async Task<CreateTableResponse> CreateTestTableAsync(string? tableName = null, CancellationToken cancellationToken = default)
    {
        string effectiveTableName = tableName ?? TestTableName;

        var postTableCreateRequest = new CreateTableRequest
        {
            AttributeDefinitions =
            [
                new AttributeDefinition { AttributeName = nameof(MovieEntity.DirectorId), AttributeType = ScalarAttributeType.S },
                new AttributeDefinition { AttributeName = nameof(MovieEntity.CreateDate), AttributeType = ScalarAttributeType.S },
                new AttributeDefinition { AttributeName = nameof(MovieEntity.MovieId), AttributeType = ScalarAttributeType.S },
            ],
            TableName = effectiveTableName,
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

        CreateTableResponse createTableResponse = await DynamoDb.CreateTableAsync(postTableCreateRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(effectiveTableName, () => DynamoDb.DeleteTableAsync(new DeleteTableRequest(effectiveTableName), CancellationToken.None));

        return createTableResponse;
    }

    protected async Task<DeleteTableResponse> DeleteTestTableAsync(string? tableName = null, CancellationToken cancellationToken = default)
    {
        string effectiveTableName = tableName ?? TestTableName;
        var deleteTableRequest = new DeleteTableRequest(effectiveTableName);

        DeleteTableResponse deleteTableResponse = await DynamoDb.DeleteTableAsync(deleteTableRequest, cancellationToken).ConfigureAwait(false);

        UntrackCleanup(effectiveTableName);

        return deleteTableResponse;
    }
}
