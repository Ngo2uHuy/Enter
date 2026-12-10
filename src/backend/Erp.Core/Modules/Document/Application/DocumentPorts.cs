using Erp.Core.Modules.Document.Contracts;

namespace Erp.Core.Modules.Document.Application;

public sealed record UploadFileCommand(string EntityType, Guid EntityId, bool EntityPosted, string FileName,
    string ContentType, long SizeBytes, string Sha256Hash, string StorageUri, string Classification);

public sealed record SaveTemplateCommand(string Code, string Name, string DocumentType, string Locale, string TemplateBody);
public sealed record IssueSnapshotCommand(string EntityType, Guid EntityId, Guid TemplateId, string RenderedPayload, string StorageUri);
public sealed record CreateCommentCommand(string EntityType, Guid EntityId, string Body, IReadOnlyList<Guid>? MentionedUserIds, bool Restricted);
public sealed record CreateTaskCommand(string EntityType, Guid EntityId, string Title, Guid AssignedTo, DateTimeOffset? DueAt);
public sealed record RegisterCertificateCommand(string ProviderCode, string CertificateSerial, string SubjectName,
    string IssuerName, string VaultKeyRef, Guid SignerUserId, DateTimeOffset ValidFrom, DateTimeOffset ValidTo);
public sealed record CreateSignatureRequestCommand(string EntityType, Guid EntityId, string DocumentSha256, Guid CertificateId);
public sealed record SignatureCallbackCommand(Guid RequestId, string CallbackDedupKey, string Status, string? ProviderRequestId, string? EvidenceHash, string? ErrorCode);

public interface IDocumentStore
{
    Task<IReadOnlyList<FileAssetDto>> ListFilesAsync(string? entityType, Guid? entityId, bool includeRestricted, int limit, CancellationToken ct);
    Task<FileAssetDto?> GetFileAsync(Guid id, CancellationToken ct);
    Task<long> GetNextFileVersionAsync(string entityType, Guid entityId, string fileName, CancellationToken ct);
    Task InsertFileAsync(FileAssetDto file, CancellationToken ct);
    Task UpdateFileClassificationAsync(FileAssetDto file, string classification, CancellationToken ct);
    Task SoftDeleteFileAsync(FileAssetDto file, Guid deletedBy, string reason, CancellationToken ct);

    Task<IReadOnlyList<DocumentTemplateDto>> ListTemplatesAsync(string? documentType, int limit, CancellationToken ct);
    Task<DocumentTemplateDto?> GetTemplateAsync(Guid id, CancellationToken ct);
    Task<long> GetLatestTemplateVersionAsync(string code, CancellationToken ct);
    Task InsertTemplateAsync(DocumentTemplateDto template, CancellationToken ct);
    Task ActivateTemplateAsync(DocumentTemplateDto template, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<RenderedSnapshotDto>> ListSnapshotsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct);
    Task<RenderedSnapshotDto?> GetSnapshotAsync(Guid id, CancellationToken ct);
    Task InsertSnapshotAsync(RenderedSnapshotDto snapshot, CancellationToken ct);
    Task IncrementSnapshotCopyAsync(RenderedSnapshotDto snapshot, CancellationToken ct);

    Task<IReadOnlyList<DocumentCommentDto>> ListCommentsAsync(string entityType, Guid entityId, bool includeRestricted, int limit, CancellationToken ct);
    Task<bool> AreActiveCompanyMembersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct);
    Task InsertCommentAsync(DocumentCommentDto comment, CancellationToken ct);
    Task<IReadOnlyList<DocumentTaskDto>> ListTasksAsync(string? status, int limit, CancellationToken ct);
    Task<DocumentTaskDto?> GetTaskAsync(Guid id, CancellationToken ct);
    Task InsertTaskAsync(DocumentTaskDto task, CancellationToken ct);
    Task UpdateTaskStatusAsync(DocumentTaskDto task, string status, DateTimeOffset? completedAt, CancellationToken ct);

    Task<IReadOnlyList<DocumentSearchHitDto>> SearchAsync(string query, bool includeRestricted, int limit, CancellationToken ct);

    Task<IReadOnlyList<SigningCertificateDto>> ListCertificatesAsync(int limit, CancellationToken ct);
    Task<SigningCertificateDto?> GetCertificateAsync(Guid id, CancellationToken ct);
    Task InsertCertificateAsync(SigningCertificateDto cert, CancellationToken ct);
    Task ActivateCertificateAsync(SigningCertificateDto cert, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<SignatureRequestDto>> ListSignatureRequestsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct);
    Task<SignatureRequestDto?> GetSignatureRequestAsync(Guid id, CancellationToken ct);
    Task<SignatureRequestDto?> FindSignatureByCallbackKeyAsync(string callbackDedupKey, CancellationToken ct);
    Task InsertSignatureRequestAsync(SignatureRequestDto req, CancellationToken ct);
    Task UpdateSignatureRequestAsync(SignatureRequestDto req, CancellationToken ct);
}
