using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Application.DTOs;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Domain.Enums;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/customers")]
    public class CustomersController : ControllerBase
    {
        private readonly IFirestoreStore _store;
        private readonly ICurrentUserContext _currentUser;

        public CustomersController(IFirestoreStore store, ICurrentUserContext currentUser)
        {
            _store = store;
            _currentUser = currentUser;
        }

        [HttpGet]
        public async Task<ActionResult<List<CustomerDto>>> GetCustomers()
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            var customers = (await _store.QueryAsync<Customer>(
                FirestoreCollections.Customers,
                c => c.TenantId == _currentUser.TenantId))
                .OrderByDescending(c => c.CreatedAt)
                .ToList();

            var customerIds = customers.Select(c => c.Id).ToHashSet();

            var ccpRows = await _store.QueryAsync<CustomerCloudProvider>(
                FirestoreCollections.CustomerCloudProviders,
                ccp => customerIds.Contains(ccp.CustomerId));

            var providersById = (await _store.GetAllAsync<CloudProvider>(FirestoreCollections.CloudProviders))
                .ToDictionary(p => p.Id);

            var providersByCustomer = ccpRows
                .GroupBy(ccp => ccp.CustomerId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Where(ccp => providersById.ContainsKey(ccp.CloudProviderId))
                        .Select(ccp =>
                        {
                            var cp = providersById[ccp.CloudProviderId];
                            return new CloudProviderSummaryDto
                            {
                                Id = cp.Id,
                                Name = cp.Name,
                                Slug = cp.Slug,
                            };
                        }).ToList());

            var dtos = customers.Select(c => new CustomerDto
            {
                Id = c.Id,
                CompanyName = c.CompanyName,
                ContactName = c.ContactName,
                ContactEmail = c.ContactEmail,
                ContactPhone = c.ContactPhone,
                CustomerType = c.CustomerType,
                Industry = c.Industry,
                Notes = c.Notes,
                IsActive = c.IsActive,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt,
                CloudProviders = providersByCustomer.TryGetValue(c.Id, out var list) ? list : new List<CloudProviderSummaryDto>(),
            }).ToList();

            return Ok(dtos);
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<CustomerDto>> GetCustomer(Guid id)
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            var customer = await _store.GetByIdAsync<Customer>(FirestoreCollections.Customers, id.ToString());
            if (customer == null || customer.TenantId != _currentUser.TenantId)
            {
                return NotFound();
            }

            var providers = await GetCustomerProvidersAsync(id);

            return Ok(new CustomerDto
            {
                Id = customer.Id,
                CompanyName = customer.CompanyName,
                ContactName = customer.ContactName,
                ContactEmail = customer.ContactEmail,
                ContactPhone = customer.ContactPhone,
                CustomerType = customer.CustomerType,
                Industry = customer.Industry,
                Notes = customer.Notes,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt,
                UpdatedAt = customer.UpdatedAt,
                CloudProviders = providers,
            });
        }

        [HttpPost]
        public async Task<ActionResult<CustomerDto>> CreateCustomer([FromBody] CreateCustomerRequestDto request)
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(request.CompanyName))
            {
                return BadRequest(new { message = "El nombre de la empresa es obligatorio." });
            }

            var now = DateTime.UtcNow;
            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId,
                CompanyName = request.CompanyName.Trim(),
                ContactName = request.ContactName?.Trim() ?? string.Empty,
                ContactEmail = request.ContactEmail?.Trim() ?? string.Empty,
                ContactPhone = request.ContactPhone?.Trim(),
                CustomerType = request.CustomerType,
                Industry = request.Industry?.Trim(),
                Notes = request.Notes?.Trim(),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            await _store.UpsertAsync(FirestoreCollections.Customers, customer.Id.ToString(), customer);

            Console.WriteLine($"[CreateCustomer] CloudProviderIds count: {request.CloudProviderIds?.Count ?? 0}");
            if (request.CloudProviderIds?.Count > 0)
            {
                Console.WriteLine($"[CreateCustomer] Provider IDs received: {string.Join(", ", request.CloudProviderIds)}");

                var validProviderIds = (await _store.QueryAsync<CloudProvider>(
                    FirestoreCollections.CloudProviders,
                    p => p.IsEnabled))
                    .Select(p => p.Id)
                    .ToHashSet();

                Console.WriteLine($"[CreateCustomer] Valid provider IDs in DB: {validProviderIds.Count}");

                var newLinks = new List<(string Id, CustomerCloudProvider Entity)>();
                foreach (var providerId in request.CloudProviderIds.Distinct())
                {
                    var isValid = validProviderIds.Contains(providerId);
                    Console.WriteLine($"[CreateCustomer] Checking providerId {providerId}: valid={isValid}");
                    if (isValid)
                    {
                        var link = new CustomerCloudProvider
                        {
                            CustomerId = customer.Id,
                            CloudProviderId = providerId,
                        };
                        newLinks.Add((GetCustomerCloudProviderDocId(customer.Id, providerId), link));
                    }
                }

                if (newLinks.Count > 0)
                {
                    await _store.UpsertBatchAsync(FirestoreCollections.CustomerCloudProviders, newLinks);
                }

                Console.WriteLine($"[CreateCustomer] Saved customer cloud providers.");
            }

            var providers = await GetCustomerProvidersAsync(customer.Id);

            return Ok(new CustomerDto
            {
                Id = customer.Id,
                CompanyName = customer.CompanyName,
                ContactName = customer.ContactName,
                ContactEmail = customer.ContactEmail,
                ContactPhone = customer.ContactPhone,
                CustomerType = customer.CustomerType,
                Industry = customer.Industry,
                Notes = customer.Notes,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt,
                UpdatedAt = customer.UpdatedAt,
                CloudProviders = providers,
            });
        }

        [HttpPost("bulk")]
        public async Task<ActionResult<BulkCreateCustomerResponseDto>> BulkCreateCustomers([FromBody] BulkCreateCustomerRequestDto request)
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            var response = new BulkCreateCustomerResponseDto();
            var validProviderIds = (await _store.QueryAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                p => p.IsEnabled))
                .Select(p => p.Id)
                .ToHashSet();

            var customersToUpsert = new List<(string Id, Customer Entity)>();
            var linksToUpsert = new List<(string Id, CustomerCloudProvider Entity)>();

            foreach (var dto in request.Customers)
            {
                if (string.IsNullOrWhiteSpace(dto.CompanyName))
                {
                    response.Errors.Add($"Fila {response.ImportedCount + response.FailedCount + 1}: El nombre de la empresa es obligatorio.");
                    response.FailedCount++;
                    continue;
                }

                var now = DateTime.UtcNow;
                var customer = new Customer
                {
                    Id = Guid.NewGuid(),
                    TenantId = _currentUser.TenantId,
                    CompanyName = dto.CompanyName.Trim(),
                    ContactName = dto.ContactName?.Trim() ?? string.Empty,
                    ContactEmail = dto.ContactEmail?.Trim() ?? string.Empty,
                    ContactPhone = dto.ContactPhone?.Trim(),
                    CustomerType = dto.CustomerType,
                    Industry = dto.Industry?.Trim(),
                    Notes = dto.Notes?.Trim(),
                    IsActive = true,
                    CreatedAt = now,
                    UpdatedAt = now,
                };

                customersToUpsert.Add((customer.Id.ToString(), customer));

                if (dto.CloudProviderIds?.Count > 0)
                {
                    foreach (var providerId in dto.CloudProviderIds.Distinct())
                    {
                        if (validProviderIds.Contains(providerId))
                        {
                            linksToUpsert.Add((
                                GetCustomerCloudProviderDocId(customer.Id, providerId),
                                new CustomerCloudProvider
                                {
                                    CustomerId = customer.Id,
                                    CloudProviderId = providerId,
                                }));
                        }
                    }
                }

                response.ImportedCount++;
            }

            if (customersToUpsert.Count > 0)
            {
                await _store.UpsertBatchAsync(FirestoreCollections.Customers, customersToUpsert);
            }

            if (linksToUpsert.Count > 0)
            {
                await _store.UpsertBatchAsync(FirestoreCollections.CustomerCloudProviders, linksToUpsert);
            }

            return Ok(response);
        }

        [HttpPut("{id:guid}")]
        public async Task<ActionResult<CustomerDto>> UpdateCustomer(Guid id, [FromBody] UpdateCustomerRequestDto request)
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            var customer = await _store.GetByIdAsync<Customer>(FirestoreCollections.Customers, id.ToString());
            if (customer == null || customer.TenantId != _currentUser.TenantId)
            {
                return NotFound();
            }

            customer.CompanyName = request.CompanyName.Trim();
            customer.ContactName = request.ContactName?.Trim() ?? string.Empty;
            customer.ContactEmail = request.ContactEmail?.Trim() ?? string.Empty;
            customer.ContactPhone = request.ContactPhone?.Trim();
            customer.CustomerType = request.CustomerType;
            customer.Industry = request.Industry?.Trim();
            customer.Notes = request.Notes?.Trim();
            customer.IsActive = request.IsActive;
            customer.UpdatedAt = DateTime.UtcNow;

            await _store.UpsertAsync(FirestoreCollections.Customers, customer.Id.ToString(), customer);

            // Sync cloud providers
            var existingLinks = await _store.QueryAsync<CustomerCloudProvider>(
                FirestoreCollections.CustomerCloudProviders,
                ccp => ccp.CustomerId == customer.Id);
            var existingProviderIds = existingLinks.Select(ccp => ccp.CloudProviderId).ToHashSet();
            var requestedProviderIds = request.CloudProviderIds.Distinct().ToHashSet();

            var validProviderIds = (await _store.QueryAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                p => p.IsEnabled))
                .Select(p => p.Id)
                .ToHashSet();

            // Remove
            foreach (var toRemove in existingLinks.Where(ccp => !requestedProviderIds.Contains(ccp.CloudProviderId)))
            {
                await _store.DeleteAsync(
                    FirestoreCollections.CustomerCloudProviders,
                    GetCustomerCloudProviderDocId(customer.Id, toRemove.CloudProviderId));
            }

            // Add new
            var newLinks = new List<(string Id, CustomerCloudProvider Entity)>();
            foreach (var providerId in requestedProviderIds.Except(existingProviderIds))
            {
                if (validProviderIds.Contains(providerId))
                {
                    newLinks.Add((
                        GetCustomerCloudProviderDocId(customer.Id, providerId),
                        new CustomerCloudProvider
                        {
                            CustomerId = customer.Id,
                            CloudProviderId = providerId,
                        }));
                }
            }

            if (newLinks.Count > 0)
            {
                await _store.UpsertBatchAsync(FirestoreCollections.CustomerCloudProviders, newLinks);
            }

            var providers = await GetCustomerProvidersAsync(customer.Id);

            return Ok(new CustomerDto
            {
                Id = customer.Id,
                CompanyName = customer.CompanyName,
                ContactName = customer.ContactName,
                ContactEmail = customer.ContactEmail,
                ContactPhone = customer.ContactPhone,
                CustomerType = customer.CustomerType,
                Industry = customer.Industry,
                Notes = customer.Notes,
                IsActive = customer.IsActive,
                CreatedAt = customer.CreatedAt,
                UpdatedAt = customer.UpdatedAt,
                CloudProviders = providers,
            });
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteCustomer(Guid id)
        {
            if (!_currentUser.IsAuthenticated)
            {
                return Unauthorized();
            }

            var customer = await _store.GetByIdAsync<Customer>(FirestoreCollections.Customers, id.ToString());
            if (customer == null || customer.TenantId != _currentUser.TenantId)
            {
                return NotFound();
            }

            var links = await _store.QueryAsync<CustomerCloudProvider>(
                FirestoreCollections.CustomerCloudProviders,
                ccp => ccp.CustomerId == id);
            foreach (var link in links)
            {
                await _store.DeleteAsync(
                    FirestoreCollections.CustomerCloudProviders,
                    GetCustomerCloudProviderDocId(id, link.CloudProviderId));
            }

            await _store.DeleteAsync(FirestoreCollections.Customers, id.ToString());

            return NoContent();
        }

        private async Task<List<CloudProviderSummaryDto>> GetCustomerProvidersAsync(Guid customerId)
        {
            var links = await _store.QueryAsync<CustomerCloudProvider>(
                FirestoreCollections.CustomerCloudProviders,
                ccp => ccp.CustomerId == customerId);
            if (links.Count == 0)
            {
                return new List<CloudProviderSummaryDto>();
            }

            var linkedIds = links.Select(l => l.CloudProviderId).ToHashSet();
            var providers = await _store.QueryAsync<CloudProvider>(
                FirestoreCollections.CloudProviders,
                p => linkedIds.Contains(p.Id));

            return providers
                .Select(p => new CloudProviderSummaryDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Slug = p.Slug,
                })
                .ToList();
        }

        private static string GetCustomerCloudProviderDocId(Guid customerId, Guid cloudProviderId) =>
            $"{customerId}_{cloudProviderId}";
    }
}
