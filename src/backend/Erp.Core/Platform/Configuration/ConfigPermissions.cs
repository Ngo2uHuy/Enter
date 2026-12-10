using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Configuration;

public static class ConfigPermissions
{
    public static readonly PermissionKey RegistryView = new("cfg.registry.view");
    public static readonly PermissionKey ValueView = new("cfg.value.view");
    public static readonly PermissionKey ResolvedView = new("cfg.resolved.view");
    public static readonly PermissionKey ValueEdit = new("cfg.value.edit");
    public static readonly PermissionKey Submit = new("cfg.change.submit");
    public static readonly PermissionKey Approve = new("cfg.change.approve");
    public static readonly PermissionKey Publish = new("cfg.change.schedule");
    public static readonly PermissionKey Cancel = new("cfg.change.cancel");
    public static readonly PermissionKey History = new("cfg.revision.view");
    public static readonly PermissionKey Rollback = new("cfg.revision.rollback");
    public static readonly PermissionKey SchemaValidate = new("cfg.schema.validate");
    public static readonly PermissionKey MergePolicyView = new("cfg.merge_policy.view");
    public static readonly PermissionKey SnapshotView = new("cfg.snapshot.view");
    public static readonly PermissionKey SnapshotMigrateInflight = new("cfg.snapshot.migrate_inflight");
    public static readonly PermissionKey SecretViewMetadata = new("cfg.secret.view_metadata");
    public static readonly PermissionKey SecretCreate = new("cfg.secret.create");
    public static readonly PermissionKey SecretRotate = new("cfg.secret.rotate");
    public static readonly PermissionKey SecretRevoke = new("cfg.secret.revoke");
    public static readonly PermissionKey SecretReveal = new("cfg.secret.reveal");
}

public sealed class ConfigPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(ConfigPermissions.RegistryView, "CFG-01", "Xem registry", false),
        new(ConfigPermissions.ValueView, "CFG-01", "Xem giá trị cấu hình", false),
        new(ConfigPermissions.ResolvedView, "CFG-02", "Xem cấu hình hiệu lực", false),
        new(ConfigPermissions.ValueEdit, "CFG-02", "Đề xuất cấu hình", false),
        new(ConfigPermissions.SchemaValidate, "CFG-03", "Kiểm tra schema cấu hình", false),
        new(ConfigPermissions.MergePolicyView, "CFG-03", "Xem chính sách kiểm tra và gộp cấu hình", false),
        new(ConfigPermissions.Submit, "CFG-07", "Gửi cấu hình nhạy cảm", true),
        new(ConfigPermissions.Approve, "CFG-07", "Duyệt cấu hình độc lập", true),
        new(ConfigPermissions.Publish, "CFG-07", "Publish/lên lịch cấu hình", true),
        new(ConfigPermissions.Cancel, "CFG-07", "Hủy đề xuất/lịch", true),
        new(ConfigPermissions.History, "CFG-08", "Xem lịch sử cấu hình", false),
        new(ConfigPermissions.Rollback, "CFG-08", "Khôi phục bằng revision mới", true),
        new(ConfigPermissions.SnapshotView, "CFG-11", "Xem bản chụp chính sách cấu hình", false),
        new(ConfigPermissions.SnapshotMigrateInflight, "CFG-11", "Chuyển chứng từ đang xử lý sang bản chụp chính sách mới", true),
        new(ConfigPermissions.SecretViewMetadata, "CFG-13", "Xem metadata tham chiếu bí mật", false),
        new(ConfigPermissions.SecretCreate, "CFG-13", "Tạo tham chiếu bí mật trong vault", true),
        new(ConfigPermissions.SecretRotate, "CFG-13", "Xoay vòng phiên bản tham chiếu bí mật", true),
        new(ConfigPermissions.SecretRevoke, "CFG-13", "Thu hồi tham chiếu bí mật", true),
        new(ConfigPermissions.SecretReveal, "CFG-13", "Break-glass truy cập tham chiếu bí mật có hạn (SOD-13)", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
