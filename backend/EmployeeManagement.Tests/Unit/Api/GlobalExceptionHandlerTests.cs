using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;

namespace EmployeeManagement.Tests.Unit.Api;

/// <summary>The API's last-resort exception mapping (PLAN §6.4, §8 "No error leakage").</summary>
public sealed class GlobalExceptionHandlerTests
{
    private readonly RecordingLogger _logger = new();

    [Fact]
    public async Task TryHandle_CancelledBecauseTheClientDisconnected_Returns499WithNoBodyAndLogsInformation()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = NewContext(aborted.Token);

        var handled = await CreateHandler().TryHandleAsync(context, new OperationCanceledException(aborted.Token), CancellationToken.None);

        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(499);
        context.Response.Body.Length.Should().Be(0);
        _logger.Levels.Should().Equal(LogLevel.Information);
    }

    [Fact]
    public async Task TryHandle_CancelledWhileTheClientIsStillConnected_IsAServerError()
    {
        var context = NewContext(CancellationToken.None);

        await CreateHandler().TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        _logger.Levels.Should().Equal(LogLevel.Error);
    }

    [Fact]
    public async Task TryHandle_ConcurrencyConflict_Returns409WithTheConcurrencyCode()
    {
        var context = NewContext(CancellationToken.None);

        await CreateHandler().TryHandleAsync(context, new ConcurrencyConflictException("changed", new InvalidOperationException()), CancellationToken.None);

        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        context.Response.Body.Position = 0;
        (await new StreamReader(context.Response.Body).ReadToEndAsync()).Should().Contain(ErrorCodes.ConcurrencyConflict);
    }

    private static DefaultHttpContext NewContext(CancellationToken requestAborted) => new()
    {
        RequestAborted = requestAborted,
        Request = { Method = "POST", Path = "/api/attendance/check-in" },
        Response = { Body = new MemoryStream() },
    };

    private GlobalExceptionHandler CreateHandler()
    {
        var environment = new Mock<IHostEnvironment>();
        environment.Setup(e => e.EnvironmentName).Returns(Environments.Production);
        return new GlobalExceptionHandler(_logger, environment.Object);
    }

    private sealed class RecordingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Add(logLevel);
    }
}
