namespace LocalStack.Client.Functional.Tests.CloudFormation;

// slopwatch-ignore: SW002 S3871 requires public exception types; remove if that rule no longer conflicts with CA1515.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Sonar rule S3871 requires exception types to be public.")]
public class AwsProvisioningException : Exception
{
    public AwsProvisioningException() : base()
    {
    }

    public AwsProvisioningException(string message) : base(message)
    {
    }

    public AwsProvisioningException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
