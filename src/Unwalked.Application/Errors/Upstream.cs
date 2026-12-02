namespace Unwalked.Application.Errors;

public static class Upstream
{
    public static async Task<T> CallAsync<T>(Func<Task<T>> call, string unavailableMessage, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new ServiceUnavailableException(unavailableMessage);
        }
    }
}
