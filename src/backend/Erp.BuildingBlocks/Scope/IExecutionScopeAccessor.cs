namespace Erp.BuildingBlocks.Scope;

/// <summary>Scope của request/job hiện tại (DI scoped). Thiếu scope thì fail-closed.</summary>
public interface IExecutionScopeAccessor
{
    bool HasScope { get; }

    /// <summary>Scope hiện hành; ném lỗi nếu chưa được thiết lập.</summary>
    ExecutionScope Current { get; }

    /// <summary>Chỉ thiết lập một lần cho mỗi DI scope; đổi scope giữa chừng là lỗi lập trình.</summary>
    void Set(ExecutionScope scope);
}

public sealed class ExecutionScopeAccessor : IExecutionScopeAccessor
{
    private ExecutionScope? _scope;

    public bool HasScope => _scope is not null;

    public ExecutionScope Current => _scope ?? throw new Errors.ErpException(Errors.PlatformErrors.ScopeMissing("execution"));

    public void Set(ExecutionScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (_scope is not null)
        {
            throw new InvalidOperationException("Execution scope đã được thiết lập cho DI scope này.");
        }

        _scope = scope;
    }
}
