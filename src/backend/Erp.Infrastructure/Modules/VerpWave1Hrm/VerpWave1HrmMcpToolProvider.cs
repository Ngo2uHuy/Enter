using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.Core.Modules.McpIntegration.Contracts;
using Erp.Core.Modules.VerpWave1Hrm.Application;
using Erp.Core.Platform.Idempotency;

namespace Erp.Infrastructure.Modules.VerpWave1Hrm;

public sealed class VerpWave1HrmMcpToolProvider(
    VerpWave1HrmService hrm,
    IIdempotencyService idempotencyService,
    IdempotencyContext idempotencyContext) : IMcpToolProvider
{
    public IReadOnlyList<McpToolDescriptor> Tools { get; } =
    [
        new("erp_list_leave_quota_rules", McpScopes.ReadHrm, "Liệt kê quy tắc hạn mức phép năm theo thâm niên.", true, true, []),
        new("erp_list_leave_requests", McpScopes.ReadHrm, "Liệt kê danh sách đơn nghỉ phép trong công ty hiện tại.", true, true, []),
        new("erp_get_leave_balances", McpScopes.ReadHrm, "Tra cứu sổ theo dõi số dư phép năm theo nhân viên (tùy chọn lọc theo employeeCode).", true, true,
        [
            new("employeeCode", "string", "Mã nhân viên cần lọc (để trống để lấy tất cả).", false),
        ]),
        new("erp_list_overtime_requests", McpScopes.ReadHrm, "Liệt kê danh sách đơn đăng ký tăng ca (OT).", true, true, []),
        new("erp_list_work_shifts", McpScopes.ReadHrm, "Liệt kê danh mục ca làm việc.", true, true, []),
        new("erp_list_daily_timesheets", McpScopes.ReadHrm, "Liệt kê dữ liệu chấm công hàng ngày.", true, true, []),
        new("erp_list_payroll_additions", McpScopes.ReadPayroll, "Liệt kê phiếu thưởng, phụ cấp, khấu trừ và tạm ứng kỳ lương.", true, true, []),
        new("erp_create_leave_request", McpScopes.WriteHrm, "Tạo đơn nghỉ phép mới (kiểm tra trùng ngày và tự động kiểm tra tồn phép năm).", false, true,
        [
            new("requestNo", "string", "Số đơn nghỉ phép duy nhất (VD: NP-MCP-001).", true),
            new("employeeCode", "string", "Mã nhân viên (VD: NV-001).", true),
            new("leaveType", "string", "Loại nghỉ: P (phép năm), KP (không lương), O (ốm), TS (thai sản).", true),
            new("fromDate", "string", "Ngày bắt đầu (YYYY-MM-DD).", true),
            new("toDate", "string", "Ngày kết thúc (YYYY-MM-DD).", true),
            new("sessionMode", "string", "Chế độ: full, am, pm.", false),
            new("handoverTo", "string", "Mã nhân viên nhận bàn giao (tùy chọn).", false),
            new("reason", "string", "Lý do nghỉ phép.", true),
            new("idempotencyKey", "string", "Khóa idempotency tùy chọn để chống tạo trùng khi retry.", false),
        ]),
    ];

    public async Task<object?> InvokeAsync(string toolName, JsonElement args, CancellationToken ct)
    {
        switch (toolName)
        {
            case "erp_list_leave_quota_rules":
                return new { items = await hrm.ListQuotaRulesAsync(ct).ConfigureAwait(false) };
            case "erp_list_leave_requests":
                return new { items = await hrm.ListLeaveRequestsAsync(ct).ConfigureAwait(false) };
            case "erp_get_leave_balances":
                return new { items = await hrm.ListBalanceLedgerAsync(McpToolArgs.OptStr(args, "employeeCode"), ct).ConfigureAwait(false) };
            case "erp_list_overtime_requests":
                return new { items = await hrm.ListOvertimeRequestsAsync(ct).ConfigureAwait(false) };
            case "erp_list_work_shifts":
                return new { items = await hrm.ListShiftConfigsAsync(ct).ConfigureAwait(false) };
            case "erp_list_daily_timesheets":
                return new { items = await hrm.ListDailyTimesheetsAsync(ct).ConfigureAwait(false) };
            case "erp_list_payroll_additions":
                return new { items = await hrm.ListPayrollAdditionsAsync(ct).ConfigureAwait(false) };
            case "erp_create_leave_request":
                {
                    var reqNo = McpToolArgs.ReqStr(args, "requestNo");
                    var emp = McpToolArgs.ReqStr(args, "employeeCode");
                    var leaveType = McpToolArgs.ReqStr(args, "leaveType");
                    var fromDate = McpToolArgs.ReqDate(args, "fromDate");
                    var toDate = McpToolArgs.ReqDate(args, "toDate");
                    var sessionMode = McpToolArgs.OptStr(args, "sessionMode") ?? "full";
                    var handover = McpToolArgs.OptStr(args, "handoverTo");
                    var reason = McpToolArgs.ReqStr(args, "reason");
                    var idemKey = McpToolArgs.OptStr(args, "idempotencyKey") ?? $"mcp-leave-{reqNo}";
                    var reqHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{reqNo}|{emp}|{leaveType}|{fromDate:O}|{toDate:O}|{sessionMode}")));
                    var idemReq = new IdempotencyRequest("mcp.hrm.leave_request.create", idemKey, reqHash);
                    var claim = await idempotencyService.ClaimAsync(idemReq, ct).ConfigureAwait(false);
                    if (claim.Status == ClaimStatus.Replay)
                    {
                        return new { replayed = true, resourceId = claim.Result?.ResourceId, statusCode = claim.Result?.StatusCode };
                    }

                    idempotencyContext.SetClaimed(idemReq, claim.OwnerToken!.Value);
                    return await hrm.CreateLeaveRequestAsync(reqNo, emp, leaveType, fromDate, toDate, sessionMode, handover, reason, ct).ConfigureAwait(false);
                }
            default:
                return null;
        }
    }
}
