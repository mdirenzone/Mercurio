namespace Dem.Api.Logs;

public sealed class ConsoleLogMiddleware(RequestDelegate next)
{
    public const string SessionHeader = "X-Console-Session";
    public const string ScreenHeader = "X-Console-Screen";

    public async Task InvokeAsync(HttpContext context, ApplicationLogService logs)
    {
        var session = context.Request.Headers[SessionHeader].ToString().Trim();
        if (session.Length is >= 8 and <= 64)
        {
            logs.SessionStarted(
                session,
                context.Request.Headers.UserAgent.ToString(),
                context.Request.Headers[ScreenHeader].ToString());
        }

        await next(context).ConfigureAwait(false);
    }
}

public sealed class ConsoleLogLifetime(ApplicationLogService logs, IHostApplicationLifetime lifetime) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        logs.ApplicationStarted();
        lifetime.ApplicationStopping.Register(logs.ApplicationEnded);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
