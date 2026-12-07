namespace SmartQueue.Api.Contracts;

// The valid range depends on configuration (QueueOptions.CounterCount), so it is checked in the controller.
public sealed record CallNextRequest(int Counter);
