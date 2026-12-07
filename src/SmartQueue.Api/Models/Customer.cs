namespace SmartQueue.Api.Models;

public sealed class Customer
{
    public const int NameMaxLength = 100;

    private Customer()
    {
    }

    public int Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public CustomerStatus Status { get; private set; }
    public int? Counter { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? CalledAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    public bool CanBeCancelled => Status == CustomerStatus.Waiting;

    public static Customer Create(string name, DateTime nowUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmed = name.Trim();
        if (trimmed.Length > NameMaxLength)
        {
            throw new ArgumentException($"Name must be at most {NameMaxLength} characters.", nameof(name));
        }

        return new Customer
        {
            Name = trimmed,
            Status = CustomerStatus.Waiting,
            CreatedAt = nowUtc
        };
    }

    public void StartServing(int counter, DateTime nowUtc)
    {
        EnsureStatus(CustomerStatus.Waiting);

        Status = CustomerStatus.Serving;
        Counter = counter;
        CalledAt = nowUtc;
    }

    public void Complete(DateTime nowUtc)
    {
        EnsureStatus(CustomerStatus.Serving);

        Status = CustomerStatus.Completed;
        CompletedAt = nowUtc;
    }

    public void Cancel()
    {
        EnsureStatus(CustomerStatus.Waiting);

        Status = CustomerStatus.Cancelled;
    }

    private void EnsureStatus(CustomerStatus expected)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException(
                $"Customer {Id} is {Status}; expected {expected}.");
        }
    }
}
