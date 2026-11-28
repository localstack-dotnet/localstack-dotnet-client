namespace LocalStack.Client.Functional.Tests.CloudFormation;

public sealed class CloudFormationProvisioner
{
    private readonly IAmazonCloudFormation _amazonCloudFormation;
    private readonly ILogger _logger;

    public CloudFormationProvisioner(IAmazonCloudFormation amazonCloudFormation, ILogger logger)
    {
        _amazonCloudFormation = amazonCloudFormation;
        _logger = logger;
    }

    internal async Task ConfigureCloudFormationAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        try
        {
            await ProcessCloudFormationStackResourceAsync(resource, cancellationToken).ConfigureAwait(false);
            await ProcessCloudFormationTemplateResourceAsync(resource, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            resource.ProvisioningTaskCompletionSource?.TrySetCanceled(exception.CancellationToken);
            throw;
        }
        catch (Exception exception)
        {
            resource.ProvisioningTaskCompletionSource?.TrySetException(exception);
            throw;
        }
    }

    private async Task ProcessCloudFormationStackResourceAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new DescribeStacksRequest { StackName = resource.Name };
            DescribeStacksResponse? response = await _amazonCloudFormation.DescribeStacksAsync(request, cancellationToken).ConfigureAwait(false);

            Stack? stack = response.Stacks?.FirstOrDefault();

            // Capture the CloudFormation stack output parameters on to the Aspire CloudFormation resource. This
            // allows projects that have a reference to the stack have the output parameters applied to the
            // projects IConfiguration.
            if (stack is not null)
            {
                resource.Outputs = stack.Outputs;
            }
        }
        catch (AmazonCloudFormationException exception) when (
            string.Equals(exception.ErrorCode, "ValidationError", StringComparison.Ordinal) &&
            string.Equals(exception.Message, $"Stack with id {resource.Name} does not exist", StringComparison.OrdinalIgnoreCase))
        {
            // A stack may not exist yet when its template is first applied.
            return;
        }
    }

    private async Task ProcessCloudFormationTemplateResourceAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        var executor = new CloudFormationStackExecutor(_amazonCloudFormation, resource, _logger);
        Stack? stack = await executor.ExecuteTemplateAsync(cancellationToken).ConfigureAwait(false);

        if (stack != null)
        {
            _logger.LogInformation("CloudFormation stack has {Count} output parameters", stack.Outputs.Count);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                foreach (Output? output in stack.Outputs)
                {
                    _logger.LogInformation("Output Name: {Name}, Value {Value}", output.OutputKey, output.OutputValue);
                }
            }

            _logger.LogInformation("CloudFormation provisioning complete");

            resource.Outputs = stack.Outputs;
            resource.ProvisioningTaskCompletionSource?.TrySetResult();
        }
        else
        {
            throw new AwsProvisioningException("Failed to apply CloudFormation template");
        }
    }
}
