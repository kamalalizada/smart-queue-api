using System.Net;
using System.Net.Http.Json;
using SmartQueue.Api.Contracts;
using SmartQueue.Api.Models;
using SmartQueue.Tests.Infrastructure;

namespace SmartQueue.Tests;

public sealed class QueueEndpointsTests(ApiFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Add_returns_created_customer_with_position()
    {
        await AddCustomerAsync("Aysel");

        var response = await Client.PostAsJsonAsync("/api/queue", new { name = "  Murad  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var customer = await response.ReadAsync<CustomerResponse>();
        Assert.Equal("Murad", customer.Name);
        Assert.Equal(CustomerStatus.Waiting, customer.Status);
        Assert.Equal(2, customer.Position);
        Assert.Equal($"/api/queue/{customer.Id}", response.Headers.Location?.AbsolutePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Add_rejects_blank_name(string? name)
    {
        var response = await Client.PostAsJsonAsync("/api/queue", new { name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_rejects_too_long_name()
    {
        var response = await Client.PostAsJsonAsync("/api/queue", new { name = new string('a', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetQueue_groups_serving_and_waiting_in_order()
    {
        var aysel = await AddCustomerAsync("Aysel");
        var murad = await AddCustomerAsync("Murad");
        var leyla = await AddCustomerAsync("Leyla");
        await CallNextAsync(counter: 2);

        var queue = await (await Client.GetAsync("/api/queue")).ReadAsync<QueueResponse>();

        var serving = Assert.Single(queue.Serving);
        Assert.Equal(aysel.Id, serving.Id);
        Assert.Equal(2, serving.Counter);
        Assert.Null(serving.Position);

        Assert.Equal([murad.Id, leyla.Id], queue.Waiting.Select(c => c.Id));
        Assert.Equal([1, 2], queue.Waiting.Select(c => c.Position!.Value));
    }

    [Fact]
    public async Task GetById_returns_position_of_waiting_customer()
    {
        await AddCustomerAsync("Aysel");
        await AddCustomerAsync("Murad");
        var leyla = await AddCustomerAsync("Leyla");
        await CallNextAsync(counter: 1);

        var customer = await GetCustomerAsync(leyla.Id);

        Assert.Equal(2, customer.Position);
    }

    [Fact]
    public async Task GetById_returns_finished_customer_without_position()
    {
        var aysel = await AddCustomerAsync("Aysel");
        await CallNextAsync(counter: 1);
        await CallNextAsync(counter: 1);

        var customer = await GetCustomerAsync(aysel.Id);

        Assert.Equal(CustomerStatus.Completed, customer.Status);
        Assert.Null(customer.Position);
        Assert.NotNull(customer.CompletedAt);
    }

    [Fact]
    public async Task GetById_returns_404_for_unknown_id()
    {
        var response = await Client.GetAsync("/api/queue/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Next_serves_first_waiting_customer()
    {
        var aysel = await AddCustomerAsync("Aysel");
        await AddCustomerAsync("Murad");

        var response = await CallNextAsync(counter: 3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var served = await response.ReadAsync<CustomerResponse>();
        Assert.Equal(aysel.Id, served.Id);
        Assert.Equal(CustomerStatus.Serving, served.Status);
        Assert.Equal(3, served.Counter);
        Assert.NotNull(served.CalledAt);
    }

    [Fact]
    public async Task Next_completes_previous_customer_of_the_same_counter()
    {
        var aysel = await AddCustomerAsync("Aysel");
        var murad = await AddCustomerAsync("Murad");
        await CallNextAsync(counter: 1);

        var served = await (await CallNextAsync(counter: 1)).ReadAsync<CustomerResponse>();

        Assert.Equal(murad.Id, served.Id);
        Assert.Equal(CustomerStatus.Completed, (await GetCustomerAsync(aysel.Id)).Status);
    }

    [Fact]
    public async Task Next_does_not_touch_other_counters()
    {
        var aysel = await AddCustomerAsync("Aysel");
        await AddCustomerAsync("Murad");
        await CallNextAsync(counter: 1);

        await CallNextAsync(counter: 2);

        Assert.Equal(CustomerStatus.Serving, (await GetCustomerAsync(aysel.Id)).Status);
    }

    [Fact]
    public async Task Next_returns_204_on_empty_queue_but_still_completes_current_customer()
    {
        var aysel = await AddCustomerAsync("Aysel");
        await CallNextAsync(counter: 1);

        var response = await CallNextAsync(counter: 1);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(CustomerStatus.Completed, (await GetCustomerAsync(aysel.Id)).Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task Next_rejects_counter_outside_configured_range(int counter)
    {
        var response = await CallNextAsync(counter);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_cancels_waiting_customer_and_shifts_positions()
    {
        var aysel = await AddCustomerAsync("Aysel");
        var murad = await AddCustomerAsync("Murad");

        var response = await Client.DeleteAsync($"/api/queue/{aysel.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(CustomerStatus.Cancelled, (await GetCustomerAsync(aysel.Id)).Status);
        Assert.Equal(1, (await GetCustomerAsync(murad.Id)).Position);
    }

    [Fact]
    public async Task Delete_returns_409_for_customer_being_served()
    {
        var aysel = await AddCustomerAsync("Aysel");
        await CallNextAsync(counter: 1);

        var response = await Client.DeleteAsync($"/api/queue/{aysel.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_returns_404_for_unknown_id()
    {
        var response = await Client.DeleteAsync("/api/queue/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cancelled_customer_is_never_called()
    {
        var aysel = await AddCustomerAsync("Aysel");
        var murad = await AddCustomerAsync("Murad");
        await Client.DeleteAsync($"/api/queue/{aysel.Id}");

        var served = await (await CallNextAsync(counter: 1)).ReadAsync<CustomerResponse>();

        Assert.Equal(murad.Id, served.Id);
    }
}
