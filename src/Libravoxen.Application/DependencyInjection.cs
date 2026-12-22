using Libravoxen.Application.Books;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Members;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IBookService, BookService>();
        services.AddScoped<IMemberService, MemberService>();
        services.AddScoped<ILoanService, LoanService>();
        return services;
    }
}