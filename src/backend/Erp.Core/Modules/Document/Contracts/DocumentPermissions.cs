using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Document.Contracts;

public static class DocumentPermissions
{
    public static readonly PermissionKey FileView = new("doc.file.view");
    public static readonly PermissionKey FileUpload = new("doc.file.upload");
    public static readonly PermissionKey FileDelete = new("doc.file.delete");
    public static readonly PermissionKey FileDownload = new("doc.file.download");
    public static readonly PermissionKey FileRestrict = new("doc.file.restrict");
    public static readonly PermissionKey TemplateView = new("doc.template.view");
    public static readonly PermissionKey TemplateConfigure = new("doc.template.configure");
    public static readonly PermissionKey DocumentPrint = new("doc.document.print");
    public static readonly PermissionKey CommentView = new("doc.comment.view");
    public static readonly PermissionKey CommentCreate = new("doc.comment.create");
    public static readonly PermissionKey TaskCreate = new("doc.task.create");
    public static readonly PermissionKey TaskAssign = new("doc.task.assign");
    public static readonly PermissionKey SearchQuery = new("doc.search.query");
    public static readonly PermissionKey SearchRestrictedView = new("doc.search.restricted_view");
    public static readonly PermissionKey SignRequest = new("doc.sign.request");
    public static readonly PermissionKey SignExecute = new("doc.sign.execute");
    public static readonly PermissionKey SignCertificateConfigure = new("doc.sign.certificate.configure");
    public static readonly PermissionKey SignCertificateView = new("doc.sign.certificate.view");
}

public sealed class DocumentPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(DocumentPermissions.FileView, "DOC-01", "Xem danh sách tệp đính kèm theo quyền chứng từ", false),
        new(DocumentPermissions.FileUpload, "DOC-01", "Tải tệp đính kèm có kiểm tra loại/kích thước", false),
        new(DocumentPermissions.FileDelete, "DOC-01", "Xóa mềm tệp đính kèm của chứng từ chưa ghi sổ", true),
        new(DocumentPermissions.FileDownload, "DOC-01", "Tải xuống tệp đính kèm sạch theo ACL", false),
        new(DocumentPermissions.FileRestrict, "DOC-01", "Phân loại tệp hạn chế (restricted)", true),
        new(DocumentPermissions.TemplateView, "DOC-02", "Xem mẫu in chứng từ", false),
        new(DocumentPermissions.TemplateConfigure, "DOC-02", "Cấu hình và duyệt phiên bản mẫu in", true),
        new(DocumentPermissions.DocumentPrint, "DOC-02", "Phát hành và in lại bản chụp chứng từ", false),
        new(DocumentPermissions.CommentView, "DOC-03", "Xem trao đổi gắn chứng từ", false),
        new(DocumentPermissions.CommentCreate, "DOC-03", "Tạo bình luận và nhắc thành viên cùng công ty", false),
        new(DocumentPermissions.TaskCreate, "DOC-03", "Tạo tác vụ gắn chứng từ", false),
        new(DocumentPermissions.TaskAssign, "DOC-03", "Giao và cập nhật tác vụ gắn chứng từ", false),
        new(DocumentPermissions.SearchQuery, "DOC-04", "Tìm kiếm metadata và nội dung tài liệu theo ACL", false),
        new(DocumentPermissions.SearchRestrictedView, "DOC-04", "Xem tệp và trích đoạn thuộc nhóm restricted", true),
        new(DocumentPermissions.SignRequest, "DOC-06", "Tạo yêu cầu ký số tài liệu", false),
        new(DocumentPermissions.SignExecute, "DOC-06", "Thực hiện ký số qua chứng thư/HSM với step-up MFA", true),
        new(DocumentPermissions.SignCertificateConfigure, "DOC-06", "Cấu hình và duyệt tham chiếu chứng thư số", true),
        new(DocumentPermissions.SignCertificateView, "DOC-06", "Xem metadata chứng thư số của công ty", false),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
