using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.Finance.Domain;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Idempotency;

namespace Erp.Core.Modules.Finance.Application;

/// <summary>Kết quả command journal: chỉ reference/version/state/số chứng từ (an toàn để lưu làm kết quả idempotency).</summary>
public sealed record JournalCommandResult(Guid JournalId, long Version, string State, string? DocumentNumber);

public static class JournalCommandSupport
{
    public const int MaxLines = 1000;
    public const string ResourceType = "finance.journal";

    public static string StateName(JournalState state) => state.ToString().ToLowerInvariant();

    public static JournalCommandResult From(Journal journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return new(journal.Id, journal.RowVersion, StateName(journal.State), journal.DocumentNumber);
    }

    public static IdempotencyResult ToIdempotency(JournalCommandResult result, int statusCode)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new(statusCode, ResourceType, result.JournalId, result.Version, result.DocumentNumber, null, null, null);
    }

    /// <summary>Replay: dựng lại từ trạng thái hiện tại theo reference đã lưu (đã kiểm quyền hiện hành trước khi gọi).</summary>
    public static async Task<JournalCommandResult> ReplayAsync(IJournalStore journals, IdempotencyResult replay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(journals);
        ArgumentNullException.ThrowIfNull(replay);
        var header = replay.ResourceId is { } id ? await journals.GetHeaderAsync(id, cancellationToken).ConfigureAwait(false) : null;
        return header is null
            ? throw new ErpException(PlatformErrors.NotFound("journal"))
            : new JournalCommandResult(header.Id, header.RowVersion, StateName(header.State), header.DocumentNumber);
    }

    public static JsonElement Snapshot(Journal journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        return JsonSerializer.SerializeToElement(
            new
            {
                state = StateName(journal.State),
                version = journal.RowVersion,
                postingDate = journal.PostingDate,
                lineCount = journal.Lines.Count,
                totalDebit = BuildingBlocks.Numerics.DecimalText.Format(journal.TotalDebit),
                totalCredit = BuildingBlocks.Numerics.DecimalText.Format(journal.TotalCredit),
            },
            ConfigJson.Options);
    }

    /// <summary>Validator không side effect: kiểm hình thức dòng (giá trị nghiệp vụ kiểm trong domain/posting).</summary>
    public static void ValidateLines(IReadOnlyList<PostingLine>? lines, List<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (lines is null || lines.Count < 2 || lines.Count > MaxLines)
        {
            errors.Add(new FieldError("lines", "finance.journal.lines_required", $"Cần từ 2 đến {MaxLines} dòng."));
            return;
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.AccountId == Guid.Empty)
            {
                errors.Add(new FieldError($"lines[{i}].accountId", "platform.validation.required", "Bắt buộc tài khoản."));
            }

            if (line.Debit < 0m || line.Credit < 0m || (line.TransactionDebit ?? 0m) < 0m || (line.TransactionCredit ?? 0m) < 0m)
            {
                errors.Add(new FieldError($"lines[{i}]", "finance.journal.line_one_sided", "Số tiền không âm; dùng cột Nợ/Có."));
            }

            if (line.DimensionValueIds.Count > 20 || line.Description?.Length > 500)
            {
                errors.Add(new FieldError($"lines[{i}]", "platform.validation.too_long", "Tối đa 20 dimension và 500 ký tự diễn giải."));
            }
        }
    }

    public static void ValidateText(string? value, string field, int max, bool required, List<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (required && string.IsNullOrWhiteSpace(value))
        {
            errors.Add(new FieldError(field, "platform.validation.required", "Bắt buộc."));
        }
        else if (value?.Length > max)
        {
            errors.Add(new FieldError(field, "platform.validation.too_long", $"Tối đa {max} ký tự."));
        }
    }

    public static void ThrowIfAny(List<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count > 0)
        {
            throw new ErpException(PlatformErrors.Validation(errors));
        }
    }
}
