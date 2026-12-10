using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>EF mapping aggregate Journal (finance.journal / finance.journal_line, cột snake_case theo convention ErpDbContext).</summary>
[Capability("FIN-03")]
internal sealed class JournalConfiguration : IEntityTypeConfiguration<Journal>
{
    public void Configure(EntityTypeBuilder<Journal> builder)
    {
        builder.ToTable("journal", "finance");
        builder.HasKey(j => new { j.TenantId, j.CompanyId, j.Id });
        builder.Property(j => j.JournalType).HasConversion(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<JournalType>(v, true));
        builder.Property(j => j.State).HasConversion(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<JournalState>(v, true));
        builder.Property(j => j.FunctionalScale).HasConversion<long>();
        builder.Property(j => j.RowVersion).IsConcurrencyToken();
        builder.Ignore(j => j.TotalDebit);
        builder.Ignore(j => j.TotalCredit);
        builder.HasMany(j => j.Lines)
            .WithOne()
            .HasForeignKey(l => new { l.TenantId, l.CompanyId, l.JournalId })
            .HasPrincipalKey(j => new { j.TenantId, j.CompanyId, j.Id })
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(j => j.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

[Capability("FIN-03")]
internal sealed class JournalLineConfiguration : IEntityTypeConfiguration<JournalLine>
{
    public void Configure(EntityTypeBuilder<JournalLine> builder)
    {
        builder.ToTable("journal_line", "finance");
        builder.HasKey(l => new { l.TenantId, l.CompanyId, l.PostingDate, l.JournalId, l.LineNo });
        builder.Property(l => l.Debit).HasPrecision(28, 8);
        builder.Property(l => l.Credit).HasPrecision(28, 8);
        builder.Property(l => l.TransactionDebit).HasPrecision(28, 8);
        builder.Property(l => l.TransactionCredit).HasPrecision(28, 8);
        builder.Property(l => l.ExchangeRate).HasPrecision(28, 12);
        builder.Property(l => l.FunctionalScale).HasConversion<long>();
        builder.Property(l => l.TransactionScale).HasConversion<long>();
    }
}
