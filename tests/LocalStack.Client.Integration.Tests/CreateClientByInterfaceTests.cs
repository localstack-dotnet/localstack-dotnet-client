namespace LocalStack.Client.Integration.Tests;

public sealed class CreateClientByInterfaceTests
{
    private static readonly ISession Session = SessionStandalone.Init()
                                                                .WithSessionOptions(new SessionOptions(regionName: AssertAmazonClient.TestAwsRegion))
                                                                .WithConfigurationOptions(new ConfigOptions(useSsl: AssertAmazonClient.UseSsl))
                                                                .Create();

    private static readonly ISession ServiceUrlSettingSession = SessionStandalone.Init()
                                                                                  .WithSessionOptions(new SessionOptions(regionName: AssertAmazonClient.TestAwsRegion))
                                                                                  .WithConfigurationOptions(AssertAmazonClient.ServiceUrlSettingOptions())
                                                                                  .Create();

    static CreateClientByInterfaceTests()
    {
    }

    [Fact]
    public void SetForcePathStyle_Should_Set_S3_Config_And_Return_False_For_Sqs_Config()
    {
        var reflection = new Utils.SessionReflection();
        var s3Config = new AmazonS3Config();

        Assert.False(s3Config.ForcePathStyle);
        Assert.True(reflection.SetForcePathStyle(s3Config));
        Assert.True(s3Config.ForcePathStyle);
        Assert.False(reflection.SetForcePathStyle(new AmazonSQSConfig()));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void CreateClientByInterface_Should_Use_Generated_Operations_For_Sdk_Interface_Types(bool s3, bool useServiceUrl)
    {
        var implementation = s3 ? typeof(AmazonS3Client) : typeof(AmazonSQSClient);
#if NET10_0_OR_GREATER
        Assert.True(Utils.GeneratedClientRegistry.TryGetClient(implementation, out var entry));
        Assert.Equal(s3 ? "S3" : "SQS", entry.Metadata().ServiceId);
        Assert.True(Utils.GeneratedClientRegistry.TryGetConfig(s3 ? typeof(AmazonS3Config) : typeof(AmazonSQSConfig), out var configEntry));
        Assert.True(configEntry.PlainRegion);
        Assert.NotNull(configEntry.Style);
#endif
        using var client = (useServiceUrl ? ServiceUrlSettingSession : Session).CreateClientByInterface(s3 ? typeof(IAmazonS3) : typeof(IAmazonSQS));
        Assert.Equal(implementation, client.GetType());
        AssertAmazonClient.AssertClientConfiguration(client);
        Assert.Equal(useServiceUrl, client.Config.ServiceURL != null);

        if (s3)
        {
            Assert.True(((AmazonS3Config)client.Config).ForcePathStyle);
        }
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAPIGatewayClient()
    {
        var amazonApiGatewayClient = Session.CreateClientByInterface<IAmazonAPIGateway>();

        Assert.NotNull(amazonApiGatewayClient);
        AssertAmazonClient.AssertClientConfiguration(amazonApiGatewayClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonApiGatewayV2Client()
    {
        var amazonApiGatewayV2Client = Session.CreateClientByInterface<IAmazonApiGatewayV2>();

        Assert.NotNull(amazonApiGatewayV2Client);
        AssertAmazonClient.AssertClientConfiguration(amazonApiGatewayV2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonS3Client()
    {
        var amazonS3Client = Session.CreateClientByInterface<IAmazonS3>();

        Assert.NotNull(amazonS3Client);
        AssertAmazonClient.AssertClientConfiguration(amazonS3Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonDynamoDBClient()
    {
        var amazonDynamoDbClient = Session.CreateClientByInterface<IAmazonDynamoDB>();

        Assert.NotNull(amazonDynamoDbClient);
        AssertAmazonClient.AssertClientConfiguration(amazonDynamoDbClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticsearchClient()
    {
        var amazonElasticsearchClient = Session.CreateClientByInterface<IAmazonElasticsearch>();

        Assert.NotNull(amazonElasticsearchClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticsearchClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonOpenSearchServiceClient()
    {
        var amazonOpenSearchServiceClient = Session.CreateClientByInterface<IAmazonOpenSearchService>();

        Assert.NotNull(amazonOpenSearchServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonOpenSearchServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonEventBridgeClient()
    {
        var amazonEventBridgeClient = Session.CreateClientByInterface<IAmazonEventBridge>();

        Assert.NotNull(amazonEventBridgeClient);
        AssertAmazonClient.AssertClientConfiguration(amazonEventBridgeClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKinesisFirehoseClient()
    {
        var amazonKinesisFirehoseClient = Session.CreateClientByInterface<IAmazonKinesisFirehose>();

        Assert.NotNull(amazonKinesisFirehoseClient);
        AssertAmazonClient.AssertClientConfiguration(amazonKinesisFirehoseClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonLambdaClient()
    {
        var amazonLambdaClient = Session.CreateClientByInterface<IAmazonLambda>();

        Assert.NotNull(amazonLambdaClient);
        AssertAmazonClient.AssertClientConfiguration(amazonLambdaClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSimpleNotificationServiceClient()
    {
        var amazonSimpleNotificationServiceClient = Session.CreateClientByInterface<IAmazonSimpleNotificationService>();

        Assert.NotNull(amazonSimpleNotificationServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSimpleNotificationServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSQSClient()
    {
        var amazonSqsClient = Session.CreateClientByInterface<IAmazonSQS>();

        Assert.NotNull(amazonSqsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSqsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRedshiftClient()
    {
        var amazonRedshiftClient = Session.CreateClientByInterface<IAmazonRedshift>();

        Assert.NotNull(amazonRedshiftClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRedshiftClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSimpleEmailServiceClient()
    {
        var amazonSimpleEmailServiceClient = Session.CreateClientByInterface<IAmazonSimpleEmailService>();

        Assert.NotNull(amazonSimpleEmailServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSimpleEmailServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSimpleEmailServiceV2Client()
    {
        var simpleEmailServiceV2Client = Session.CreateClientByInterface<IAmazonSimpleEmailServiceV2>();

        Assert.NotNull(simpleEmailServiceV2Client);
        AssertAmazonClient.AssertClientConfiguration(simpleEmailServiceV2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRoute53Client()
    {
        var amazonRoute53Client = Session.CreateClientByInterface<IAmazonRoute53>();

        Assert.NotNull(amazonRoute53Client);
        AssertAmazonClient.AssertClientConfiguration(amazonRoute53Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRoute53ResolverClient()
    {
        var amazonRoute53ResolverClient = Session.CreateClientByInterface<IAmazonRoute53Resolver>();

        Assert.NotNull(amazonRoute53ResolverClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRoute53ResolverClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudFormationClient()
    {
        var amazonCloudFormationClient = Session.CreateClientByInterface<IAmazonCloudFormation>();

        Assert.NotNull(amazonCloudFormationClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudFormationClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudWatchClient()
    {
        var amazonCloudWatchClient = Session.CreateClientByInterface<IAmazonCloudWatch>();

        Assert.NotNull(amazonCloudWatchClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudWatchClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSimpleSystemsManagementClient()
    {
        var amazonSimpleSystemsManagementClient = Session.CreateClientByInterface<IAmazonSimpleSystemsManagement>();

        Assert.NotNull(amazonSimpleSystemsManagementClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSimpleSystemsManagementClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSecretsManagerClient()
    {
        var amazonSecretsManagerClient = Session.CreateClientByInterface<IAmazonSecretsManager>();

        Assert.NotNull(amazonSecretsManagerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSecretsManagerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonStepFunctionsClient()
    {
        var amazonSecretsManagerClient = Session.CreateClientByInterface<IAmazonStepFunctions>();

        Assert.NotNull(amazonSecretsManagerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSecretsManagerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudWatchLogsClient()
    {
        var amazonCloudWatchLogsClient = Session.CreateClientByInterface<IAmazonCloudWatchLogs>();

        Assert.NotNull(amazonCloudWatchLogsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudWatchLogsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudWatchEventsClient()
    {
        var amazonCloudWatchEventsClient = Session.CreateClientByInterface<IAmazonCloudWatchEvents>();

        Assert.NotNull(amazonCloudWatchEventsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudWatchEventsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticLoadBalancingClient()
    {
        var amazonElasticLoadBalancingClient = Session.CreateClientByInterface<IAmazonElasticLoadBalancing>();

        Assert.NotNull(amazonElasticLoadBalancingClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticLoadBalancingClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTClient()
    {
        var amazonIoTClient = Session.CreateClientByInterface<IAmazonIoT>();

        Assert.NotNull(amazonIoTClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTAnalyticsClient()
    {
        var amazonIoTAnalyticsClient = Session.CreateClientByInterface<IAmazonIoTAnalytics>();

        Assert.NotNull(amazonIoTAnalyticsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTAnalyticsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTEventsClient()
    {
        var amazonIoTEventsClient = Session.CreateClientByInterface<IAmazonIoTEvents>();

        Assert.NotNull(amazonIoTEventsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTEventsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTEventsDataClient()
    {
        var amazonIoTEventsDataClient = Session.CreateClientByInterface<IAmazonIoTEventsData>();

        Assert.NotNull(amazonIoTEventsDataClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTEventsDataClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTWirelessClient()
    {
        var amazonIoTWirelessClient = Session.CreateClientByInterface<IAmazonIoTWireless>();

        Assert.NotNull(amazonIoTWirelessClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTWirelessClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTDataClient_With_An_Automatic_ServiceUrl()
    {
        var amazonIoTDataClient = AssertAmazonClient.Create(() => Session.CreateClientByInterface<IAmazonIotData>());

        Assert.NotNull(amazonIoTDataClient);
        Assert.NotNull(amazonIoTDataClient.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTDataClient);
    }

    [Fact]
    public void Should_Get_The_ServiceUrl_When_Creating_AmazonIoTDataClient_With_The_UseServiceUrl_Setting()
    {
        // A client whose configuration rejects RegionEndpoint gets its service URL; with the setting on, every client does.
        var client = AssertAmazonClient.Create(() => ServiceUrlSettingSession.CreateClientByInterface<IAmazonIotData>());

        Assert.NotNull(client.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIoTJobsDataPlaneClient_With_An_Automatic_ServiceUrl()
    {
        var amazonIoTJobsDataPlaneClient = AssertAmazonClient.Create(() => Session.CreateClientByInterface<IAmazonIoTJobsDataPlane>());

        Assert.NotNull(amazonIoTJobsDataPlaneClient);
        Assert.NotNull(amazonIoTJobsDataPlaneClient.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(amazonIoTJobsDataPlaneClient);
    }

    [Fact]
    public void Should_Get_The_ServiceUrl_When_Creating_AmazonIoTJobsDataPlaneClient_With_The_UseServiceUrl_Setting()
    {
        // A client whose configuration rejects RegionEndpoint gets its service URL; with the setting on, every client does.
        var client = AssertAmazonClient.Create(() => ServiceUrlSettingSession.CreateClientByInterface<IAmazonIoTJobsDataPlane>());

        Assert.NotNull(client.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCognitoIdentityProviderClient()
    {
        var amazonCognitoIdentityProviderClient = Session.CreateClientByInterface<IAmazonCognitoIdentityProvider>();

        Assert.NotNull(amazonCognitoIdentityProviderClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCognitoIdentityProviderClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCognitoIdentityClient()
    {
        var amazonCognitoIdentityClient = Session.CreateClientByInterface<IAmazonCognitoIdentity>();

        Assert.NotNull(amazonCognitoIdentityClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCognitoIdentityClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSecurityTokenServiceClient()
    {
        var amazonSecurityTokenServiceClient = Session.CreateClientByInterface<IAmazonSecurityTokenService>();

        Assert.NotNull(amazonSecurityTokenServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSecurityTokenServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIdentityManagementServiceClient()
    {
        var amazonIdentityManagementServiceClient = Session.CreateClientByInterface<IAmazonIdentityManagementService>();

        Assert.NotNull(amazonIdentityManagementServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonIdentityManagementServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRDSClient()
    {
        var amazonRdsClient = Session.CreateClientByInterface<IAmazonRDS>();

        Assert.NotNull(amazonRdsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRdsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRDSDataServiceClient()
    {
        var amazonRdsDataServiceClient = Session.CreateClientByInterface<IAmazonRDSDataService>();

        Assert.NotNull(amazonRdsDataServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRdsDataServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudSearchClient()
    {
        var amazonCloudSearchClient = Session.CreateClientByInterface<IAmazonCloudSearch>();

        Assert.NotNull(amazonCloudSearchClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudSearchClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSimpleWorkflowClient()
    {
        var amazonSimpleWorkflowClient = Session.CreateClientByInterface<IAmazonSimpleWorkflow>();

        Assert.NotNull(amazonSimpleWorkflowClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSimpleWorkflowClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonEC2Client()
    {
        var amazonEc2Client = Session.CreateClientByInterface<IAmazonEC2>();

        Assert.NotNull(amazonEc2Client);
        AssertAmazonClient.AssertClientConfiguration(amazonEc2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElastiCacheClient()
    {
        var amazonElastiCacheClient = Session.CreateClientByInterface<IAmazonElastiCache>();

        Assert.NotNull(amazonElastiCacheClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElastiCacheClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKeyManagementServiceClient()
    {
        var amazonKeyManagementServiceClient = Session.CreateClientByInterface<IAmazonKeyManagementService>();

        Assert.NotNull(amazonKeyManagementServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonKeyManagementServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticMapReduceClient()
    {
        var amazonElasticMapReduceClient = Session.CreateClientByInterface<IAmazonElasticMapReduce>();

        Assert.NotNull(amazonElasticMapReduceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticMapReduceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonECSClient()
    {
        var amazonEcsClient = Session.CreateClientByInterface<IAmazonECS>();

        Assert.NotNull(amazonEcsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonEcsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonEKSClient()
    {
        var amazonEksClient = Session.CreateClientByInterface<IAmazonEKS>();

        Assert.NotNull(amazonEksClient);
        AssertAmazonClient.AssertClientConfiguration(amazonEksClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonXRayClient()
    {
        var amazonXRayClient = Session.CreateClientByInterface<IAmazonXRay>();

        Assert.NotNull(amazonXRayClient);
        AssertAmazonClient.AssertClientConfiguration(amazonXRayClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticBeanstalkClient()
    {
        var amazonElasticBeanstalkClient = Session.CreateClientByInterface<IAmazonElasticBeanstalk>();

        Assert.NotNull(amazonElasticBeanstalkClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticBeanstalkClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAppSyncClient()
    {
        var amazonAppSyncClient = Session.CreateClientByInterface<IAmazonAppSync>();

        Assert.NotNull(amazonAppSyncClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAppSyncClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudFrontClient()
    {
        var amazonCloudFrontClient = Session.CreateClientByInterface<IAmazonCloudFront>();

        Assert.NotNull(amazonCloudFrontClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudFrontClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAthenaClient()
    {
        var amazonAthenaClient = Session.CreateClientByInterface<IAmazonAthena>();

        Assert.NotNull(amazonAthenaClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAthenaClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonGlueClient()
    {
        var amazonGlueClient = Session.CreateClientByInterface<IAmazonGlue>();

        Assert.NotNull(amazonGlueClient);
        AssertAmazonClient.AssertClientConfiguration(amazonGlueClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSageMakerClient()
    {
        var amazonSageMakerClient = Session.CreateClientByInterface<IAmazonSageMaker>();

        Assert.NotNull(amazonSageMakerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSageMakerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSageMakerRuntimeClient()
    {
        var amazonSageMakerRuntimeClient = Session.CreateClientByInterface<IAmazonSageMakerRuntime>();

        Assert.NotNull(amazonSageMakerRuntimeClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSageMakerRuntimeClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonECRClient()
    {
        var amazonEcrClient = Session.CreateClientByInterface<IAmazonECR>();

        Assert.NotNull(amazonEcrClient);
        AssertAmazonClient.AssertClientConfiguration(amazonEcrClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonQLDBClient()
    {
        var amazonQldbClient = Session.CreateClientByInterface<IAmazonQLDB>();

        Assert.NotNull(amazonQldbClient);
        AssertAmazonClient.AssertClientConfiguration(amazonQldbClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonQLDBSessionClient()
    {
        var amazonQldbSessionClient = Session.CreateClientByInterface<IAmazonQLDBSession>();

        Assert.NotNull(amazonQldbSessionClient);
        AssertAmazonClient.AssertClientConfiguration(amazonQldbSessionClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudTrailClient()
    {
        var amazonCloudTrailClient = Session.CreateClientByInterface<IAmazonCloudTrail>();

        Assert.NotNull(amazonCloudTrailClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudTrailClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonBatchClientClient()
    {
        var amazonBatchClient = Session.CreateClientByInterface<IAmazonBatch>();

        Assert.NotNull(amazonBatchClient);
        AssertAmazonClient.AssertClientConfiguration(amazonBatchClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonOrganizationsClient()
    {
        var amazonOrganizationsClient = Session.CreateClientByInterface<IAmazonOrganizations>();

        Assert.NotNull(amazonOrganizationsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonOrganizationsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAutoScalingClient()
    {
        var amazonAutoScalingClient = Session.CreateClientByInterface<IAmazonAutoScaling>();

        Assert.NotNull(amazonAutoScalingClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAutoScalingClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMediaStoreClient()
    {
        var amazonMediaStoreClient = Session.CreateClientByInterface<IAmazonMediaStore>();

        Assert.NotNull(amazonMediaStoreClient);
        AssertAmazonClient.AssertClientConfiguration(amazonMediaStoreClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMediaStoreDataClient_With_An_Automatic_ServiceUrl()
    {
        var amazonMediaStoreDataClient = AssertAmazonClient.Create(() => Session.CreateClientByInterface<IAmazonMediaStoreData>());

        Assert.NotNull(amazonMediaStoreDataClient);
        Assert.NotNull(amazonMediaStoreDataClient.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(amazonMediaStoreDataClient);
    }

    [Fact]
    public void Should_Get_The_ServiceUrl_When_Creating_AmazonMediaStoreDataClient_With_The_UseServiceUrl_Setting()
    {
        // A client whose configuration rejects RegionEndpoint gets its service URL; with the setting on, every client does.
        var client = AssertAmazonClient.Create(() => ServiceUrlSettingSession.CreateClientByInterface<IAmazonMediaStoreData>());

        Assert.NotNull(client.Config.ServiceURL);
        AssertAmazonClient.AssertClientConfiguration(client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonTransferClient()
    {
        var amazonTransferClient = Session.CreateClientByInterface<IAmazonTransfer>();

        Assert.NotNull(amazonTransferClient);
        AssertAmazonClient.AssertClientConfiguration(amazonTransferClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCertificateManagerClient()
    {
        var amazonCertificateManagerClient = Session.CreateClientByInterface<IAmazonCertificateManager>();

        Assert.NotNull(amazonCertificateManagerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCertificateManagerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodeCommitClient()
    {
        var amazonCodeCommitClient = Session.CreateClientByInterface<IAmazonCodeCommit>();

        Assert.NotNull(amazonCodeCommitClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCodeCommitClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKinesisAnalyticsClient()
    {
        var amazonKinesisAnalyticsClient = Session.CreateClientByInterface<IAmazonKinesisAnalytics>();

        Assert.NotNull(amazonKinesisAnalyticsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonKinesisAnalyticsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKinesisAnalyticsV2Client()
    {
        var kinesisAnalyticsV2Client = Session.CreateClientByInterface<IAmazonKinesisAnalyticsV2>();

        Assert.NotNull(kinesisAnalyticsV2Client);
        AssertAmazonClient.AssertClientConfiguration(kinesisAnalyticsV2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAmplifyClient()
    {
        var amazonAmplifyClient = Session.CreateClientByInterface<IAmazonAmplify>();

        Assert.NotNull(amazonAmplifyClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAmplifyClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKafkaClient()
    {
        var amazonKafkaClient = Session.CreateClientByInterface<IAmazonKafka>();

        Assert.NotNull(amazonKafkaClient);
        AssertAmazonClient.AssertClientConfiguration(amazonKafkaClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRedshiftDataAPIServiceClient()
    {
        var amazonRedshiftDataApiServiceClient = Session.CreateClientByInterface<IAmazonRedshiftDataAPIService>();

        Assert.NotNull(amazonRedshiftDataApiServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRedshiftDataApiServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonApiGatewayManagementApiClient()
    {
        var amazonApiGatewayManagementApiClient = Session.CreateClientByInterface<IAmazonApiGatewayManagementApi>();

        Assert.NotNull(amazonApiGatewayManagementApiClient);
        AssertAmazonClient.AssertClientConfiguration(amazonApiGatewayManagementApiClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonTimestreamQueryClient()
    {
        var amazonTimestreamQueryClient = Session.CreateClientByInterface<IAmazonTimestreamQuery>();

        Assert.NotNull(amazonTimestreamQueryClient);
        AssertAmazonClient.AssertClientConfiguration(amazonTimestreamQueryClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonTimestreamWriteClient()
    {
        var amazonTimestreamWriteClient = Session.CreateClientByInterface<IAmazonTimestreamWrite>();

        Assert.NotNull(amazonTimestreamWriteClient);
        AssertAmazonClient.AssertClientConfiguration(amazonTimestreamWriteClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonS3ControlClient()
    {
        var amazonS3ControlClient = Session.CreateClientByInterface<IAmazonS3Control>();

        Assert.NotNull(amazonS3ControlClient);
        AssertAmazonClient.AssertClientConfiguration(amazonS3ControlClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticLoadBalancingV2Client()
    {
        var amazonElasticLoadBalancingV2Client = Session.CreateClientByInterface<IAmazonElasticLoadBalancingV2>();

        Assert.NotNull(amazonElasticLoadBalancingV2Client);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticLoadBalancingV2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSupportClient()
    {
        var amazonSupportClient = Session.CreateClientByInterface<IAmazonAWSSupport>();

        Assert.NotNull(amazonSupportClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSupportClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonNeptuneClient()
    {
        var amazonNeptuneClient = Session.CreateClientByInterface<IAmazonNeptune>();

        Assert.NotNull(amazonNeptuneClient);
        AssertAmazonClient.AssertClientConfiguration(amazonNeptuneClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonDocDBClient()
    {
        var amazonDocDbClient = Session.CreateClientByInterface<IAmazonDocDB>();

        Assert.NotNull(amazonDocDbClient);
        AssertAmazonClient.AssertClientConfiguration(amazonDocDbClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonServiceDiscoveryClient()
    {
        var amazonServiceDiscoveryClient = Session.CreateClientByInterface<IAmazonServiceDiscovery>();

        Assert.NotNull(amazonServiceDiscoveryClient);
        AssertAmazonClient.AssertClientConfiguration(amazonServiceDiscoveryClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonServerlessApplicationRepositoryClient()
    {
        var amazonServiceServerlessApplicationRepositoryClient = Session.CreateClientByInterface<IAmazonServerlessApplicationRepository>();

        Assert.NotNull(amazonServiceServerlessApplicationRepositoryClient);
        AssertAmazonClient.AssertClientConfiguration(amazonServiceServerlessApplicationRepositoryClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAppConfigClient()
    {
        var amazonAppConfigClient = Session.CreateClientByInterface<IAmazonAppConfig>();

        Assert.NotNull(amazonAppConfigClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAppConfigClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCostExplorerClient()
    {
        var amazonCostExplorerClient = Session.CreateClientByInterface<IAmazonCostExplorer>();

        Assert.NotNull(amazonCostExplorerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonCostExplorerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMediaConvertClient()
    {
        var amazonMediaConvertClient = Session.CreateClientByInterface<IAmazonMediaConvert>();

        Assert.NotNull(amazonMediaConvertClient);
        AssertAmazonClient.AssertClientConfiguration(amazonMediaConvertClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonResourceGroupsTaggingAPIClient()
    {
        var amazonResourceGroupsTaggingApiClient = Session.CreateClientByInterface<IAmazonResourceGroupsTaggingAPI>();

        Assert.NotNull(amazonResourceGroupsTaggingApiClient);
        AssertAmazonClient.AssertClientConfiguration(amazonResourceGroupsTaggingApiClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonResourceGroupsClient()
    {
        var amazonResourceGroupsClient = Session.CreateClientByInterface<IAmazonResourceGroups>();

        Assert.NotNull(amazonResourceGroupsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonResourceGroupsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticFileSystemClient()
    {
        var amazonElasticFileSystemClient = Session.CreateClientByInterface<IAmazonElasticFileSystem>();

        Assert.NotNull(amazonElasticFileSystemClient);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticFileSystemClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonBackupClient()
    {
        var amazonBackupClient = Session.CreateClientByInterface<IAmazonBackup>();

        Assert.NotNull(amazonBackupClient);
        AssertAmazonClient.AssertClientConfiguration(amazonBackupClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonLakeFormationClient()
    {
        var amazonLakeFormationClient = Session.CreateClientByInterface<IAmazonLakeFormation>();

        Assert.NotNull(amazonLakeFormationClient);
        AssertAmazonClient.AssertClientConfiguration(amazonLakeFormationClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonWAFClient()
    {
        var amazonWafClient = Session.CreateClientByInterface<IAmazonWAF>();

        Assert.NotNull(amazonWafClient);
        AssertAmazonClient.AssertClientConfiguration(amazonWafClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonWAFV2Client()
    {
        var amazonWafV2Client = Session.CreateClientByInterface<IAmazonWAFV2>();

        Assert.NotNull(amazonWafV2Client);
        AssertAmazonClient.AssertClientConfiguration(amazonWafV2Client);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonConfigServiceClient()
    {
        var amazonConfigServiceClient = Session.CreateClientByInterface<IAmazonConfigService>();

        Assert.NotNull(amazonConfigServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonConfigServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMWAAClient()
    {
        var amazonMwaaClient = Session.CreateClientByInterface<IAmazonMWAA>();

        Assert.NotNull(amazonMwaaClient);
        AssertAmazonClient.AssertClientConfiguration(amazonMwaaClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonFISClient()
    {
        var amazonFisClient = Session.CreateClientByInterface<IAmazonFIS>();

        Assert.NotNull(amazonFisClient);
        AssertAmazonClient.AssertClientConfiguration(amazonFisClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAWSMarketplaceMeteringClient()
    {
        var awsMarketplaceMeteringClient = Session.CreateClientByInterface<IAmazonAWSMarketplaceMetering>();

        Assert.NotNull(awsMarketplaceMeteringClient);
        AssertAmazonClient.AssertClientConfiguration(awsMarketplaceMeteringClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonTranscribeServiceClient()
    {
        var amazonTranscribeServiceClient = Session.CreateClientByInterface<IAmazonTranscribeService>();

        Assert.NotNull(amazonTranscribeServiceClient);
        AssertAmazonClient.AssertClientConfiguration(amazonTranscribeServiceClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMQClient()
    {
        var amazonMqClient = Session.CreateClientByInterface<IAmazonMQ>();

        Assert.NotNull(amazonMqClient);
        AssertAmazonClient.AssertClientConfiguration(amazonMqClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonEMRServerlessClient()
    {
        var amazonEmrServerlessClient = Session.CreateClientByInterface<IAmazonEMRServerless>();

        Assert.NotNull(amazonEmrServerlessClient);
        AssertAmazonClient.AssertClientConfiguration(amazonEmrServerlessClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAppflowClient()
    {
        var amazonAppflowClient = Session.CreateClientByInterface<IAmazonAppflow>();

        Assert.NotNull(amazonAppflowClient);
        AssertAmazonClient.AssertClientConfiguration(amazonAppflowClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRoute53DomainsClient()
    {
        var amazonRoute53DomainsClient = Session.CreateClientByInterface<IAmazonRoute53Domains>();

        Assert.NotNull(amazonRoute53DomainsClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRoute53DomainsClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonKeyspacesClient()
    {
        var amazonKeyspacesClient = Session.CreateClientByInterface<IAmazonKeyspaces>();

        Assert.NotNull(amazonKeyspacesClient);
        AssertAmazonClient.AssertClientConfiguration(amazonKeyspacesClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSchedulerClient()
    {
        var amazonSchedulerClient = Session.CreateClientByInterface<IAmazonScheduler>();

        Assert.NotNull(amazonSchedulerClient);
        AssertAmazonClient.AssertClientConfiguration(amazonSchedulerClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonRAM()
    {
        var amazonRamClient = Session.CreateClientByInterface<IAmazonRAM>();

        Assert.NotNull(amazonRamClient);
        AssertAmazonClient.AssertClientConfiguration(amazonRamClient);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAppConfigData()
    {
        var amazonAppConfigData = Session.CreateClientByInterface<IAmazonAppConfigData>();

        Assert.NotNull(amazonAppConfigData);
        AssertAmazonClient.AssertClientConfiguration(amazonAppConfigData);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonPinpoint()
    {
        var amazonPinpoint = Session.CreateClientByInterface<IAmazonPinpoint>();

        Assert.NotNull(amazonPinpoint);
        AssertAmazonClient.AssertClientConfiguration(amazonPinpoint);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonPipes()
    {
        var amazonPipes = Session.CreateClientByInterface<IAmazonPipes>();

        Assert.NotNull(amazonPipes);
        AssertAmazonClient.AssertClientConfiguration(amazonPipes);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonAccount()
    {
        var amazonAccount = Session.CreateClientByInterface<IAmazonAccount>();

        Assert.NotNull(amazonAccount);
        AssertAmazonClient.AssertClientConfiguration(amazonAccount);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonACMPCA()
    {
        var amazonAcmpca = Session.CreateClientByInterface<IAmazonACMPCA>();

        Assert.NotNull(amazonAcmpca);
        AssertAmazonClient.AssertClientConfiguration(amazonAcmpca);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonBedrock()
    {
        var amazonBedrock = Session.CreateClientByInterface<IAmazonBedrock>();

        Assert.NotNull(amazonBedrock);
        AssertAmazonClient.AssertClientConfiguration(amazonBedrock);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCloudControlApi()
    {
        var amazonCloudControlApi = Session.CreateClientByInterface<IAmazonCloudControlApi>();

        Assert.NotNull(amazonCloudControlApi);
        AssertAmazonClient.AssertClientConfiguration(amazonCloudControlApi);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodeConnections()
    {
        var amazonCodeConnections = Session.CreateClientByInterface<IAmazonCodeConnections>();

        Assert.NotNull(amazonCodeConnections);
        AssertAmazonClient.AssertClientConfiguration(amazonCodeConnections);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodeDeploy()
    {
        var amazonCodeDeploy = Session.CreateClientByInterface<IAmazonCodeDeploy>();

        Assert.NotNull(amazonCodeDeploy);
        AssertAmazonClient.AssertClientConfiguration(amazonCodeDeploy);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodePipeline()
    {
        var amazonCodePipeline = Session.CreateClientByInterface<IAmazonCodePipeline>();

        Assert.NotNull(amazonCodePipeline);
        AssertAmazonClient.AssertClientConfiguration(amazonCodePipeline);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonElasticTranscoder()
    {
        var amazonElasticTranscoder = Session.CreateClientByInterface<IAmazonElasticTranscoder>();

        Assert.NotNull(amazonElasticTranscoder);
        AssertAmazonClient.AssertClientConfiguration(amazonElasticTranscoder);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonMemoryDB()
    {
        var amazonMemoryDb = Session.CreateClientByInterface<IAmazonMemoryDB>();

        Assert.NotNull(amazonMemoryDb);
        AssertAmazonClient.AssertClientConfiguration(amazonMemoryDb);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonShield()
    {
        var amazonShield = Session.CreateClientByInterface<IAmazonShield>();

        Assert.NotNull(amazonShield);
        AssertAmazonClient.AssertClientConfiguration(amazonShield);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonVerifiedPermissions()
    {
        var amazonVerifiedPermissions = Session.CreateClientByInterface<IAmazonVerifiedPermissions>();

        Assert.NotNull(amazonVerifiedPermissions);
        AssertAmazonClient.AssertClientConfiguration(amazonVerifiedPermissions);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonDSQL()
    {
        var amazonDSQL = Session.CreateClientByInterface<IAmazonDSQL>();

        Assert.NotNull(amazonDSQL);
        AssertAmazonClient.AssertClientConfiguration(amazonDSQL);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonS3Tables()
    {
        var amazonS3Tables = Session.CreateClientByInterface<IAmazonS3Tables>();

        Assert.NotNull(amazonS3Tables);
        AssertAmazonClient.AssertClientConfiguration(amazonS3Tables);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonBedrockRuntime()
    {
        var amazonBedrockRuntime = Session.CreateClientByInterface<IAmazonBedrockRuntime>();

        Assert.NotNull(amazonBedrockRuntime);
        AssertAmazonClient.AssertClientConfiguration(amazonBedrockRuntime);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodeArtifact()
    {
        var amazonCodeArtifact = Session.CreateClientByInterface<IAmazonCodeArtifact>();

        Assert.NotNull(amazonCodeArtifact);
        AssertAmazonClient.AssertClientConfiguration(amazonCodeArtifact);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonDatabaseMigrationService()
    {
        var amazonDatabaseMigrationService = Session.CreateClientByInterface<IAmazonDatabaseMigrationService>();

        Assert.NotNull(amazonDatabaseMigrationService);
        AssertAmazonClient.AssertClientConfiguration(amazonDatabaseMigrationService);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonIdentityStore()
    {
        var amazonIdentityStore = Session.CreateClientByInterface<IAmazonIdentityStore>();

        Assert.NotNull(amazonIdentityStore);
        AssertAmazonClient.AssertClientConfiguration(amazonIdentityStore);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonManagedBlockchain()
    {
        var amazonManagedBlockchain = Session.CreateClientByInterface<IAmazonManagedBlockchain>();

        Assert.NotNull(amazonManagedBlockchain);
        AssertAmazonClient.AssertClientConfiguration(amazonManagedBlockchain);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonSSOAdmin()
    {
        var amazonSSOAdmin = Session.CreateClientByInterface<IAmazonSSOAdmin>();

        Assert.NotNull(amazonSSOAdmin);
        AssertAmazonClient.AssertClientConfiguration(amazonSSOAdmin);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonTextract()
    {
        var amazonTextract = Session.CreateClientByInterface<IAmazonTextract>();

        Assert.NotNull(amazonTextract);
        AssertAmazonClient.AssertClientConfiguration(amazonTextract);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonLambdaWeb()
    {
        var amazonLambdaWeb = Session.CreateClientByInterface<IAmazonLambdaWeb>();

        Assert.NotNull(amazonLambdaWeb);
        AssertAmazonClient.AssertClientConfiguration(amazonLambdaWeb);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonS3Files()
    {
        var amazonS3Files = Session.CreateClientByInterface<IAmazonS3Files>();

        Assert.NotNull(amazonS3Files);
        AssertAmazonClient.AssertClientConfiguration(amazonS3Files);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonCodeBuild()
    {
        var amazonCodeBuild = Session.CreateClientByInterface<IAmazonCodeBuild>();

        Assert.NotNull(amazonCodeBuild);
        AssertAmazonClient.AssertClientConfiguration(amazonCodeBuild);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonDynamoDBStreams()
    {
        var amazonDynamoDBStreams = Session.CreateClientByInterface<IAmazonDynamoDBStreams>();

        Assert.NotNull(amazonDynamoDBStreams);
        AssertAmazonClient.AssertClientConfiguration(amazonDynamoDBStreams);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonGlacier()
    {
        var amazonGlacier = Session.CreateClientByInterface<IAmazonGlacier>();

        Assert.NotNull(amazonGlacier);
        AssertAmazonClient.AssertClientConfiguration(amazonGlacier);
    }

    [Fact]
    public void Should_Able_To_Create_AmazonApplicationAutoScaling()
    {
        var amazonApplicationAutoScaling = Session.CreateClientByInterface<IAmazonApplicationAutoScaling>();

        Assert.NotNull(amazonApplicationAutoScaling);
        AssertAmazonClient.AssertClientConfiguration(amazonApplicationAutoScaling);
    }
}
