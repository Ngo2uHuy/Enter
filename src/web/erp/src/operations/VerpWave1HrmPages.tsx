import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Button, DocumentFrame, EmptyState, ErrorState, LoadingState, PermissionDeniedState, formatDecimal } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { isApiError } from '../api/problem';
import { useIdempotencyKey } from '../api/idempotency';
import { useCompanyScope } from '../session/CompanyScope';
import { FormField, SectionCard, StatusBadge, inputCls, tableWrapCls, thCls, thRightCls } from './uiHelpers';

interface LeaveReq {
  id: string; requestNo: string; employeeCode: string; leaveType: string; fromDate: string; toDate: string;
  sessionMode: string; leaveDays: string; handoverTo: string | null; reason: string; status: string; version: number;
}
interface QuotaRule {
  id: string; ruleCode: string; ruleName: string; baseAnnualDays: string; seniorityStepYears: number;
  seniorityBonusDays: string; maxCarryoverDays: string; isActive: boolean; version: number;
}
interface BalEntry {
  id: string; employeeCode: string; leaveYear: number; entryKind: string; deltaDays: string;
  balanceAfter: string; referenceNo: string | null; note: string | null; createdAt: string;
}
interface OtReq {
  id: string; requestNo: string; employeeCode: string; workDate: string; otHours: string;
  rateMultiplier: string; weightedHours: string; reason: string; status: string; version: number;
}
interface ShiftItem {
  id: string; shiftCode: string; shiftName: string; startTime: string; endTime: string;
  breakMinutes: number; lateGraceMinutes: number; isActive: boolean; version: number;
}
interface DailyTs {
  id: string; employeeCode: string; workDate: string; shiftCode: string; checkIn: string | null;
  checkOut: string | null; workUnits: string; missingPunch: boolean; absenceCode: string | null; version: number;
}
interface PayAddBill {
  id: string; billNo: string; periodYm: string; employeeCode: string; billKind: string;
  amountVnd: string; note: string | null; status: string; version: number;
}
interface EssSummary {
  employeeCode: string; currentLeaveBalanceDays: string; pendingLeaveRequests: number;
  approvedAdditionsVnd: string; approvedDeductionsVnd: string;
}

const leaveTypeNames: Record<string, string> = {
  P: 'Phép năm (P)',
  Ro: 'Không lương (Ro)',
  Om: 'Nghỉ ốm BHXH (Om)',
  TS: 'Thai sản (TS)',
  CH: 'Cưới hỏi / Hiếu (CH)',
};
const sessionNames: Record<string, string> = { full: 'Cả ngày', am: 'Buổi sáng', pm: 'Buổi chiều' };

export function LeaveRequestsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('hrm.leave_request.create');
  const canApprove = scope.can('hrm.leave_request.approve');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [requestNo, setRequestNo] = useState('NP-2026-002');
  const [employeeCode, setEmployeeCode] = useState('NV-001');
  const [leaveType, setLeaveType] = useState('P');
  const [fromDate, setFromDate] = useState('2026-12-24');
  const [toDate, setToDate] = useState('2026-12-25');
  const [sessionMode, setSessionMode] = useState('full');
  const [handoverTo, setHandoverTo] = useState('NV-002');
  const [reason, setReason] = useState('Nghỉ phép năm cá nhân');
  const [search, setSearch] = useState('');

  const q = useQuery({
    queryKey: scope.key('w1', 'leave-requests'),
    queryFn: async ({ signal }) => (await apiFetch<LeaveReq[]>(`${base}/hrm-suite/leave-requests`, { signal })).data,
    enabled: allowed,
  });

  const createMut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/leave-requests`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { requestNo, employeeCode, leaveType, fromDate, toDate, sessionMode, handoverTo: handoverTo || null, reason },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w1', 'leave-requests') }); },
  });

  const approveMut = useMutation({
    mutationFn: (r: LeaveReq) => apiFetch(`${base}/hrm-suite/leave-requests/${r.id}/approve`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${r.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'leave-requests') }); },
  });

  const transitionMut = useMutation({
    mutationFn: ({ r, action }: { r: LeaveReq; action: 'reject' | 'cancel' }) =>
      apiFetch(`${base}/hrm-suite/leave-requests/${r.id}/${action}`, {
        method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${r.version}"`,
      }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'leave-requests') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  const rows = (q.data ?? []).filter((r) => !search || `${r.requestNo} ${r.employeeCode} ${r.reason}`.toLowerCase().includes(search.toLowerCase()));

  return (
    <DocumentFrame title={t('w1.leavesTitle')} status="Đang hoạt động" subtitle={t('w1.leavesDesc')}>
      <div className="space-y-5">
        <SectionCard title="Tạo đơn xin nghỉ phép mới" subtitle="Tự kiểm tra quỹ phép năm, chặn trùng ngày nghỉ và hoàn phép khi hủy đơn đã duyệt">
          <form onSubmit={(e) => { e.preventDefault(); createMut.mutate(); }} className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <FormField label="Số đơn nghỉ phép"><input className={inputCls} value={requestNo} onChange={(e) => setRequestNo(e.target.value)} /></FormField>
            <FormField label="Mã nhân viên"><input className={inputCls} value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} /></FormField>
            <FormField label="Loại nghỉ phép">
              <select className={inputCls} value={leaveType} onChange={(e) => setLeaveType(e.target.value)}>
                <option value="P">Phép năm có lương (P)</option>
                <option value="Ro">Nghỉ không lương (Ro)</option>
                <option value="Om">Nghỉ ốm BHXH (Om)</option>
                <option value="TS">Thai sản (TS)</option>
                <option value="CH">Cưới hỏi / Hiếu (CH)</option>
              </select>
            </FormField>
            <FormField label="Buổi nghỉ">
              <select className={inputCls} value={sessionMode} onChange={(e) => setSessionMode(e.target.value)}>
                <option value="full">Cả ngày</option>
                <option value="am">Nửa ngày sáng</option>
                <option value="pm">Nửa ngày chiều</option>
              </select>
            </FormField>
            <FormField label="Từ ngày"><input type="date" className={inputCls} value={fromDate} onChange={(e) => setFromDate(e.target.value)} /></FormField>
            <FormField label="Đến ngày"><input type="date" className={inputCls} value={toDate} onChange={(e) => setToDate(e.target.value)} /></FormField>
            <FormField label="Người nhận bàn giao"><input className={inputCls} value={handoverTo} onChange={(e) => setHandoverTo(e.target.value)} /></FormField>
            <FormField label="Lý do nghỉ"><input className={inputCls} value={reason} onChange={(e) => setReason(e.target.value)} /></FormField>
            <div className="sm:col-span-2 lg:col-span-4 flex justify-end pt-1">
              <Button type="submit" pending={createMut.isPending}>{t('w1.submitLeave')}</Button>
            </div>
          </form>
          {createMut.isError ? <div className="mt-3"><ErrorState problem={isApiError(createMut.error) ? createMut.error.toProblem() : null} /></div> : null}
          {approveMut.isError ? <div className="mt-3"><ErrorState problem={isApiError(approveMut.error) ? approveMut.error.toProblem() : null} /></div> : null}
          {transitionMut.isError ? <div className="mt-3"><ErrorState problem={isApiError(transitionMut.error) ? transitionMut.error.toProblem() : null} /></div> : null}
        </SectionCard>

        <SectionCard
          title="Danh sách đơn xin nghỉ phép"
          count={rows.length}
          action={<input className="h-8 w-56 rounded-control border border-line bg-surface px-3 text-xs" value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Tìm số đơn, mã NV, lý do..." />}
        >
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} onRetry={() => void q.refetch()} /> : rows.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead>
                  <tr className="border-b border-line">
                    <th className={thCls}>Số đơn</th>
                    <th className={thCls}>Nhân viên</th>
                    <th className={thCls}>Loại phép</th>
                    <th className={thCls}>Thời gian nghỉ</th>
                    <th className={thRightCls}>Số ngày</th>
                    <th className={thCls}>Lý do</th>
                    <th className={thCls}>Trạng thái</th>
                    <th className={thRightCls}>Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-line">
                  {rows.map((r) => (
                    <tr key={r.id} className="hover:bg-muted/40">
                      <td className="px-3 py-2.5 font-mono text-xs font-medium">{r.requestNo}</td>
                      <td className="px-3 py-2.5">{r.employeeCode}</td>
                      <td className="px-3 py-2.5">{leaveTypeNames[r.leaveType] ?? r.leaveType} · <span className="text-xs text-fg-muted">{sessionNames[r.sessionMode] ?? r.sessionMode}</span></td>
                      <td className="px-3 py-2.5 whitespace-nowrap">{r.fromDate} → {r.toDate}</td>
                      <td className="px-3 py-2.5 text-right font-medium tabular-nums">{formatDecimal(r.leaveDays, { locale: i18n.language })}</td>
                      <td className="px-3 py-2.5 max-w-xs truncate" title={r.reason}>{r.reason}</td>
                      <td className="px-3 py-2.5"><StatusBadge status={r.status} /></td>
                      <td className="px-3 py-2.5 text-right">
                        <div className="inline-flex items-center gap-1.5">
                          {canApprove && r.status === 'submitted' ? (
                            <>
                              <Button variant="secondary" pending={approveMut.isPending} onClick={() => approveMut.mutate(r)}>{t('w1.approve')}</Button>
                              <Button variant="ghost" pending={transitionMut.isPending} onClick={() => transitionMut.mutate({ r, action: 'reject' })}>Từ chối</Button>
                            </>
                          ) : null}
                          {(r.status === 'submitted' || r.status === 'approved') ? (
                            <Button variant="ghost" pending={transitionMut.isPending} onClick={() => transitionMut.mutate({ r, action: 'cancel' })}>Hủy đơn</Button>
                          ) : null}
                        </div>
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

export function LeaveQuotasPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('hrm.leave_quota.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [ruleCode, setRuleCode] = useState('VN-STD-12');
  const [ruleName, setRuleName] = useState('Phép năm chuẩn BLLĐ (12 + 1/5 năm)');
  const [baseAnnualDays, setBaseAnnualDays] = useState('12');
  const [empCode, setEmpCode] = useState('NV-001');
  const [deltaDays, setDeltaDays] = useState('12');

  const rulesQ = useQuery({ queryKey: scope.key('w1', 'quota-rules'), queryFn: async ({ signal }) => (await apiFetch<QuotaRule[]>(`${base}/hrm-suite/leave-quota-rules`, { signal })).data, enabled: allowed });
  const ledgerQ = useQuery({ queryKey: scope.key('w1', 'leave-balances'), queryFn: async ({ signal }) => (await apiFetch<BalEntry[]>(`${base}/hrm-suite/leave-balances`, { signal })).data, enabled: allowed });

  const ruleMut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/leave-quota-rules`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { ruleCode, ruleName, baseAnnualDays, seniorityStepYears: 5, seniorityBonusDays: '1', maxCarryoverDays: '5' },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w1', 'quota-rules') }); },
  });
  const balMut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/leave-balances`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(),
      body: { employeeCode: empCode, leaveYear: 2026, entryKind: 'opening', deltaDays, referenceNo: 'OPEN-2026', note: 'Cấp phép năm đầu kỳ' },
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'leave-balances') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w1.quotasTitle')} status="Đang hoạt động" subtitle={t('w1.quotasDesc')}>
      <div className="space-y-5">
        <SectionCard title="Quy tắc cấp phép năm theo thâm niên" count={rulesQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); ruleMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-4">
            <FormField label="Mã quy tắc"><input className={inputCls} value={ruleCode} onChange={(e) => setRuleCode(e.target.value)} /></FormField>
            <FormField label="Tên quy tắc" className="sm:col-span-2"><input className={inputCls} value={ruleName} onChange={(e) => setRuleName(e.target.value)} /></FormField>
            <FormField label="Số ngày phép chuẩn/năm"><input className={inputCls} value={baseAnnualDays} onChange={(e) => setBaseAnnualDays(e.target.value)} /></FormField>
            <div className="sm:col-span-4 flex justify-end"><Button type="submit" pending={ruleMut.isPending}>{t('w1.createRule')}</Button></div>
          </form>
          {rulesQ.data && rulesQ.data.length > 0 ? (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Mã</th><th className={thCls}>Tên quy tắc</th><th className={thRightCls}>Phép chuẩn</th><th className={thRightCls}>Thâm niên</th><th className={thRightCls}>Chuyển tối đa</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {rulesQ.data.map((r) => (
                    <tr key={r.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{r.ruleCode}</td><td className="px-3 py-2">{r.ruleName}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.baseAnnualDays, { locale: i18n.language })}</td><td className="px-3 py-2 text-right">+{formatDecimal(r.seniorityBonusDays, { locale: i18n.language })} / {r.seniorityStepYears} năm</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.maxCarryoverDays, { locale: i18n.language })}</td></tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </SectionCard>

        <SectionCard title="Sổ cái biến động quỹ phép năm" count={ledgerQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); balMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3">
            <FormField label="Mã nhân viên"><input className={inputCls} value={empCode} onChange={(e) => setEmpCode(e.target.value)} /></FormField>
            <FormField label="Số ngày cấp / điều chỉnh"><input className={inputCls} value={deltaDays} onChange={(e) => setDeltaDays(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={balMut.isPending}>{t('w1.adjustBalance')}</Button></div>
          </form>
          {ledgerQ.isPending ? <LoadingState /> : ledgerQ.isError ? <ErrorState problem={isApiError(ledgerQ.error) ? ledgerQ.error.toProblem() : null} /> : ledgerQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Nhân viên</th><th className={thCls}>Năm</th><th className={thCls}>Loại biến động</th><th className={thRightCls}>Biến động</th><th className={thRightCls}>Số dư sau</th><th className={thCls}>Chứng từ</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {ledgerQ.data.map((b) => (
                    <tr key={b.id} className="hover:bg-muted/40"><td className="px-3 py-2">{b.employeeCode}</td><td className="px-3 py-2">{b.leaveYear}</td><td className="px-3 py-2"><StatusBadge status={b.entryKind} /></td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(b.deltaDays, { locale: i18n.language })}</td><td className="px-3 py-2 text-right font-semibold tabular-nums">{formatDecimal(b.balanceAfter, { locale: i18n.language })}</td><td className="px-3 py-2 font-mono text-xs">{b.referenceNo ?? '—'}</td></tr>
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

export function OvertimeRequestsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('hrm.overtime.manage');
  const canApprove = scope.can('hrm.overtime.approve');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [requestNo, setRequestNo] = useState('OT-2026-001');
  const [employeeCode, setEmployeeCode] = useState('NV-001');
  const [workDate, setWorkDate] = useState('2026-12-22');
  const [otHours, setOtHours] = useState('2.5');
  const [rateMultiplier, setRateMultiplier] = useState('1.5');
  const [reason, setReason] = useState('Hoàn thành đơn hàng gấp');

  const q = useQuery({ queryKey: scope.key('w1', 'overtime'), queryFn: async ({ signal }) => (await apiFetch<OtReq[]>(`${base}/hrm-suite/overtime-requests`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/overtime-requests`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { requestNo, employeeCode, workDate, otHours, rateMultiplier, reason },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w1', 'overtime') }); },
  });
  const appMut = useMutation({
    mutationFn: (o: OtReq) => apiFetch(`${base}/hrm-suite/overtime-requests/${o.id}/approve`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${o.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'overtime') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w1.overtimeTitle')} status="Đang hoạt động" subtitle={t('w1.overtimeDesc')}>
      <div className="space-y-5">
        <SectionCard title="Đăng ký làm thêm giờ (OT)">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3">
            <FormField label="Số đơn OT"><input className={inputCls} value={requestNo} onChange={(e) => setRequestNo(e.target.value)} /></FormField>
            <FormField label="Mã nhân viên"><input className={inputCls} value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} /></FormField>
            <FormField label="Ngày tăng ca"><input type="date" className={inputCls} value={workDate} onChange={(e) => setWorkDate(e.target.value)} /></FormField>
            <FormField label="Số giờ tăng ca"><input className={inputCls} value={otHours} onChange={(e) => setOtHours(e.target.value)} /></FormField>
            <FormField label="Hệ số tính lương">
              <select className={inputCls} value={rateMultiplier} onChange={(e) => setRateMultiplier(e.target.value)}>
                <option value="1.5">150% (Ngày thường)</option>
                <option value="2.0">200% (Cuối tuần)</option>
                <option value="3.0">300% (Ngày lễ)</option>
              </select>
            </FormField>
            <FormField label="Lý do tăng ca"><input className={inputCls} value={reason} onChange={(e) => setReason(e.target.value)} /></FormField>
            <div className="sm:col-span-3 flex justify-end"><Button type="submit" pending={mut.isPending}>{t('w1.submitOt')}</Button></div>
          </form>
        </SectionCard>
        <SectionCard title="Danh sách đơn làm thêm giờ" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Số đơn</th><th className={thCls}>Nhân viên</th><th className={thCls}>Ngày</th><th className={thRightCls}>Giờ OT</th><th className={thRightCls}>Hệ số</th><th className={thRightCls}>Giờ quy đổi</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((o) => (
                    <tr key={o.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{o.requestNo}</td><td className="px-3 py-2">{o.employeeCode}</td><td className="px-3 py-2">{o.workDate}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(o.otHours, { locale: i18n.language })}</td><td className="px-3 py-2 text-right">{o.rateMultiplier}x</td><td className="px-3 py-2 text-right font-semibold tabular-nums">{formatDecimal(o.weightedHours, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={o.status} /></td><td className="px-3 py-2 text-right">{canApprove && o.status === 'submitted' ? <Button variant="secondary" pending={appMut.isPending} onClick={() => appMut.mutate(o)}>{t('w1.approve')}</Button> : null}</td></tr>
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

export function ShiftTimesheetPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('hrm.shift_timesheet.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [shiftCode, setShiftCode] = useState('HC-01');
  const [shiftName, setShiftName] = useState('Ca hành chính 08:00 - 17:30');
  const [empCode, setEmpCode] = useState('NV-001');
  const [workDate, setWorkDate] = useState('2026-12-22');
  const [checkIn, setCheckIn] = useState('08:02');
  const [checkOut, setCheckOut] = useState('17:35');
  const [aggMsg, setAggMsg] = useState<string | null>(null);

  const shiftsQ = useQuery({ queryKey: scope.key('w1', 'shifts'), queryFn: async ({ signal }) => (await apiFetch<ShiftItem[]>(`${base}/hrm-suite/shifts`, { signal })).data, enabled: allowed });
  const tsQ = useQuery({ queryKey: scope.key('w1', 'daily-ts'), queryFn: async ({ signal }) => (await apiFetch<DailyTs[]>(`${base}/hrm-suite/daily-timesheets`, { signal })).data, enabled: allowed });

  const shiftMut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/shifts`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { shiftCode, shiftName, startTime: '08:00', endTime: '17:30', breakMinutes: 90, lateGraceMinutes: 10 },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w1', 'shifts') }); },
  });
  const tsMut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/daily-timesheets`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(),
      body: { employeeCode: empCode, workDate, shiftCode, checkIn: checkIn || null, checkOut: checkOut || null, workUnits: '1', absenceCode: null },
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'daily-ts') }); },
  });
  const aggMut = useMutation({
    mutationFn: async () => (await apiFetch<{ aggregatedDays: number }>(`${base}/hrm-suite/daily-timesheets/aggregate?periodYm=${encodeURIComponent(workDate.slice(0, 7))}&employeeCode=${encodeURIComponent(empCode)}`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(),
    })).data,
    onSuccess: (res) => setAggMsg(`Đã tổng hợp ${res.aggregatedDays} ngày công sang Bảng tổng hợp công tháng ${workDate.slice(0, 7)}.`),
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w1.shiftsTitle')} status="Đang hoạt động" subtitle={t('w1.shiftsDesc')}>
      <div className="space-y-5">
        <SectionCard title="Cấu hình ca làm việc" count={shiftsQ.data?.length ?? 0}>
          <form onSubmit={(e) => { e.preventDefault(); shiftMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-3">
            <FormField label="Mã ca"><input className={inputCls} value={shiftCode} onChange={(e) => setShiftCode(e.target.value)} /></FormField>
            <FormField label="Tên ca làm việc"><input className={inputCls} value={shiftName} onChange={(e) => setShiftName(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={shiftMut.isPending}>{t('w1.createShift')}</Button></div>
          </form>
          {shiftsQ.data && shiftsQ.data.length > 0 ? (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Mã ca</th><th className={thCls}>Tên ca</th><th className={thCls}>Khung giờ</th><th className={thRightCls}>Nghỉ trưa (phút)</th></tr></thead>
                <tbody className="divide-y divide-line">{shiftsQ.data.map((s) => (<tr key={s.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{s.shiftCode}</td><td className="px-3 py-2">{s.shiftName}</td><td className="px-3 py-2">{s.startTime} - {s.endTime}</td><td className="px-3 py-2 text-right">{s.breakMinutes}</td></tr>))}</tbody>
              </table>
            </div>
          ) : null}
        </SectionCard>

        <SectionCard
          title="Bảng chấm công chi tiết theo ngày"
          count={tsQ.data?.length ?? 0}
          action={<Button variant="secondary" pending={aggMut.isPending} onClick={() => aggMut.mutate()}>Tổng hợp sang bảng công tháng</Button>}
        >
          <form onSubmit={(e) => { e.preventDefault(); tsMut.mutate(); }} className="mb-4 grid gap-3 sm:grid-cols-5">
            <FormField label="Mã nhân viên"><input className={inputCls} value={empCode} onChange={(e) => setEmpCode(e.target.value)} /></FormField>
            <FormField label="Ngày công"><input type="date" className={inputCls} value={workDate} onChange={(e) => setWorkDate(e.target.value)} /></FormField>
            <FormField label="Giờ vào (HH:mm)"><input className={inputCls} value={checkIn} onChange={(e) => setCheckIn(e.target.value)} /></FormField>
            <FormField label="Giờ ra (HH:mm)"><input className={inputCls} value={checkOut} onChange={(e) => setCheckOut(e.target.value)} /></FormField>
            <div className="flex items-end"><Button type="submit" pending={tsMut.isPending}>{t('w1.recordTimesheet')}</Button></div>
          </form>
          {aggMsg ? <p className="mb-3 rounded-control bg-emerald-50 px-3 py-2 text-xs font-medium text-emerald-700">{aggMsg}</p> : null}
          {tsQ.isPending ? <LoadingState /> : tsQ.isError ? <ErrorState problem={isApiError(tsQ.error) ? tsQ.error.toProblem() : null} /> : tsQ.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Nhân viên</th><th className={thCls}>Ngày</th><th className={thCls}>Ca</th><th className={thCls}>Giờ vào / ra</th><th className={thRightCls}>Công</th><th className={thCls}>Cảnh báo</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {tsQ.data.map((r) => (
                    <tr key={r.id} className="hover:bg-muted/40"><td className="px-3 py-2">{r.employeeCode}</td><td className="px-3 py-2">{r.workDate}</td><td className="px-3 py-2 font-mono text-xs">{r.shiftCode}</td><td className="px-3 py-2">{r.checkIn ?? '—'} / {r.checkOut ?? '—'}</td><td className="px-3 py-2 text-right tabular-nums">{formatDecimal(r.workUnits, { locale: i18n.language })}</td><td className="px-3 py-2">{r.missingPunch ? <StatusBadge status="failed" /> : <StatusBadge status="passed" />}</td></tr>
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

export function PayrollAdditionsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const allowed = scope.can('pay.addition.manage');
  const key = useIdempotencyKey();
  const base = scope.basePath;

  const [billNo, setBillNo] = useState('ADD-2026-001');
  const [periodYm, setPeriodYm] = useState('2026-12');
  const [employeeCode, setEmployeeCode] = useState('NV-001');
  const [billKind, setBillKind] = useState('bonus');
  const [amountVnd, setAmountVnd] = useState('2000000');
  const [note, setNote] = useState('Thưởng hoàn thành tiến độ tháng 12');

  const q = useQuery({ queryKey: scope.key('w1', 'pay-additions'), queryFn: async ({ signal }) => (await apiFetch<PayAddBill[]>(`${base}/hrm-suite/payroll-additions`, { signal })).data, enabled: allowed });
  const mut = useMutation({
    mutationFn: () => apiFetch(`${base}/hrm-suite/payroll-additions`, {
      method: 'POST', idempotencyKey: key.get(),
      body: { billNo, periodYm, employeeCode, billKind, amountVnd, note },
    }),
    onSuccess: () => { key.rotate(); void qc.invalidateQueries({ queryKey: scope.key('w1', 'pay-additions') }); },
  });
  const appMut = useMutation({
    mutationFn: (b: PayAddBill) => apiFetch(`${base}/hrm-suite/payroll-additions/${b.id}/approve`, {
      method: 'POST', idempotencyKey: crypto.randomUUID(), ifMatch: `"${b.version}"`,
    }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: scope.key('w1', 'pay-additions') }); },
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w1.additionsTitle')} status="Đang hoạt động" subtitle={t('w1.additionsDesc')}>
      <div className="space-y-5">
        <SectionCard title="Lập chứng từ cộng / trừ kỳ lương">
          <form onSubmit={(e) => { e.preventDefault(); mut.mutate(); }} className="grid gap-3 sm:grid-cols-3">
            <FormField label="Số chứng từ"><input className={inputCls} value={billNo} onChange={(e) => setBillNo(e.target.value)} /></FormField>
            <FormField label="Kỳ lương (YYYY-MM)"><input className={inputCls} value={periodYm} onChange={(e) => setPeriodYm(e.target.value)} /></FormField>
            <FormField label="Mã nhân viên"><input className={inputCls} value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} /></FormField>
            <FormField label="Loại khoản">
              <select className={inputCls} value={billKind} onChange={(e) => setBillKind(e.target.value)}>
                <option value="bonus">Thưởng</option>
                <option value="allowance">Phụ cấp</option>
                <option value="deduction">Khấu trừ</option>
                <option value="advance">Tạm ứng lương</option>
              </select>
            </FormField>
            <FormField label="Số tiền (VND)"><input className={inputCls} value={amountVnd} onChange={(e) => setAmountVnd(e.target.value)} /></FormField>
            <FormField label="Diễn giải"><input className={inputCls} value={note} onChange={(e) => setNote(e.target.value)} /></FormField>
            <div className="sm:col-span-3 flex justify-end"><Button type="submit" pending={mut.isPending}>{t('w1.createAddition')}</Button></div>
          </form>
        </SectionCard>
        <SectionCard title="Danh sách khoản cộng / trừ kỳ lương" count={q.data?.length ?? 0}>
          {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : q.data.length === 0 ? <EmptyState title={t('s2.empty')} /> : (
            <div className={tableWrapCls}>
              <table className="w-full text-sm">
                <thead><tr className="border-b border-line"><th className={thCls}>Số CT</th><th className={thCls}>Kỳ</th><th className={thCls}>Nhân viên</th><th className={thCls}>Loại</th><th className={thRightCls}>Số tiền (VND)</th><th className={thCls}>Trạng thái</th><th className={thRightCls}>Thao tác</th></tr></thead>
                <tbody className="divide-y divide-line">
                  {q.data.map((b) => (
                    <tr key={b.id} className="hover:bg-muted/40"><td className="px-3 py-2 font-mono text-xs">{b.billNo}</td><td className="px-3 py-2">{b.periodYm}</td><td className="px-3 py-2">{b.employeeCode}</td><td className="px-3 py-2"><StatusBadge status={b.billKind} /></td><td className="px-3 py-2 text-right font-medium tabular-nums">{formatDecimal(b.amountVnd, { locale: i18n.language })}</td><td className="px-3 py-2"><StatusBadge status={b.status} /></td><td className="px-3 py-2 text-right">{b.status === 'draft' ? <Button variant="secondary" pending={appMut.isPending} onClick={() => appMut.mutate(b)}>{t('w1.approve')}</Button> : null}</td></tr>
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

export function MyPayslipsPage() {
  const { t, i18n } = useTranslation();
  const scope = useCompanyScope();
  const allowed = scope.can('pay.my_payslip.view');
  const [employeeCode, setEmployeeCode] = useState('NV-001');
  const base = scope.basePath;

  const q = useQuery({
    queryKey: scope.key('w1', 'my-payslips', employeeCode),
    queryFn: async ({ signal }) => (await apiFetch<EssSummary>(`${base}/hrm-suite/my-payslips?employeeCode=${encodeURIComponent(employeeCode)}`, { signal })).data,
    enabled: allowed,
  });

  if (!allowed) return <PermissionDeniedState />;
  return (
    <DocumentFrame title={t('w1.essTitle')} status="Đang hoạt động" subtitle={t('w1.essDesc')}>
      <div className="space-y-5">
        <SectionCard title="Tra cứu thông tin nhân viên (ESS)">
          <div className="flex flex-wrap items-end gap-3">
            <FormField label="Mã nhân viên" className="w-56"><input className={inputCls} value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} /></FormField>
            <Button variant="secondary" onClick={() => void q.refetch()}>{t('w1.refresh')}</Button>
          </div>
        </SectionCard>
        {q.isPending ? <LoadingState /> : q.isError ? <ErrorState problem={isApiError(q.error) ? q.error.toProblem() : null} /> : (
          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div className="rounded-surface border border-line bg-surface p-5 shadow-2xs"><div className="text-xs font-medium text-fg-muted">{t('w1.leaveBalance')}</div><div className="mt-2 text-3xl font-semibold text-accent tabular-nums">{formatDecimal(q.data.currentLeaveBalanceDays, { locale: i18n.language })}</div></div>
            <div className="rounded-surface border border-line bg-surface p-5 shadow-2xs"><div className="text-xs font-medium text-fg-muted">{t('w1.pendingLeaves')}</div><div className="mt-2 text-3xl font-semibold text-amber-600 tabular-nums">{q.data.pendingLeaveRequests}</div></div>
            <div className="rounded-surface border border-line bg-surface p-5 shadow-2xs"><div className="text-xs font-medium text-fg-muted">{t('w1.approvedAdditions')}</div><div className="mt-2 text-3xl font-semibold text-emerald-600 tabular-nums">{formatDecimal(q.data.approvedAdditionsVnd, { locale: i18n.language })}</div></div>
            <div className="rounded-surface border border-line bg-surface p-5 shadow-2xs"><div className="text-xs font-medium text-fg-muted">{t('w1.approvedDeductions')}</div><div className="mt-2 text-3xl font-semibold text-rose-600 tabular-nums">{formatDecimal(q.data.approvedDeductionsVnd, { locale: i18n.language })}</div></div>
          </div>
        )}
      </div>
    </DocumentFrame>
  );
}
