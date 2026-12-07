using System.ComponentModel.DataAnnotations;
using SmartQueue.Api.Models;

namespace SmartQueue.Api.Contracts;

public sealed record CreateCustomerRequest(
    [Required, StringLength(Customer.NameMaxLength)] string Name);
