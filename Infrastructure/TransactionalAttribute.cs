using Microsoft.AspNetCore.Mvc.Filters;

namespace Auction.Infrastructure;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TransactionalAttribute : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<AuctionDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(context.HttpContext.RequestAborted);

        var result = await next();

        if (result.Exception != null && !result.ExceptionHandled)
        {
            await transaction.RollbackAsync(context.HttpContext.RequestAborted);
        }
        else
        {
            await transaction.CommitAsync(context.HttpContext.RequestAborted);
        }
    }
}