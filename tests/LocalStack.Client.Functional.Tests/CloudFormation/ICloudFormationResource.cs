namespace LocalStack.Client.Functional.Tests.CloudFormation;

internal interface ICloudFormationResource
{
    public string TemplatePath { get; }

    public void AddParameter(string parameterName, string parameterValue);

    public string? RoleArn { get; set; }

    public int StackPollingInterval { get; set; }

    public bool DisableDiffCheck { get; set; }

    public IList<string> DisabledCapabilities { get; }

    public IAmazonCloudFormation? CloudFormationClient { get; set; }

    public IList<Output>? Outputs { get; }

    public TaskCompletionSource? ProvisioningTaskCompletionSource { get; set; }
}
