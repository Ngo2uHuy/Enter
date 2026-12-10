using System.Linq.Expressions;
using System.Text;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Transactions;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// DbContext duy nhất của cell = unit-of-work (BLUEPRINT §2.1). Scope RLS lấy từ ExecutionScope của request/job;
/// bootstrap scope chỉ dùng nội bộ Infrastructure (membership resolution) trước khi scope chính thức được dựng.
/// </summary>
public sealed class ErpDbContext(DbContextOptions<ErpDbContext> options, IExecutionScopeAccessor scopeAccessor) : DbContext(options), IUnitOfWork
{
    private ExecutionScope? _bootstrapScope;

    internal ExecutionScope? EffectiveScope => _bootstrapScope ?? (scopeAccessor.HasScope ? scopeAccessor.Current : null);

    /// <summary>Transaction kế tiếp chạy READ ONLY (query handler).</summary>
    internal bool ReadOnlyTransaction { get; set; }

    /// <summary>Giá trị dùng trong global query filter; thiếu scope → Guid.Empty (không khớp dòng nào).</summary>
    internal Guid CurrentTenantId => EffectiveScope?.Tenant?.Value ?? Guid.Empty;

    internal Guid CurrentCompanyId => EffectiveScope?.Company?.Value ?? Guid.Empty;

    internal ExecutionScope RequireScope() => EffectiveScope ?? scopeAccessor.Current;

    internal IDisposable UseBootstrapScope(ExecutionScope scope)
    {
        if (Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Không đổi scope khi đang có transaction.");
        }

        _bootstrapScope = scope;
        return new BootstrapReset(this);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ErpDbContext).Assembly);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }

            if (typeof(ICompanyScopedEntity).IsAssignableFrom(entity.ClrType))
            {
                entity.SetQueryFilter(CompanyFilter(entity.ClrType));
            }
        }
    }

    /// <summary>
    /// <c>e =&gt; e.TenantId == this.CurrentTenantId &amp;&amp; e.CompanyId == this.CurrentCompanyId</c>; tham chiếu <c>this</c> để EF
    /// tham số hóa theo từng instance context (không chụp scope của context đầu tiên vào model cache).
    /// </summary>
    private LambdaExpression CompanyFilter(Type clrType)
    {
        var entity = Expression.Parameter(clrType, "e");
        var context = Expression.Constant(this);
        var body = Expression.AndAlso(
            Expression.Equal(Expression.Property(entity, nameof(ICompanyScopedEntity.TenantId)), Expression.Property(context, nameof(CurrentTenantId))),
            Expression.Equal(Expression.Property(entity, nameof(ICompanyScopedEntity.CompanyId)), Expression.Property(context, nameof(CurrentCompanyId))));
        return Expression.Lambda(body, entity);
    }

    private static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0)
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private sealed class BootstrapReset(ErpDbContext context) : IDisposable
    {
        public void Dispose() => context._bootstrapScope = null;
    }
}
