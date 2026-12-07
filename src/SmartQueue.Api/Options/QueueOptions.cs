using System.ComponentModel.DataAnnotations;

namespace SmartQueue.Api.Options;

public sealed class QueueOptions
{
    public const string SectionName = "Queue";

    [Range(1, 50)]
    public int CounterCount { get; init; } = 5;
}
