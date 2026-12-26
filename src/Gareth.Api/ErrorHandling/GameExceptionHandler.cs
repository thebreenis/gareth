using System.Diagnostics.CodeAnalysis;
using Gareth.Api.Ggl;
using Gareth.Api.Protocol;
using Gareth.Domain.SharedKernel;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Gareth.Api.ErrorHandling;

[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "AddExceptionHandler in Program creates it.")]
internal sealed class GameExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GameExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not GameException gameException)
        {
            return false;
        }

        logger.LogWarning("{Path} rejected: {ErrorType}", httpContext.Request.Path, gameException.ErrorType);

        if (GameRoutes.IsGame(httpContext.Request.Path) && ClientErrorCodes.CodeOf(gameException.ErrorType) is { } code)
        {
            await new GameResult(new ClientErrorResponseViewModel(
                code, gameException.ErrorType.ToString(), gameException.ErrorType.GetDescription(), gameException.Details))
                .ExecuteAsync(httpContext);

            return true;
        }

        var statusCode = gameException.ErrorType is GameErrorType.AccountBalanceChanged or GameErrorType.AccountTransferChanged
            ? StatusCodes.Status409Conflict
            : StatusCodes.Status400BadRequest;
        httpContext.Response.StatusCode = statusCode;

        if (httpContext.Request.Path.StartsWithSegments(GameRoutes.GglMigration))
        {
            await httpContext.Response.WriteAsJsonAsync(
                new GglFailureResponseViewModel(GglErrorCodes.CodeOf(gameException.ErrorType), gameException.ErrorType.GetDescription()),
                GglJson.Options,
                cancellationToken);

            return true;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Type = gameException.ErrorType.ToString(),
                Title = gameException.ErrorType.GetDescription(),
                Detail = gameException.Details,
                Status = statusCode,
            },
        });
    }
}
