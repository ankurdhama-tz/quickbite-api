using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace QuickBite.Application;

/// <summary>Everything the Application layer registers, behind one call from Program.cs.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Finds every AbstractValidator<T> in this project and registers it as IValidator<T>.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        return services;
    }
}
