using System.Security.Cryptography;
using System.Text;

namespace Erp.Core.Modules.Document.Contracts;

public sealed record FileAssetDto(Guid Id, string EntityType, Guid EntityId, bool EntityPosted, string FileName,
    string ContentType, long SizeBytes, string Sha256Hash, string StorageUri, long VersionNo, string Classification,
    string ScanStatus, string Status, Guid UploadedBy, DateTimeOffset UploadedAt, long Version);

public sealed record DocumentTemplateDto(Guid Id, string Code, string Name, string DocumentType, long VersionNo,
    string Locale, string TemplateBody, string Checksum, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record RenderedSnapshotDto(Guid Id, string EntityType, Guid EntityId, Guid TemplateId, long TemplateVersion,
    string RenderedSha256, string StorageUri, long CopyCount, bool IsCopyWatermark, Guid IssuedBy, DateTimeOffset IssuedAt, long Version);

public sealed record DocumentCommentDto(Guid Id, string EntityType, Guid EntityId, string Body,
    IReadOnlyList<Guid> MentionedUserIds, bool Restricted, Guid AuthorUserId, DateTimeOffset CreatedAt);

public sealed record DocumentTaskDto(Guid Id, string EntityType, Guid EntityId, string Title, Guid AssignedTo,
    Guid CreatedBy, DateTimeOffset? DueAt, string Status, DateTimeOffset? CompletedAt, long Version);

public sealed record DocumentSearchHitDto(string Kind, Guid Id, string EntityType, Guid EntityId, string Title,
    string Snippet, string Classification, DateTimeOffset CreatedAt);

public sealed record SigningCertificateDto(Guid Id, string ProviderCode, string CertificateSerial, string SubjectName,
    string IssuerName, string VaultKeyRef, Guid SignerUserId, DateTimeOffset ValidFrom, DateTimeOffset ValidTo,
    string Status, Guid ConfiguredBy, Guid? ApprovedBy, long Version);

public sealed record SignatureRequestDto(Guid Id, string EntityType, Guid EntityId, string DocumentSha256,
    Guid CertificateId, string ProviderCode, string? ProviderRequestId, string Status, Guid RequestedBy,
    Guid? SignedBy, DateTimeOffset? SignedAt, string? EvidenceHash, string? CallbackDedupKey, long Version);

public static class DocumentGuards
{
    public const long MaxFileSizeBytes = 25L * 1024L * 1024L;

    public static readonly IReadOnlySet<string> AllowedContentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf", "image/png", "image/jpeg", "text/plain", "text/csv", "application/xml", "text/xml",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    public static bool IsSafeContentType(string contentType, string fileName)
    {
        if (!AllowedContentTypes.Contains(contentType)) return false;
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        return ext is not (".exe" or ".bat" or ".cmd" or ".ps1" or ".sh" or ".js" or ".vbs" or ".msi" or ".dll" or ".html" or ".svg");
    }

    public static string Sha256Hex(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
