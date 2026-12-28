using Sts.Domain.Content.DataSources;
using Sts.Domain.Content.UseCases;
using Sts.Infrastructure.DataSources;

namespace Sts.Api.Services;

/// <summary>Enregistrement des services des données de référence.</summary>
public static class ReferenceDataServices
{
    /// <summary>Ajoute la source SQLite et les use cases. La base doit être enregistrée à part.</summary>
    /// <param name="services">Services à compléter.</param>
    /// <returns>Les mêmes services.</returns>
    public static IServiceCollection AddReferenceData(this IServiceCollection services)
        => services
            .AddScoped<IReferenceDataSource, SqliteReferenceDataSource>()
            .AddScoped<IImportReferenceDataUseCase, ImportReferenceDataUseCase>()
            .AddScoped(typeof(ICreateReferenceItemUseCase<>), typeof(CreateReferenceItemUseCase<>))
            .AddScoped(typeof(IUpdateReferenceItemUseCase<>), typeof(UpdateReferenceItemUseCase<>))
            .AddScoped(typeof(IDeleteReferenceItemUseCase<>), typeof(DeleteReferenceItemUseCase<>));
}
