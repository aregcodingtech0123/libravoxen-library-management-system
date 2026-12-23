namespace Libravoxen.Application.Identity;

public interface IIdentityBootstrap
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}