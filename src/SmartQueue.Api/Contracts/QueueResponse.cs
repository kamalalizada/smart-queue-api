namespace SmartQueue.Api.Contracts;

public sealed record QueueResponse(
    IReadOnlyList<CustomerResponse> Serving,
    IReadOnlyList<CustomerResponse> Waiting);
