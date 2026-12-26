namespace LocalStack.Client.Functional.Tests.CloudFormation;

/// <summary>AWSSDK.CloudFormation 4.1.3 exposes no waiter API; revisit these polls when the SDK adds one.</summary>
internal sealed class CloudFormationPollingDeadline : IDisposable
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private readonly CancellationToken _callerToken;
    private readonly CancellationTokenSource _timeout;
    private readonly CancellationTokenSource _linked;
    private readonly string _stackName;
    private readonly string _awaitedStatus;
    private readonly TimeSpan _duration;

    public CloudFormationPollingDeadline(string stackName, string awaitedStatus, string lastStatus, TimeSpan duration, CancellationToken callerToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        _stackName = stackName;
        _awaitedStatus = awaitedStatus;
        LastStatus = lastStatus;
        _duration = duration;
        _callerToken = callerToken;
        _timeout = new CancellationTokenSource(duration);
        _linked = CancellationTokenSource.CreateLinkedTokenSource(callerToken, _timeout.Token);
    }

    public string LastStatus { get; set; }

    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation)
    {
        try
        {
            _linked.Token.ThrowIfCancellationRequested();
            var result = await operation(_linked.Token).ConfigureAwait(false);
            _linked.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException exception) when (!_callerToken.IsCancellationRequested && _timeout.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"CloudFormation stack '{_stackName}' timed out waiting for {_awaitedStatus}; last status: {LastStatus}; duration: {_duration:c}.", exception);
        }
    }

    public void Dispose()
    {
        _linked.Dispose();
        _timeout.Dispose();
    }
}
