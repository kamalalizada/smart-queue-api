using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartQueue.Api.Contracts;
using SmartQueue.Api.Options;
using SmartQueue.Api.Services;

namespace SmartQueue.Api.Controllers;

[ApiController]
[Route("api/queue")]
[Produces("application/json")]
public sealed class QueueController(QueueService queue, IOptions<QueueOptions> options) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Add(CreateCustomerRequest request, CancellationToken ct)
    {
        var customer = await queue.AddAsync(request.Name, ct);
        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
    }

    [HttpGet]
    [ProducesResponseType<QueueResponse>(StatusCodes.Status200OK)]
    public async Task<QueueResponse> GetQueue(CancellationToken ct) =>
        await queue.GetQueueAsync(ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var customer = await queue.GetByIdAsync(id, ct);
        return customer is null ? CustomerNotFound(id) : Ok(customer);
    }

    [HttpPost("next")]
    [ProducesResponseType<CustomerResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CallNext(CallNextRequest request, CancellationToken ct)
    {
        var counterCount = options.Value.CounterCount;
        if (request.Counter < 1 || request.Counter > counterCount)
        {
            ModelState.AddModelError(nameof(request.Counter), $"Counter must be between 1 and {counterCount}.");
            return ValidationProblem(ModelState);
        }

        var customer = await queue.CallNextAsync(request.Counter, ct);
        return customer is null ? NoContent() : Ok(customer);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct) =>
        await queue.CancelAsync(id, ct) switch
        {
            CancelResult.Cancelled => NoContent(),
            CancelResult.NotFound => CustomerNotFound(id),
            CancelResult.NotWaiting => Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Customer cannot be removed",
                detail: $"Customer {id} is no longer waiting."),
            _ => throw new UnreachableException()
        };

    private ObjectResult CustomerNotFound(int id) => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Customer not found",
        detail: $"Customer {id} does not exist.");
}
