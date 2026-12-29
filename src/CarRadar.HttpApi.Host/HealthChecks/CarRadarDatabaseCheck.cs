using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.Uow;

namespace CarRadar.HealthChecks;

public class CarRadarDatabaseCheck : IHealthCheck, ITransientDependency
{
    protected readonly IIdentityRoleRepository IdentityRoleRepository;
    protected readonly IUnitOfWorkManager UnitOfWorkManager;

    public CarRadarDatabaseCheck(IIdentityRoleRepository identityRoleRepository, IUnitOfWorkManager unitOfWorkManager)
    {
        IdentityRoleRepository = identityRoleRepository;
        UnitOfWorkManager = unitOfWorkManager;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Health checks run in parallel inside one request; each needs its own unit of work, or two of them
            // race to start the request's shared one ("This unit of work has already been initialized").
            using var uow = UnitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
            await IdentityRoleRepository.GetListAsync(sorting: nameof(IdentityRole.Id), maxResultCount: 1, cancellationToken: cancellationToken);
            await uow.CompleteAsync(cancellationToken);

            return HealthCheckResult.Healthy("Could connect to database and get record.");
        }
        catch (Exception e)
        {
            return HealthCheckResult.Unhealthy("Error when trying to get database record. ", e);
        }
    }
}
