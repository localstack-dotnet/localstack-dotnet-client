namespace LocalStack.Client.Enums;

public class AwsServiceEndpointMetadata
{
    private const string CommonEndpointPattern = "{0}://{1}:{2}";

    public static readonly AwsServiceEndpointMetadata ApiGateway = new("API Gateway", "apigateway", AwsService.ApiGateway);
    public static readonly AwsServiceEndpointMetadata ApiGatewayV2 = new("ApiGatewayV2", "apigatewayv2", AwsService.ApiGatewayV2);
    public static readonly AwsServiceEndpointMetadata Kinesis = new("Kinesis", "kinesis", AwsService.Kinesis);
    public static readonly AwsServiceEndpointMetadata DynamoDb = new("DynamoDB", "dynamodb", AwsService.DynamoDb);
    public static readonly AwsServiceEndpointMetadata DynamoDbStreams = new("DynamoDB Streams", "dynamodbstreams", AwsService.DynamoDbStreams);
    public static readonly AwsServiceEndpointMetadata ElasticSearch = new("Elasticsearch Service", "elasticsearch", AwsService.ElasticSearch);
    public static readonly AwsServiceEndpointMetadata OpenSearch = new("OpenSearch", "opensearch", AwsService.OpenSearch);
    public static readonly AwsServiceEndpointMetadata S3 = new("S3", "s3", AwsService.S3);
    public static readonly AwsServiceEndpointMetadata Firehose = new("Firehose", "firehose", AwsService.Firehose);
    public static readonly AwsServiceEndpointMetadata Lambda = new("Lambda", "lambda", AwsService.Lambda);
    public static readonly AwsServiceEndpointMetadata Sns = new("SNS", "sns", AwsService.Sns);
    public static readonly AwsServiceEndpointMetadata Sqs = new("SQS", "sqs", AwsService.Sqs);
    public static readonly AwsServiceEndpointMetadata Redshift = new("Redshift", "redshift", AwsService.Redshift);
    public static readonly AwsServiceEndpointMetadata RedshiftData = new("Redshift Data", "redshift-data", AwsService.RedshiftData);
    public static readonly AwsServiceEndpointMetadata Es = new("ES", "es", AwsService.Es);
    public static readonly AwsServiceEndpointMetadata Ses = new("SES", "ses", AwsService.Ses);
    public static readonly AwsServiceEndpointMetadata Sesv2 = new("SESv2", "sesv2", AwsService.Sesv2);
    public static readonly AwsServiceEndpointMetadata Route53 = new("Route 53", "route53", AwsService.Route53);
    public static readonly AwsServiceEndpointMetadata Route53Resolver = new("Route53Resolver", "route53resolver", AwsService.Route53Resolver);
    public static readonly AwsServiceEndpointMetadata Route53Domains  = new("Route 53 Domains", "route53domains", AwsService.Route53Domains);
    public static readonly AwsServiceEndpointMetadata CloudFormation = new("CloudFormation", "cloudformation", AwsService.CloudFormation);
    public static readonly AwsServiceEndpointMetadata CloudWatch = new("CloudWatch", "cloudwatch", AwsService.CloudWatch);
    public static readonly AwsServiceEndpointMetadata Ssm = new("SSM", "ssm", AwsService.Ssm);
    public static readonly AwsServiceEndpointMetadata SecretsManager = new("Secrets Manager", "secretsmanager", AwsService.SecretsManager);
    public static readonly AwsServiceEndpointMetadata StepFunctions = new("SFN", "stepfunctions", AwsService.StepFunctions);
    public static readonly AwsServiceEndpointMetadata Logs = new("CloudWatch Logs", "logs", AwsService.Logs);
    public static readonly AwsServiceEndpointMetadata Events = new("CloudWatch Events", "events", AwsService.Events);
    public static readonly AwsServiceEndpointMetadata Elb = new("Elastic Load Balancing", "elb", AwsService.Elb);
    public static readonly AwsServiceEndpointMetadata Iot = new("IoT", "iot", AwsService.Iot);
    public static readonly AwsServiceEndpointMetadata IoTAnalytics = new("IoTAnalytics", "iotanalytics", AwsService.IoTAnalytics);
    public static readonly AwsServiceEndpointMetadata IoTEvents = new("IoT Events", "iotevents", AwsService.IoTEvents);
    public static readonly AwsServiceEndpointMetadata IoTEventsData = new("IoT Events Data", "iotevents-data", AwsService.IoTEventsData);
    public static readonly AwsServiceEndpointMetadata IoTWireless = new("IoT Wireless", "iotwireless", AwsService.IoTWireless);
    public static readonly AwsServiceEndpointMetadata IoTDataPlane = new("IoT Data Plane", "iot-data", AwsService.IoTDataPlane);
    public static readonly AwsServiceEndpointMetadata IoTJobsDataPlane = new("IoT Jobs Data Plane", "iot-jobs-data", AwsService.IoTJobsDataPlane);
    public static readonly AwsServiceEndpointMetadata CognitoIdp = new("Cognito Identity Provider", "cognito-idp", AwsService.CognitoIdp);
    public static readonly AwsServiceEndpointMetadata CognitoIdentity = new("Cognito Identity", "cognito-identity", AwsService.CognitoIdentity);
    public static readonly AwsServiceEndpointMetadata Sts = new("STS", "sts", AwsService.Sts);
    public static readonly AwsServiceEndpointMetadata Iam = new("IAM", "iam", AwsService.Iam);
    public static readonly AwsServiceEndpointMetadata Rds = new("RDS", "rds", AwsService.Rds);
    public static readonly AwsServiceEndpointMetadata RdsData = new("RDS Data", "rds-data", AwsService.RdsData);
    public static readonly AwsServiceEndpointMetadata CloudSearch = new("CloudSearch", "cloudsearch", AwsService.CloudSearch);
    public static readonly AwsServiceEndpointMetadata Swf = new("SWF", "swf", AwsService.Swf);
    public static readonly AwsServiceEndpointMetadata Ec2 = new("EC2", "ec2", AwsService.Ec2);
    public static readonly AwsServiceEndpointMetadata ElastiCache = new("ElastiCache", "elasticache", AwsService.ElastiCache);
    public static readonly AwsServiceEndpointMetadata Kms = new("KMS", "kms", AwsService.Kms);
    public static readonly AwsServiceEndpointMetadata Emr = new("EMR", "emr", AwsService.Emr);
    public static readonly AwsServiceEndpointMetadata Ecs = new("ECS", "ecs", AwsService.Ecs);
    public static readonly AwsServiceEndpointMetadata Eks = new("EKS", "eks", AwsService.Eks);
    public static readonly AwsServiceEndpointMetadata XRay = new("XRay", "xray", AwsService.XRay);
    public static readonly AwsServiceEndpointMetadata ElasticBeanstalk = new("Elastic Beanstalk", "elasticbeanstalk", AwsService.ElasticBeanstalk);
    public static readonly AwsServiceEndpointMetadata AppSync = new("AppSync", "appsync", AwsService.AppSync);
    public static readonly AwsServiceEndpointMetadata CloudFront = new("CloudFront", "cloudfront", AwsService.CloudFront);
    public static readonly AwsServiceEndpointMetadata Athena = new("Athena", "athena", AwsService.Athena);
    public static readonly AwsServiceEndpointMetadata Glue = new("Glue", "glue", AwsService.Glue);
    public static readonly AwsServiceEndpointMetadata SageMaker = new("SageMaker", "sagemaker", AwsService.SageMaker);
    public static readonly AwsServiceEndpointMetadata SageMakerRuntime = new("SageMaker Runtime", "sagemaker-runtime", AwsService.SageMakerRuntime);
    public static readonly AwsServiceEndpointMetadata Ecr = new("ECR", "ecr", AwsService.Ecr);
    public static readonly AwsServiceEndpointMetadata Qldb = new("QLDB", "qldb", AwsService.Qldb);
    public static readonly AwsServiceEndpointMetadata QldbSession = new("QLDB Session", "qldb-session", AwsService.QldbSession);
    public static readonly AwsServiceEndpointMetadata CloudTrail = new("CloudTrail", "cloudtrail", AwsService.CloudTrail);
    public static readonly AwsServiceEndpointMetadata Glacier = new("Glacier", "glacier", AwsService.Glacier);
    public static readonly AwsServiceEndpointMetadata Batch = new("Batch", "batch", AwsService.Batch);
    public static readonly AwsServiceEndpointMetadata Organizations = new("Organizations", "organizations", AwsService.Organizations);
    public static readonly AwsServiceEndpointMetadata AutoScaling = new("Auto Scaling", "autoscaling", AwsService.AutoScaling);
    public static readonly AwsServiceEndpointMetadata MediaStore = new("MediaStore", "mediastore", AwsService.MediaStore);
    public static readonly AwsServiceEndpointMetadata MediaStoreData = new("MediaStore Data", "mediastore-data", AwsService.MediaStoreData);
    public static readonly AwsServiceEndpointMetadata Transfer = new("Transfer", "transfer", AwsService.Transfer);
    public static readonly AwsServiceEndpointMetadata Acm = new("ACM", "acm", AwsService.Acm);
    public static readonly AwsServiceEndpointMetadata CodeCommit = new("CodeCommit", "codecommit", AwsService.CodeCommit);
    public static readonly AwsServiceEndpointMetadata KinesisAnalytics = new("Kinesis Analytics", "kinesisanalytics", AwsService.KinesisAnalytics);
    public static readonly AwsServiceEndpointMetadata KinesisAnalyticsV2 = new("Kinesis Analytics V2", "kinesisanalyticsv2", AwsService.KinesisAnalyticsV2);
    public static readonly AwsServiceEndpointMetadata Amplify = new("Amplify", "amplify", AwsService.Amplify);
    public static readonly AwsServiceEndpointMetadata ApplicationAutoscaling = new("Application Auto Scaling", "application-autoscaling", AwsService.ApplicationAutoscaling);
    public static readonly AwsServiceEndpointMetadata Kafka = new("Kafka", "kafka", AwsService.Kafka);
    public static readonly AwsServiceEndpointMetadata ApiGatewayManagementApi = new("ApiGatewayManagementApi", "apigatewaymanagementapi", AwsService.ApiGatewayManagementApi);
    public static readonly AwsServiceEndpointMetadata TimeStreamQuery = new("Timestream Query", "timestream-query", AwsService.TimeStreamQuery);
    public static readonly AwsServiceEndpointMetadata TimeStreamWrite = new("Timestream Write", "timestream-write", AwsService.TimeStreamWrite);
    public static readonly AwsServiceEndpointMetadata S3Control = new("S3 Control", "s3control", AwsService.S3Control);
    public static readonly AwsServiceEndpointMetadata ElbV2 = new("Elastic Load Balancing v2", "elbv2", AwsService.ElbV2);
    public static readonly AwsServiceEndpointMetadata Support = new("Support", "support", AwsService.Support);
    public static readonly AwsServiceEndpointMetadata Neptune = new("Neptune", "neptune", AwsService.Neptune);
    public static readonly AwsServiceEndpointMetadata DocDb = new("DocDB", "docdb", AwsService.DocDb);
    public static readonly AwsServiceEndpointMetadata ServiceDiscovery = new("ServiceDiscovery", "servicediscovery", AwsService.ServiceDiscovery);
    public static readonly AwsServiceEndpointMetadata ServerlessApplicationRepository = new("ServerlessApplicationRepository", "serverlessrepo", AwsService.ServerlessApplicationRepository);
    public static readonly AwsServiceEndpointMetadata AppConfig = new("AppConfig", "appconfig", AwsService.AppConfig);
    public static readonly AwsServiceEndpointMetadata CostExplorer = new("Cost Explorer", "ce", AwsService.CostExplorer);
    public static readonly AwsServiceEndpointMetadata MediaConvert = new("MediaConvert", "mediaconvert", AwsService.MediaConvert);
    public static readonly AwsServiceEndpointMetadata ResourceGroupsTaggingApi = new("Resource Groups Tagging API", "resourcegroupstaggingapi", AwsService.ResourceGroupsTaggingApi);
    public static readonly AwsServiceEndpointMetadata ResourceGroups = new("Resource Groups", "resource-groups", AwsService.ResourceGroups);
    public static readonly AwsServiceEndpointMetadata Efs = new("EFS", "efs", AwsService.Efs);
    public static readonly AwsServiceEndpointMetadata Backup = new("Backup", "backup", AwsService.Backup);
    public static readonly AwsServiceEndpointMetadata LakeFormation = new("LakeFormation", "lakeformation", AwsService.LakeFormation);
    public static readonly AwsServiceEndpointMetadata Waf = new("WAF", "waf", AwsService.Waf);
    public static readonly AwsServiceEndpointMetadata WafV2 = new("WAFV2", "wafv2", AwsService.WafV2);
    public static readonly AwsServiceEndpointMetadata ConfigService = new("Config Service", "config", AwsService.ConfigService);
    public static readonly AwsServiceEndpointMetadata Mwaa = new("MWAA", "mwaa", AwsService.Mwaa);
    public static readonly AwsServiceEndpointMetadata EventBridge = new("EventBridge", "eventbridge", AwsService.EventBridge);
    public static readonly AwsServiceEndpointMetadata Fis = new("fis", "fis", AwsService.Fis);
    public static readonly AwsServiceEndpointMetadata MarketplaceMetering = new("Marketplace Metering", "meteringmarketplace", AwsService.MarketplaceMetering);
    public static readonly AwsServiceEndpointMetadata Transcribe = new("Transcribe", "transcribe", AwsService.Transcribe);
    public static readonly AwsServiceEndpointMetadata Mq = new("mq", "mq", AwsService.Mq);
    public static readonly AwsServiceEndpointMetadata EmrServerless = new("EMR Serverless", "emr-serverless", AwsService.EmrServerless);
    public static readonly AwsServiceEndpointMetadata Appflow = new("Appflow", "appflow", AwsService.Appflow);
    public static readonly AwsServiceEndpointMetadata Keyspaces = new("Keyspaces", "keyspaces", AwsService.Keyspaces);
    public static readonly AwsServiceEndpointMetadata Scheduler = new("Scheduler", "scheduler", AwsService.Scheduler);
    public static readonly AwsServiceEndpointMetadata Ram = new("RAM", "ram", AwsService.Ram);
    public static readonly AwsServiceEndpointMetadata AppConfigData = new("AppConfigData", "appconfigdata", AwsService.AppConfigData);
    public static readonly AwsServiceEndpointMetadata Pinpoint = new("Pinpoint", "pinpoint", AwsService.Pinpoint);
    public static readonly AwsServiceEndpointMetadata Pipes = new("Pipes", "pipes", AwsService.Pipes);
    public static readonly AwsServiceEndpointMetadata Account = new("Account", "account", AwsService.Account);
    public static readonly AwsServiceEndpointMetadata ACMPCA = new("ACM PCA", "acm-pca", AwsService.ACMPCA);
    public static readonly AwsServiceEndpointMetadata Bedrock = new("Bedrock", "bedrock", AwsService.Bedrock);
    public static readonly AwsServiceEndpointMetadata CloudControl = new("CloudControl", "cloudcontrol", AwsService.CloudControl);
    public static readonly AwsServiceEndpointMetadata CodeBuild = new("CodeBuild", "codebuild", AwsService.CodeBuild);
    public static readonly AwsServiceEndpointMetadata CodeConnections = new("CodeConnections", "codeconnections", AwsService.CodeConnections);
    public static readonly AwsServiceEndpointMetadata CodeDeploy = new("CodeDeploy", "codedeploy", AwsService.CodeDeploy);
    public static readonly AwsServiceEndpointMetadata CodePipeline = new("CodePipeline", "codepipeline", AwsService.CodePipeline);
    public static readonly AwsServiceEndpointMetadata ElasticTranscoder = new("Elastic Transcoder", "elastictranscoder", AwsService.ElasticTranscoder);
    public static readonly AwsServiceEndpointMetadata MemoryDb = new("MemoryDB", "memorydb", AwsService.MemoryDb);
    public static readonly AwsServiceEndpointMetadata Shield = new("Shield", "shield", AwsService.Shield);
    public static readonly AwsServiceEndpointMetadata VerifiedPermissions = new("VerifiedPermissions", "verifiedpermissions", AwsService.VerifiedPermissions);
    public static readonly AwsServiceEndpointMetadata Dsql = new("DSQL", "dsql", AwsService.Dsql);
    public static readonly AwsServiceEndpointMetadata S3Tables = new("S3Tables", "s3tables", AwsService.S3Tables);
    public static readonly AwsServiceEndpointMetadata BedrockRuntime = new("Bedrock Runtime", "bedrock-runtime", AwsService.BedrockRuntime);
    public static readonly AwsServiceEndpointMetadata CodeArtifact = new("codeartifact", "codeartifact", AwsService.CodeArtifact);
    public static readonly AwsServiceEndpointMetadata DatabaseMigrationService = new("Database Migration Service", "dms", AwsService.DatabaseMigrationService);
    public static readonly AwsServiceEndpointMetadata IdentityStore = new("identitystore", "identitystore", AwsService.IdentityStore);
    public static readonly AwsServiceEndpointMetadata ManagedBlockchain = new("ManagedBlockchain", "managedblockchain", AwsService.ManagedBlockchain);
    public static readonly AwsServiceEndpointMetadata SsoAdmin = new("SSO Admin", "sso-admin", AwsService.SsoAdmin);
    public static readonly AwsServiceEndpointMetadata Textract = new("Textract", "textract", AwsService.Textract);
    public static readonly AwsServiceEndpointMetadata LambdaWeb = new("Lambda Web", "lambda-web", AwsService.LambdaWeb);
    public static readonly AwsServiceEndpointMetadata S3Files = new("S3Files", "s3files", AwsService.S3Files);

    public static readonly AwsServiceEndpointMetadata[] All =
    [
        ApiGateway, ApiGatewayV2, Kinesis, DynamoDb, DynamoDbStreams, ElasticSearch, OpenSearch, S3, Firehose, Lambda, Sns, Sqs, Redshift, RedshiftData, Es, Ses, Sesv2, Route53, Route53Resolver, CloudFormation,
        CloudWatch, Ssm, SecretsManager, StepFunctions, Logs, Events, Elb, Iot, IoTAnalytics, IoTEvents, IoTEventsData, IoTWireless, IoTDataPlane, IoTJobsDataPlane, CognitoIdp, CognitoIdentity, Sts,
        Iam, Rds, RdsData, CloudSearch, Swf, Ec2, ElastiCache, Kms, Emr, Ecs, Eks, XRay, ElasticBeanstalk, AppSync, CloudFront, Athena, Glue, SageMaker, SageMakerRuntime, Ecr, Qldb, QldbSession,
        CloudTrail, Glacier, Batch, Organizations, AutoScaling, MediaStore, MediaStoreData, Transfer, Acm, CodeCommit, KinesisAnalytics, KinesisAnalyticsV2, Amplify, ApplicationAutoscaling, Kafka, ApiGatewayManagementApi,
        TimeStreamQuery, TimeStreamWrite, S3Control, ElbV2, Support, Neptune, DocDb, ServiceDiscovery, ServerlessApplicationRepository, AppConfig, CostExplorer, MediaConvert, ResourceGroupsTaggingApi,
        ResourceGroups, Efs, Backup, LakeFormation, Waf, WafV2, ConfigService, Mwaa, EventBridge, Fis, MarketplaceMetering, Transcribe, Mq, EmrServerless, Appflow, Route53Domains, Keyspaces, Scheduler, Ram, AppConfigData,
        Pinpoint, Pipes, Account, ACMPCA, Bedrock, CloudControl, CodeBuild, CodeConnections, CodeDeploy, CodePipeline, ElasticTranscoder, MemoryDb, Shield, VerifiedPermissions,
        Dsql, S3Tables, BedrockRuntime, CodeArtifact, DatabaseMigrationService, IdentityStore, ManagedBlockchain, SsoAdmin, Textract, LambdaWeb, S3Files,
    ];

    private AwsServiceEndpointMetadata(string serviceId, string cliName, AwsService @enum)
    {
        ServiceId = serviceId;
        CliName = cliName;
        Enum = @enum;
    }

    public string ServiceId { get; }

    public string CliName { get; }

    public string EndPointPattern { get; } = CommonEndpointPattern;

    public AwsService Enum { get; }

    public static AwsServiceEndpointMetadata? ByName(string name)
    {
        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        return All.SingleOrDefault(service => string.Equals(service.ServiceId, name, StringComparison.Ordinal));
    }

    public static AwsServiceEndpointMetadata? ByEnum(AwsService @enum)
    {
        return All.SingleOrDefault(service => service.Enum == @enum);
    }

    public Uri GetServiceUrl(string proto, string host, int? port = null) => CreateServiceUrl(proto, host, port ?? Constants.EdgePort, EndPointPattern);

    internal static Uri CreateServiceUrl(string proto, string host, int port, string pattern = CommonEndpointPattern)
    {
        if (string.IsNullOrWhiteSpace(proto))
        {
            throw new ArgumentNullException(nameof(proto));
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentNullException(nameof(host));
        }

        string uriString = string.Format(CultureInfo.CurrentCulture, pattern, proto, host, port);

        return new Uri(uriString);
    }

    public override string ToString()
    {
        return $"{ServiceId} - {CliName}";
    }
}
