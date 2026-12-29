namespace Libravoxen.Application.Catalog.Relationships.Dtos;

public record BookCategoryAssignmentDto(Guid CategoryId, string Name, bool CategoryIsActive);