using System.Net;
using SmartQueue.Api.Contracts;
using SmartQueue.Api.Models;
using SmartQueue.Tests.Infrastructure;

namespace SmartQueue.Tests;

/// <summary>
/// The main requirement: parallel /next calls must never hand out the same customer twice.
/// </summary>
public sealed class ConcurrencyTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Parallel_next_on_different_counters_calls_every_customer_once()
    {
        for (var i = 1; i <= 10; i++)
        {
            await AddCustomerAsync($"Customer {i}");
        }

        var responses = await Task.WhenAll(
            Enumerable.Range(1, 5).Select(counter => CallNextAsync(counter)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var served = await Task.WhenAll(responses.Select(r => r.ReadAsync<CustomerResponse>()));

        Assert.Equal(5, served.Select(c => c.Id).Distinct().Count());
        Assert.Equal([1, 2, 3, 4, 5], served.Select(c => c.Id).Order());
        Assert.Equal([1, 2, 3, 4, 5], served.Select(c => c.Counter!.Value).Order());
    }

    [Fact]
    public async Task Many_parallel_next_calls_never_serve_a_customer_twice()
    {
        const int customers = 50;
        const int calls = 40;
        for (var i = 1; i <= customers; i++)
        {
            await AddCustomerAsync($"Customer {i}");
        }

        // 40 simultaneous calls spread over 5 counters, so each counter is also hit 8 times at once.
        var responses = await Task.WhenAll(
            Enumerable.Range(0, calls).Select(i => CallNextAsync(counter: i % 5 + 1)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var servedIds = (await Task.WhenAll(responses.Select(r => r.ReadAsync<CustomerResponse>())))
            .Select(c => c.Id)
            .ToList();

        Assert.Equal(calls, servedIds.Distinct().Count());

        var queue = await (await Client.GetAsync("/api/queue")).ReadAsync<QueueResponse>();
        Assert.Equal(5, queue.Serving.Count);
        Assert.Equal([1, 2, 3, 4, 5], queue.Serving.Select(c => c.Counter!.Value));
        Assert.Equal(customers - calls, queue.Waiting.Count);
    }

    [Fact]
    public async Task Parallel_next_on_the_same_counter_keeps_one_serving_customer()
    {
        for (var i = 1; i <= 10; i++)
        {
            await AddCustomerAsync($"Customer {i}");
        }

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => CallNextAsync(counter: 1)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var servedIds = (await Task.WhenAll(responses.Select(r => r.ReadAsync<CustomerResponse>())))
            .Select(c => c.Id);
        Assert.Equal(10, servedIds.Distinct().Count());

        var queue = await (await Client.GetAsync("/api/queue")).ReadAsync<QueueResponse>();
        Assert.Single(queue.Serving);
        Assert.Empty(queue.Waiting);
    }

    [Fact]
    public async Task Parallel_delete_and_next_never_leave_a_cancelled_customer_serving()
    {
        for (var round = 0; round < 20; round++)
        {
            await Fixture.ResetDatabaseAsync();
            var customer = await AddCustomerAsync("Race");

            // Both requests are started before either is awaited, so they run at the same time.
            var nextTask = CallNextAsync(counter: 1);
            var deleteTask = Client.DeleteAsync($"/api/queue/{customer.Id}");
            var next = await nextTask;
            var delete = await deleteTask;

            var final = await GetCustomerAsync(customer.Id);
            if (delete.StatusCode == HttpStatusCode.NoContent)
            {
                // Delete won: /next must have found nobody.
                Assert.Equal(CustomerStatus.Cancelled, final.Status);
                Assert.Equal(HttpStatusCode.NoContent, next.StatusCode);
            }
            else
            {
                // /next won: delete must be rejected, customer stays served.
                Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
                Assert.Equal(CustomerStatus.Serving, final.Status);
            }
        }
    }
}
