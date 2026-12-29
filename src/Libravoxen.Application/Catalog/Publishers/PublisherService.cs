using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Catalog;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Publishers;

public class PublisherService(IPublisherRepository publisherRepository) : IPublisherService
{
    public async Task<PagedResult<PublisherDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await publisherRepository.ListAsync(skip, pageSize, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public async Task<PublisherDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var publisher = await publisherRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Publisher '{id}' was not found.");

        return MapToDto(publisher);
    }

    public async Task<PublisherDto> CreateAsync(CreatePublisherRequest request, CancellationToken cancellationToken = default)
    {
        var name = ValidateName(request.Name);
        var normalized = CatalogNameNormalizer.Normalize(name);
        await EnsureNormalizedNameIsUniqueAsync(normalized, excludingPublisherId: null, cancellationToken);

        var publisher = new Publisher
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalized
        };

        await publisherRepository.AddAsync(publisher, cancellationToken);
        await publisherRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(publisher);
    }

    public async Task<PublisherDto> UpdateAsync(
        Guid id,
        UpdatePublisherRequest request,
        CancellationToken cancellationToken = default)
    {
        var publisher = await publisherRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Publisher '{id}' was not found.");

        var name = ValidateName(request.Name);
        var normalized = CatalogNameNormalizer.Normalize(name);
        await EnsureNormalizedNameIsUniqueAsync(normalized, excludingPublisherId: id, cancellationToken);

        publisher.Name = name;
        publisher.NormalizedName = normalized;
        publisherRepository.Update(publisher);
        await publisherRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(publisher);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var publisher = await publisherRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Publisher '{id}' was not found.");

        if (await publisherRepository.IsReferencedByBookAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "Cannot delete a publisher that is referenced by one or more books. Remove or reassign book publisher references first.");
        }

        publisherRepository.Remove(publisher);
        await publisherRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureNormalizedNameIsUniqueAsync(
        string normalized,
        Guid? excludingPublisherId,
        CancellationToken cancellationToken)
    {
        var existing = await publisherRepository.GetByNormalizedNameAsync(normalized, cancellationToken);
        if (existing is not null && existing.Id != excludingPublisherId)
        {
            throw new ConflictException("A publisher with an equivalent normalized name already exists.");
        }
    }

    private static string ValidateName(string name)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ValidationException("Name is required.");
        }

        return trimmed;
    }

    private static PublisherDto MapToDto(Publisher publisher) => new(publisher.Id, publisher.Name);
}