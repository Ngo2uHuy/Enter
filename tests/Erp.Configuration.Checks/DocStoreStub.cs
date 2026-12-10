using Erp.Core.Modules.Document.Application;

namespace Erp.Core.Modules.Document.Contracts;

internal sealed class DocStoreStub : IDocumentStore
{
    private readonly Dictionary<Guid, FileAssetDto> _f = [];
    private readonly Dictionary<Guid, DocumentTemplateDto> _t = [];
    private readonly Dictionary<Guid, RenderedSnapshotDto> _s = [];
    public List<DocumentSearchHitDto> Hits { get; } = [];
    public Task<IReadOnlyList<FileAssetDto>> ListFilesAsync(string? et, Guid? eid, bool inc, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FileAssetDto>>(_f.Values.ToList());
    public Task<FileAssetDto?> GetFileAsync(Guid id, CancellationToken ct) => Task.FromResult(_f.GetValueOrDefault(id));
    public Task<long> GetNextFileVersionAsync(string et, Guid eid, string fn, CancellationToken ct) => Task.FromResult(1L);
    public Task InsertFileAsync(FileAssetDto f, CancellationToken ct) { _f[f.Id] = f; return Task.CompletedTask; }
    public Task UpdateFileClassificationAsync(FileAssetDto f, string c, CancellationToken ct) { _f[f.Id] = f with { Classification = c, Version = f.Version + 1 }; return Task.CompletedTask; }
    public Task SoftDeleteFileAsync(FileAssetDto f, Guid by, string r, CancellationToken ct) { _f[f.Id] = f with { Status = "soft_deleted", Version = f.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<DocumentTemplateDto>> ListTemplatesAsync(string? dt, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DocumentTemplateDto>>(_t.Values.ToList());
    public Task<DocumentTemplateDto?> GetTemplateAsync(Guid id, CancellationToken ct) => Task.FromResult(_t.GetValueOrDefault(id));
    public Task<long> GetLatestTemplateVersionAsync(string code, CancellationToken ct) => Task.FromResult(0L);
    public Task InsertTemplateAsync(DocumentTemplateDto t, CancellationToken ct) { _t[t.Id] = t; return Task.CompletedTask; }
    public Task ActivateTemplateAsync(DocumentTemplateDto t, Guid by, CancellationToken ct) { _t[t.Id] = t with { Status = "active", ApprovedBy = by, Version = t.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<RenderedSnapshotDto>> ListSnapshotsAsync(string? et, Guid? eid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<RenderedSnapshotDto>>(_s.Values.ToList());
    public Task<RenderedSnapshotDto?> GetSnapshotAsync(Guid id, CancellationToken ct) => Task.FromResult(_s.GetValueOrDefault(id));
    public Task InsertSnapshotAsync(RenderedSnapshotDto s, CancellationToken ct) { _s[s.Id] = s; return Task.CompletedTask; }
    public Task IncrementSnapshotCopyAsync(RenderedSnapshotDto s, CancellationToken ct) { _s[s.Id] = s with { CopyCount = s.CopyCount + 1, Version = s.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<DocumentCommentDto>> ListCommentsAsync(string et, Guid eid, bool inc, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DocumentCommentDto>>([]);
    public Task<bool> AreActiveCompanyMembersAsync(IReadOnlyCollection<Guid> uids, CancellationToken ct) => Task.FromResult(true);
    public Task InsertCommentAsync(DocumentCommentDto c, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<DocumentTaskDto>> ListTasksAsync(string? s, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DocumentTaskDto>>([]);
    public Task<DocumentTaskDto?> GetTaskAsync(Guid id, CancellationToken ct) => Task.FromResult<DocumentTaskDto?>(null);
    public Task InsertTaskAsync(DocumentTaskDto t, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateTaskStatusAsync(DocumentTaskDto t, string s, DateTimeOffset? at, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<DocumentSearchHitDto>> SearchAsync(string q, bool inc, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<DocumentSearchHitDto>>(Hits);
    public Task<IReadOnlyList<SigningCertificateDto>> ListCertificatesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SigningCertificateDto>>([]);
    public Task<SigningCertificateDto?> GetCertificateAsync(Guid id, CancellationToken ct) => Task.FromResult<SigningCertificateDto?>(null);
    public Task InsertCertificateAsync(SigningCertificateDto c, CancellationToken ct) => Task.CompletedTask;
    public Task ActivateCertificateAsync(SigningCertificateDto c, Guid by, CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<SignatureRequestDto>> ListSignatureRequestsAsync(string? et, Guid? eid, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<SignatureRequestDto>>([]);
    public Task<SignatureRequestDto?> GetSignatureRequestAsync(Guid id, CancellationToken ct) => Task.FromResult<SignatureRequestDto?>(null);
    public Task<SignatureRequestDto?> FindSignatureByCallbackKeyAsync(string k, CancellationToken ct) => Task.FromResult<SignatureRequestDto?>(null);
    public Task InsertSignatureRequestAsync(SignatureRequestDto r, CancellationToken ct) => Task.CompletedTask;
    public Task UpdateSignatureRequestAsync(SignatureRequestDto r, CancellationToken ct) => Task.CompletedTask;
}
