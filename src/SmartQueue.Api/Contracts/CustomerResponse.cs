using SmartQueue.Api.Models;

namespace SmartQueue.Api.Contracts;

public sealed record CustomerResponse(
    int Id,
    string Name,
    CustomerStatus Status,
    int? Position,
    int? Counter,
    DateTime CreatedAt,
    DateTime? CalledAt,
    DateTime? CompletedAt)
{
    public static CustomerResponse From(Customer customer, int? position = null) => new(
        customer.Id,
        customer.Name,
        customer.Status,
        position,
        customer.Counter,
        customer.CreatedAt,
        customer.CalledAt,
        customer.CompletedAt);
}
