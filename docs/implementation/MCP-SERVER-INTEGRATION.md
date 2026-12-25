# ERP MCP Server (Full-Suite) — Hướng dẫn tích hợp cho bên thứ 3

Hệ thống ERP cung cấp **MCP Server v2.0** theo chuẩn **Model Context Protocol (`2025-03-26`, Streamable HTTP JSON-RPC 2.0 + cầu nối Stdio CLI)** tại endpoint `/mcp`, phủ **toàn bộ 30 phân hệ nghiệp vụ ERP** (115+ công cụ MCP, 22 scope tường minh, 4 MCP Prompts, 3 MCP Resources).

## 1. Mô hình bảo mật & cô lập dữ liệu (Zero-Trust + RLS)

- **Xác thực:** Bắt buộc gửi header `Authorization: Bearer erp_mcp_<secret>`.
- **Lưu trữ an toàn:** Chỉ lưu mã băm `SHA-256` (`integration.mcp_client_token` & `integration.mcp_token_directory`), kiểm tra hằng thời gian bằng `CryptographicOperations.FixedTimeEquals`. Raw token chỉ hiện một lần duy nhất khi tạo.
- **Cô lập Tenant/Company (RLS):** Mỗi token gắn cố định vào duy nhất một `(tenant_id, company_id)` và chạy trong `ExecutionScope.ForCompany(...)` chịu ràng buộc `ENABLE` + `FORCE ROW LEVEL SECURITY` ở PostgreSQL.
- **Giao quyền kép (Least Privilege):** Chỉ thực thi khi thỏa đồng thời `scope ∈ token.allowed_scopes` **và** tài khoản tạo token vẫn giữ quyền RBAC tương ứng. Không hỗ trợ wildcard scope, không cho phép chạy SQL/JS tùy ý, không sửa/xóa chứng từ đã ghi sổ.
- **Idempotency & Audit:** Các lệnh ghi dùng `IIdempotencyService` chống trùng lặp; mọi lượt `tools/call` đều lưu vào `integration.mcp_audit_log`.

## 2. Kết nối từ bên thứ 3

### Cách 1: Streamable HTTP (Khuyến nghị — Claude, Cursor, Antigravity, HTTP AI Agents)
```json
{
  "mcpServers": {
    "erp": {
      "url": "http://127.0.0.1:5000/mcp",
      "headers": {
        "Authorization": "Bearer erp_mcp_<YOUR_TOKEN>"
      }
    }
  }
}
```

### Cách 2: Stdio Bridge (Cho các MCP client chỉ hỗ trợ `stdio`)
```json
{
  "mcpServers": {
    "erp": {
      "command": "node",
      "args": ["tools/mcp-bridge/erp-mcp-bridge.mjs"],
      "env": {
        "ERP_MCP_URL": "http://127.0.0.1:5000/mcp",
        "ERP_MCP_TOKEN": "erp_mcp_<YOUR_TOKEN>"
      }
    }
  }
}
```

## 3. Độ phủ 22 Scope trên toàn bộ 30 phân hệ ERP

| Scope | Phạm vi nghiệp vụ & phân hệ |
|---|---|
| `mcp.read.workspace` | Tổng quan công ty, tiền tệ hạch toán, chi nhánh |
| `mcp.read.masterdata` | Đối tác, mặt hàng/SKU, ĐVT, hệ thống tài khoản (COA), tỷ giá, điều khoản thanh toán |
| `mcp.read.workflow` | Hộp phê duyệt, chính sách ngưỡng N0/N1/N2, ủy quyền phê duyệt |
| `mcp.read.documents` | Tìm kiếm chứng từ, tác vụ tài liệu, tệp đính kèm, mẫu in, chứng thư số |
| `mcp.read.sales` | Báo giá, đơn bán (SO), giao hàng, trả hàng, bảng giá, tín dụng, tiến độ đơn, bậc giá, nghiệm thu |
| `mcp.read.crm` | Lead, người liên hệ, cơ hội bán hàng, hoạt động CRM |
| `mcp.read.purchasing` | Đề nghị mua (PR), đơn mua (PO), đối chiếu 3 bên, trả hàng mua, vận đơn SCM, giao việc mua, đề xuất mua, PO gia công |
| `mcp.read.inventory` | Tồn kho, thẻ kho, điều chỉnh, điều chuyển, tính giá vốn, WMS bins, giữ hàng, vật tư thay thế, kiện hàng, BOM, bùng nổ BOM, yêu cầu vật tư, sơ đồ kho, kiểm kê |
| `mcp.read.mfg` | Lệnh sản xuất (LSX), chốt tiêu hao NVL, bàn giao công đoạn, công đoạn, kế hoạch SX, phân công SX, gia công ngoài, nhật ký nhân công |
| `mcp.read.qms` | Lô kiểm tra QC, tiêu chuẩn chất lượng, AQL ISO 2859-1, CAPA, khiếu nại khách hàng |
| `mcp.read.finance` | Sổ cái, kỳ kế toán, BCTC luật định, khóa sổ, đánh giá tỷ giá, dự phòng, bút toán định kỳ, ngân sách, giá thành, bù trừ công nợ, Order P&L, chi phí chung |
| `mcp.read.receivables` | Hóa đơn AR, phiếu thu khách hàng, giấy báo Nợ/Có |
| `mcp.read.payables` | Hóa đơn AP, ứng trước NCC, tạm ứng nhân viên (TK 141), hóa đơn đầu vào |
| `mcp.read.treasury` | Quỹ tiền mặt & ngân hàng, chuyển tiền nội bộ, phiếu chi, sao kê ngân hàng, khoản vay |
| `mcp.read.assets` | Tài sản cố định (TSCĐ), khấu hao, thanh lý, công cụ dụng cụ (CCDC) |
| `mcp.read.hrm` | Hồ sơ nhân viên, quy tắc phép năm, sổ tồn phép, đơn nghỉ phép, tăng ca (OT), ca làm việc, chấm công ngày, tổng hợp công tháng |
| `mcp.write.hrm` | Tạo đơn nghỉ phép mới (kiểm tra trùng ngày, tồn phép năm & idempotent) |
| `mcp.read.payroll` | Kỳ lương, lương 3P, thưởng/phụ cấp/khấu trừ, chính sách & kê khai BHXH/BHYT/BHTN |
| `mcp.read.tax` | Mã thuế, tờ khai VAT/CIT/FCT/PIT, hóa đơn điện tử, nhà cung cấp HĐĐT, cutover số dư đầu kỳ |
| `mcp.read.projects` | Dự án, phiếu dịch vụ bảo hành, ca bán lẻ POS |
| `mcp.read.analytics` | Báo cáo BI, bảng điều khiển (Dashboard), bản chụp báo cáo |
| `mcp.read.enterprise` | Tập đoàn (IC, hợp nhất, EPM, GRC), ghi đè cấu hình, hợp đồng khung, lưu trữ dữ liệu, AI Governance, Web CMS, sinh mã, lịch lễ, ánh xạ import |

## 4. MCP Prompts & Resources tích hợp sẵn
- **Prompts (`prompts/list`, `prompts/get`):** `erp_executive_briefing`, `erp_inventory_bom_check`, `erp_hrm_leave_audit`, `erp_finance_close_checklist`.
- **Resources (`resources/list`, `resources/read`):** `erp://company/overview`, `erp://company/catalog`, `erp://token/scopes`.
