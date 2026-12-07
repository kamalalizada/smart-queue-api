using System.Net;
using System.Net.Http.Json;
using SmartQueue.Api.Contracts;

namespace SmartQueue.Tests.Infrastructure;

[Collection(ApiCollection.Name)]
public abstract class IntegrationTest(ApiFixture fixture) : IAsyncLifetime
{
    protected ApiFixture Fixture { get; } = fixture;

    protected HttpClient Client => Fixture.Client;

    public Task InitializeAsync() => Fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<CustomerResponse> AddCustomerAsync(string name)
    {
        var response = await Client.PostAsJsonAsync("/api/queue", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadAsync<CustomerResponse>();
    }

    protected Task<HttpResponseMessage> CallNextAsync(int counter) =>
        Client.PostAsJsonAsync("/api/queue/next", new { counter });

    protected async Task<CustomerResponse> GetCustomerAsync(int id) =>
        await (await Client.GetAsync($"/api/queue/{id}")).ReadAsync<CustomerResponse>();
}
