using Libravoxen.Application.Books;
using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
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
        services.AddScoped<IReservationAllocationService, ReservationAllocationService>();
        services.AddScoped<IReservationService, ReservationService>();
        services.AddScoped<IAuthorService, AuthorService>();
        services.AddScoped<IPublisherService, PublisherService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IBookAuthorService, BookAuthorService>();
        services.AddScoped<IBookCategoryService, BookCategoryService>();
        services.AddScoped<ILanguageService, LanguageService>();
        return services;
    }
}