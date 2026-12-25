import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { companyBasePath } from '@erp/api-client';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useIdempotencyKey } from '../api/idempotency';
import { isApiError } from '../api/problem';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';

interface McpTokenItem {
  id: string;
  name: string;
  tokenPrefix: string;
  allowedScopes: string[];
  expiresAt: string | null;
  revokedAt: string | null;
  lastUsedAt: string | null;
  createdBy: string;
  createdAt: string;
  version: number;
}

interface McpTokensResponse {
  items: McpTokenItem[];
  availableScopes: string[];
  protocolVersion: string;
  endpointPath: string;
  totalTools?: number;
}

interface McpToolCatalogItem {
  name: string;
  requiredScope: string;
  description: string;
  readOnly: boolean;
  idempotent: boolean;
}

interface CreatedMcpTokenResponse {
  token: McpTokenItem;
  plaintextToken: string;
}

interface McpAuditLogItem {
  id: string;
  tokenId: string;
  tokenPrefix: string;
  rpcMethod: string;
  toolName: string | null;
  status: string;
  errorCode: string | null;
  durationMs: number;
  correlationId: string;
  createdAt: string;
}

const SCOPE_DESCRIPTIONS: Record<string, string> = {
  'mcp.read.workspace': 'Tổng quan công ty & chi nhánh',
  'mcp.read.masterdata': 'Danh mục nền (đối tác, SKU, ĐVT, COA, tỷ giá)',
  'mcp.read.workflow': 'Phê duyệt, chính sách ngưỡng & ủy quyền',
  'mcp.read.documents': 'Tìm kiếm tài liệu, tệp, mẫu in & chữ ký số',
  'mcp.read.sales': 'Bán hàng (báo giá, SO, giao hàng, trả hàng, bậc giá)',
  'mcp.read.crm': 'CRM (Lead, liên hệ, cơ hội, lịch hẹn)',
  'mcp.read.purchasing': 'Mua hàng (PR, PO, đối chiếu 3 bên, đề xuất mua)',
  'mcp.read.inventory': 'Kho & BOM (tồn kho, thẻ kho, BOM, bùng nổ, kiểm kê)',
  'mcp.read.mfg': 'Sản xuất (LSX, công đoạn, kế hoạch, phân công, gia công)',
  'mcp.read.qms': 'Chất lượng (lô QC, tiêu chuẩn, AQL, CAPA, khiếu nại)',
  'mcp.read.finance': 'Kế toán QT (sổ cái, kỳ, BCTC, khóa sổ, giá thành, P&L)',
  'mcp.read.receivables': 'Phải thu (hóa đơn AR, phiếu thu, giấy báo)',
  'mcp.read.payables': 'Phải trả (hóa đơn AP, ứng trước, tạm ứng NV)',
  'mcp.read.treasury': 'Quỹ & Ngân hàng (tài khoản, chuyển tiền, sao kê, vay)',
  'mcp.read.assets': 'Tài sản cố định (TSCĐ), khấu hao & CCDC',
  'mcp.read.hrm': 'Nhân sự (hồ sơ NV, phép năm, tăng ca, ca, chấm công)',
  'mcp.write.hrm': 'Ghi: Tạo đơn nghỉ phép (idempotent)',
  'mcp.read.payroll': 'Tiền lương (kỳ lương, lương 3P, thưởng/phụ cấp, BHXH)',
  'mcp.read.tax': 'Thuế & HĐĐT (mã thuế, tờ khai VAT/CIT/FCT/PIT, cutover)',
  'mcp.read.projects': 'Dự án, phiếu dịch vụ & ca bán lẻ POS',
  'mcp.read.analytics': 'Báo cáo BI, dashboard & bản chụp báo cáo',
  'mcp.read.enterprise': 'Tập đoàn (IC, hợp nhất, EPM, GRC, CMS, sinh mã, AI Gov)',
};

export function McpServerPage() {
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const createKey = useIdempotencyKey();

  const [name, setName] = useState('External AI Assistant');
  const [expiresInDays, setExpiresInDays] = useState('90');
  const [selectedScopes, setSelectedScopes] = useState<string[]>([
    'mcp.read.workspace',
    'mcp.read.masterdata',
    'mcp.read.sales',
    'mcp.read.purchasing',
    'mcp.read.inventory',
    'mcp.read.finance',
    'mcp.read.hrm',
  ]);
  const [revealedToken, setRevealedToken] = useState<string | null>(null);
  const [copied, setCopied] = useState<'token' | 'http' | 'stdio' | null>(null);
  const [probeOutput, setProbeOutput] = useState<string | null>(null);
  const [probeBusy, setProbeBusy] = useState(false);
  const [toolFilter, setToolFilter] = useState('');

  const canView = scope.can('int.mcp.view');
  const canManage = scope.can('int.mcp.manage');

  const tokensQ = useQuery({
    queryKey: scope.key('mcp', 'tokens'),
    queryFn: async ({ signal }) => (await apiFetch<McpTokensResponse>(`${base}/mcp-server/tokens`, { signal })).data,
    enabled: canView,
  });

  const toolsQ = useQuery({
    queryKey: scope.key('mcp', 'tools'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: McpToolCatalogItem[]; total: number }>(`${base}/mcp-server/tools`, { signal })).data,
    enabled: canView,
  });

  const logsQ = useQuery({
    queryKey: scope.key('mcp', 'audit-logs'),
    queryFn: async ({ signal }) => (await apiFetch<{ items: McpAuditLogItem[] }>(`${base}/mcp-server/audit-logs?limit=50`, { signal })).data.items,
    enabled: canView,
  });

  const createMut = useMutation({
    mutationFn: () => {
      const days = expiresInDays.trim() === '' ? null : parseInt(expiresInDays.trim(), 10);
      return apiFetch<CreatedMcpTokenResponse>(`${base}/mcp-server/tokens`, {
        method: 'POST',
        idempotencyKey: createKey.get(),
        body: { name, allowedScopes: selectedScopes, expiresInDays: Number.isFinite(days) ? days : null },
      });
    },
    onSuccess: (res) => {
      createKey.rotate();
      setRevealedToken(res.data.plaintextToken);
      setProbeOutput(null);
      void qc.invalidateQueries({ queryKey: scope.key('mcp', 'tokens') });
    },
  });

  const revokeMut = useMutation({
    mutationFn: (item: McpTokenItem) =>
      apiFetch(`${base}/mcp-server/tokens/${item.id}/revoke`, {
        method: 'POST',
        idempotencyKey: crypto.randomUUID(),
        ifMatch: `"${item.version}"`,
      }),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: scope.key('mcp', 'tokens') });
    },
  });

  const availableScopes = tokensQ.data?.availableScopes ?? Object.keys(SCOPE_DESCRIPTIONS);

  function toggleScope(sc: string) {
    setSelectedScopes((prev) => (prev.includes(sc) ? prev.filter((x) => x !== sc) : [...prev, sc]));
  }

  function selectAllReadOnly() {
    setSelectedScopes(availableScopes.filter((s) => s.startsWith('mcp.read.')));
  }

  const mcpUrl = `${window.location.origin}/mcp`;
  const tokenPlaceholder = revealedToken ?? '<DAN_MCP_TOKEN_VAO_DAY>';
  const httpConfigJson = JSON.stringify(
    {
      mcpServers: {
        erp: {
          url: mcpUrl,
          headers: { Authorization: `Bearer ${tokenPlaceholder}` },
        },
      },
    },
    null,
    2,
  );
  const stdioConfigJson = JSON.stringify(
    {
      mcpServers: {
        erp: {
          command: 'node',
          args: ['tools/mcp-bridge/erp-mcp-bridge.mjs'],
          env: {
            ERP_MCP_URL: mcpUrl,
            ERP_MCP_TOKEN: tokenPlaceholder,
          },
        },
      },
    },
    null,
    2,
  );

  async function copyText(text: string, kind: 'token' | 'http' | 'stdio') {
    await navigator.clipboard.writeText(text);
    setCopied(kind);
    window.setTimeout(() => setCopied(null), 2000);
  }

  async function runLiveProbe() {
    if (!revealedToken) return;
    setProbeBusy(true);
    try {
      const res = await fetch('/mcp', {
        method: 'POST',
        headers: {
          'content-type': 'application/json',
          authorization: `Bearer ${revealedToken}`,
        },
        body: JSON.stringify({ jsonrpc: '2.0', id: 1, method: 'tools/list', params: {} }),
      });
      const json = (await res.json()) as unknown;
      setProbeOutput(JSON.stringify(json, null, 2));
      void qc.invalidateQueries({ queryKey: scope.key('mcp', 'audit-logs') });
    } catch (err) {
      setProbeOutput(String(err));
    } finally {
      setProbeBusy(false);
    }
  }

  if (!canView) return <PermissionDeniedState />;

  const filteredTools = (toolsQ.data?.items ?? []).filter((t) => {
    const q = toolFilter.trim().toLowerCase();
    if (!q) return true;
    return t.name.toLowerCase().includes(q) || t.requiredScope.toLowerCase().includes(q) || t.description.toLowerCase().includes(q);
  });

  return (
    <DocumentFrame
      title="MCP Server & Tích hợp AI toàn hệ thống (INT-02)"
      status="active"
      subtitle={`Model Context Protocol ${tokensQ.data?.protocolVersion ?? '2025-03-26'} • ${toolsQ.data?.total ?? tokensQ.data?.totalTools ?? 0} công cụ trên toàn bộ 30 phân hệ ERP • Cô lập tuyệt đối theo công ty & RLS`}
    >
      <div className="space-y-6">
        <SectionCard
          title="Thông tin kết nối MCP Endpoint (Streamable HTTP & Stdio Bridge)"
          subtitle="Hỗ trợ cả kết nối trực tiếp Streamable HTTP (Claude, Cursor, Antigravity) và cầu nối Stdio CLI cho các client cũ."
        >
          <div className="grid gap-4 lg:grid-cols-2">
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold text-fg-muted">1. Cấu hình Streamable HTTP (Khuyến nghị)</span>
                <Button variant="secondary" onClick={() => void copyText(httpConfigJson, 'http')}>
                  {copied === 'http' ? 'Đã sao chép' : 'Sao chép JSON'}
                </Button>
              </div>
              <pre className="max-h-44 overflow-auto rounded-control border border-line bg-muted/50 p-3 font-mono text-xs text-fg">
                {httpConfigJson}
              </pre>
            </div>
            <div className="space-y-2">
              <div className="flex items-center justify-between">
                <span className="text-xs font-semibold text-fg-muted">2. Cấu hình Stdio Bridge (Cho client chỉ dùng stdio)</span>
                <Button variant="secondary" onClick={() => void copyText(stdioConfigJson, 'stdio')}>
                  {copied === 'stdio' ? 'Đã sao chép' : 'Sao chép JSON'}
                </Button>
              </div>
              <pre className="max-h-44 overflow-auto rounded-control border border-line bg-muted/50 p-3 font-mono text-xs text-fg">
                {stdioConfigJson}
              </pre>
            </div>
          </div>
        </SectionCard>

        {canManage && (
          <SectionCard title="Cấp phát MCP API Token mới" subtitle="Secret chỉ hiển thị đúng một lần sau khi tạo; hệ thống chỉ lưu mã băm SHA-256.">
            <form
              onSubmit={(e) => {
                e.preventDefault();
                createMut.mutate();
              }}
              className="space-y-4"
            >
              <div className="grid gap-3 sm:grid-cols-3">
                <FormField label="Tên ứng dụng / đối tác kết nối" className="sm:col-span-2">
                  <input className={inputCls} value={name} onChange={(e) => setName(e.target.value)} required />
                </FormField>
                <FormField label="Thời hạn (ngày, 1–365)">
                  <input className={inputCls} value={expiresInDays} onChange={(e) => setExpiresInDays(e.target.value)} placeholder="90" />
                </FormField>
              </div>

              <div>
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <span className="text-xs font-medium text-fg-muted">
                    Phạm vi quyền được phép gọi ({selectedScopes.length}/{availableScopes.length} scope)
                  </span>
                  <div className="flex items-center gap-2">
                    <Button type="button" variant="secondary" onClick={selectAllReadOnly}>
                      Chọn toàn bộ quyền Đọc (Read-Only)
                    </Button>
                    <Button type="button" variant="secondary" onClick={() => setSelectedScopes([])}>
                      Bỏ chọn tất cả
                    </Button>
                  </div>
                </div>
                <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
                  {availableScopes.map((sc) => {
                    const checked = selectedScopes.includes(sc);
                    const inputId = `mcp-scope-${sc}`;
                    return (
                      <label
                        key={sc}
                        htmlFor={inputId}
                        aria-label={sc}
                        className={`flex cursor-pointer items-start gap-2 rounded-control border px-3 py-2 text-xs transition-colors ${
                          checked ? 'border-accent bg-accent/5 text-fg' : 'border-line bg-surface text-fg-muted hover:bg-muted/30'
                        }`}
                      >
                        <input
                          id={inputId}
                          type="checkbox"
                          className="mt-0.5"
                          checked={checked}
                          onChange={() => toggleScope(sc)}
                        />
                        <span>
                          <span className="block font-mono font-semibold text-fg">{sc}</span>
                          <span className="text-fg-muted">{SCOPE_DESCRIPTIONS[sc] ?? sc}</span>
                        </span>
                      </label>
                    );
                  })}
                </div>
              </div>

              <div className="flex flex-wrap items-center gap-3">
                <Button type="submit" pending={createMut.isPending} disabled={selectedScopes.length === 0}>
                  Tạo MCP Token
                </Button>
                {createMut.isError && (
                  <span className="text-xs text-danger">
                    {isApiError(createMut.error) ? createMut.error.message : 'Không thể tạo token.'}
                  </span>
                )}
              </div>
            </form>

            {revealedToken && (
              <div className="mt-4 space-y-3 rounded-surface border border-emerald-300 bg-emerald-50/70 p-4 dark:border-emerald-800 dark:bg-emerald-950/40">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <div className="text-sm font-semibold text-emerald-900 dark:text-emerald-200">
                      Token vừa tạo (sao chép ngay — sẽ không hiển thị lại)
                    </div>
                    <code className="mt-1 block break-all font-mono text-xs text-emerald-800 dark:text-emerald-300">
                      {revealedToken}
                    </code>
                  </div>
                  <div className="flex items-center gap-2">
                    <Button variant="secondary" onClick={() => void copyText(revealedToken, 'token')}>
                      {copied === 'token' ? 'Đã sao chép' : 'Sao chép Token'}
                    </Button>
                    <Button variant="secondary" pending={probeBusy} onClick={() => void runLiveProbe()}>
                      Thử gọi tools/list
                    </Button>
                  </div>
                </div>
                {probeOutput && (
                  <pre className="max-h-56 overflow-auto rounded-control border border-line bg-surface p-3 font-mono text-xs text-fg">
                    {probeOutput}
                  </pre>
                )}
              </div>
            )}
          </SectionCard>
        )}

        <SectionCard title="Danh sách MCP API Token" count={tokensQ.data?.items.length ?? 0}>
          {tokensQ.isPending ? (
            <LoadingState />
          ) : tokensQ.isError ? (
            <ErrorState problem={isApiError(tokensQ.error) ? tokensQ.error.toProblem() : null} onRetry={() => void tokensQ.refetch()} />
          ) : tokensQ.data.items.length === 0 ? (
            <EmptyState title="Chưa có MCP token nào được cấp phát trong công ty này." />
          ) : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Tên kết nối</th>
                    <th className={thCls}>Tiền tố</th>
                    <th className={thCls}>Phạm vi quyền</th>
                    <th className={thCls}>Lần dùng cuối</th>
                    <th className={thCls}>Trạng thái</th>
                    <th className={thRightCls}>Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {tokensQ.data.items.map((tk) => {
                    const isRevoked = Boolean(tk.revokedAt);
                    return (
                      <tr key={tk.id} className="hover:bg-muted/30 transition-colors">
                        <td className="px-3 py-2.5 font-medium">{tk.name}</td>
                        <td className="px-3 py-2.5 font-mono text-xs">{tk.tokenPrefix}…</td>
                        <td className="px-3 py-2.5">
                          <div className="flex flex-wrap gap-1">
                            {tk.allowedScopes.slice(0, 6).map((s) => (
                              <span key={s} className="rounded bg-muted px-1.5 py-0.5 font-mono text-[11px] text-fg-muted">
                                {s}
                              </span>
                            ))}
                            {tk.allowedScopes.length > 6 && (
                              <span className="rounded bg-muted px-1.5 py-0.5 text-[11px] font-medium text-fg-muted">
                                +{tk.allowedScopes.length - 6} scope
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="px-3 py-2.5 text-xs text-fg-muted">
                          {tk.lastUsedAt ? new Date(tk.lastUsedAt).toLocaleString() : 'Chưa dùng'}
                        </td>
                        <td className="px-3 py-2.5">
                          <StatusBadge status={isRevoked ? 'cancelled' : 'active'} />
                        </td>
                        <td className="px-3 py-2.5 text-right">
                          {canManage && !isRevoked && (
                            <Button variant="secondary" pending={revokeMut.isPending} onClick={() => revokeMut.mutate(tk)}>
                              Thu hồi
                            </Button>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard
          title="Danh mục công cụ MCP toàn hệ thống (Tool Explorer)"
          count={filteredTools.length}
          subtitle="Toàn bộ công cụ được mở cho bên thứ 3 qua /mcp (chỉ hiển thị cho client các công cụ khớp scope của token)."
          action={
            <input
              className="h-8 w-64 rounded-control border border-line bg-surface px-3 text-xs text-fg focus:border-accent focus:outline-none"
              placeholder="Lọc theo tên công cụ hoặc scope…"
              value={toolFilter}
              onChange={(e) => setToolFilter(e.target.value)}
            />
          }
        >
          {toolsQ.isPending ? (
            <LoadingState />
          ) : (
            <div className={`${tableWrapCls} max-h-96 overflow-y-auto`}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Tên công cụ MCP</th>
                    <th className={thCls}>Scope yêu cầu</th>
                    <th className={thCls}>Loại</th>
                    <th className={thCls}>Mô tả nghiệp vụ</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {filteredTools.map((tl) => (
                    <tr key={tl.name} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2 font-mono text-xs font-medium text-fg">{tl.name}</td>
                      <td className="px-3 py-2 font-mono text-xs text-fg-muted">{tl.requiredScope}</td>
                      <td className="px-3 py-2">
                        <StatusBadge status={tl.readOnly ? 'active' : 'pending'} />
                      </td>
                      <td className="px-3 py-2 text-xs text-fg-muted">{tl.description}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>

        <SectionCard title="Nhật ký gọi công cụ MCP (Audit Log)" count={logsQ.data?.length ?? 0}>
          {logsQ.isPending ? (
            <LoadingState />
          ) : logsQ.isError ? (
            <ErrorState problem={isApiError(logsQ.error) ? logsQ.error.toProblem() : null} onRetry={() => void logsQ.refetch()} />
          ) : logsQ.data.length === 0 ? (
            <EmptyState title="Chưa có lượt gọi MCP nào được ghi nhận." />
          ) : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Thời điểm</th>
                    <th className={thCls}>Token</th>
                    <th className={thCls}>Phương thức / Công cụ</th>
                    <th className={thCls}>Kết quả</th>
                    <th className={thRightCls}>Thời gian (ms)</th>
                    <th className={thCls}>Mã lỗi / Correlation</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {logsQ.data.map((lg) => (
                    <tr key={lg.id} className="hover:bg-muted/30 transition-colors">
                      <td className="px-3 py-2 text-xs text-fg-muted">{new Date(lg.createdAt).toLocaleString()}</td>
                      <td className="px-3 py-2 font-mono text-xs">{lg.tokenPrefix}…</td>
                      <td className="px-3 py-2 font-mono text-xs">
                        {lg.rpcMethod}
                        {lg.toolName ? ` → ${lg.toolName}` : ''}
                      </td>
                      <td className="px-3 py-2">
                        <StatusBadge status={lg.status === 'ok' ? 'approved' : lg.status === 'denied' ? 'rejected' : 'failed'} />
                      </td>
                      <td className="px-3 py-2 text-right tabular-nums">{lg.durationMs}</td>
                      <td className="px-3 py-2 font-mono text-xs text-fg-muted">
                        {lg.errorCode ?? lg.correlationId.slice(0, 12)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </SectionCard>
      </div>
    </DocumentFrame>
  );
}
