import { useState } from 'react';
import { Button } from '@erp/design-system';
import { useCompanyScope } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';

export interface PrintVoucherColumn {
  key: string;
  label: string;
  align?: 'left' | 'right' | 'center';
}

export interface PrintVoucherData {
  formCode: string;
  title: string;
  voucherNo: string;
  voucherDate: string;
  status?: string;
  meta: ReadonlyArray<{ label: string; value: string }>;
  columns: readonly PrintVoucherColumn[];
  rows: ReadonlyArray<Record<string, string>>;
  totals?: ReadonlyArray<{ label: string; value: string }>;
  note?: string;
  signatures?: readonly string[];
}

export function PrintVoucherModal({
  voucher,
  onClose,
}: {
  voucher: PrintVoucherData | null;
  onClose: () => void;
}) {
  const scope = useCompanyScope();
  const session = useSession();
  const [paperSize, setPaperSize] = useState<'A4' | 'A5'>('A4');

  if (!voucher) return null;

  const matchedCompany = session.memberships
    .flatMap((m) => m.companies)
    .find((c) => c.id === scope.companyId);
  const companyName = matchedCompany ? `${matchedCompany.code} — ${matchedCompany.name}` : `Công ty ${scope.companyId.slice(0, 8)}`;
  const branchLabel = scope.activeBranchId ? `Mã chi nhánh: ${scope.activeBranchId.slice(0, 8)}` : 'Phạm vi: Toàn công ty';
  const sigs = voucher.signatures ?? ['Người lập phiếu', 'Kế toán trưởng', 'Giám đốc'];

  return (
    <div className="erp-print-overlay fixed inset-0 z-50 flex items-start justify-center overflow-y-auto bg-black/50 p-4 sm:p-6">
      <div className="erp-print-dialog w-full max-w-4xl space-y-3">
        {/* Non-printable action toolbar */}
        <div className="erp-no-print flex flex-wrap items-center justify-between gap-2 rounded-surface border border-line bg-surface px-4 py-3 shadow-md">
          <div className="flex items-center gap-2 text-sm font-semibold text-fg">
            <span>Xem trước bản in: {voucher.voucherNo}</span>
            <span className="rounded bg-muted px-2 py-0.5 font-mono text-xs text-fg-muted">{voucher.formCode}</span>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <div className="inline-flex rounded-control border border-line bg-muted p-0.5 text-xs">
              <button
                type="button"
                onClick={() => setPaperSize('A4')}
                className={`rounded px-2.5 py-1 font-medium ${paperSize === 'A4' ? 'bg-surface text-fg shadow-2xs' : 'text-fg-muted'}`}
              >
                Khổ A4
              </button>
              <button
                type="button"
                onClick={() => setPaperSize('A5')}
                className={`rounded px-2.5 py-1 font-medium ${paperSize === 'A5' ? 'bg-surface text-fg shadow-2xs' : 'text-fg-muted'}`}
              >
                Khổ A5
              </button>
            </div>
            <Button variant="primary" onClick={() => window.print()}>
              In phiếu / Lưu PDF
            </Button>
            <Button variant="secondary" onClick={onClose}>
              Đóng
            </Button>
          </div>
        </div>

        {/* Printable A4 / A5 Sheet */}
        <article
          className={`erp-print-sheet mx-auto rounded-surface border border-line bg-white text-slate-900 shadow-lg ${
            paperSize === 'A5' ? 'max-w-[155mm] p-6 text-xs' : 'max-w-[210mm] p-8 text-sm'
          }`}
        >
          {/* Header */}
          <header className="flex items-start justify-between gap-4 border-b border-slate-300 pb-4">
            <div className="space-y-0.5">
              <div className="text-sm font-bold uppercase tracking-wide text-slate-900">{companyName}</div>
              <div className="text-xs text-slate-600">{branchLabel}</div>
              <div className="text-xs text-slate-500">Hệ thống ERP Doanh nghiệp • Bản in điện tử</div>
            </div>
            <div className="text-right text-xs">
              <div className="font-semibold text-slate-800">{voucher.formCode}</div>
              <div className="text-slate-500">(Ban hành kèm hệ thống biểu mẫu chuẩn VN)</div>
            </div>
          </header>

          {/* Voucher Title */}
          <div className="my-5 text-center">
            <h1 className="text-xl font-bold uppercase tracking-wide text-slate-900">{voucher.title}</h1>
            <div className="mt-1 flex flex-wrap items-center justify-center gap-4 text-xs text-slate-600">
              <span>Ngày lập: <strong>{voucher.voucherDate}</strong></span>
              <span>Số chứng từ: <strong className="font-mono">{voucher.voucherNo}</strong></span>
              {voucher.status ? <span>Trạng thái: <strong>{voucher.status}</strong></span> : null}
            </div>
          </div>

          {/* Metadata grid */}
          <dl className="mb-5 grid gap-x-6 gap-y-1.5 rounded border border-slate-200 bg-slate-50/70 p-3 text-xs sm:grid-cols-2">
            {voucher.meta.map((m) => (
              <div key={m.label} className="flex justify-between gap-2 border-b border-dashed border-slate-200 pb-1 last:border-b-0">
                <dt className="text-slate-600">{m.label}:</dt>
                <dd className="text-right font-medium text-slate-900">{m.value}</dd>
              </div>
            ))}
          </dl>

          {/* Detail Table */}
          <table className="w-full border-collapse border border-slate-300 text-xs">
            <thead>
              <tr className="bg-slate-100">
                <th className="w-10 border border-slate-300 px-2 py-2 text-center font-semibold">STT</th>
                {voucher.columns.map((col) => (
                  <th
                    key={col.key}
                    className={`border border-slate-300 px-2.5 py-2 font-semibold ${
                      col.align === 'right' ? 'text-right' : col.align === 'center' ? 'text-center' : 'text-left'
                    }`}
                  >
                    {col.label}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {voucher.rows.map((row, idx) => (
                <tr key={idx}>
                  <td className="border border-slate-300 px-2 py-2 text-center tabular-nums">{idx + 1}</td>
                  {voucher.columns.map((col) => (
                    <td
                      key={col.key}
                      className={`border border-slate-300 px-2.5 py-2 ${
                        col.align === 'right' ? 'text-right tabular-nums' : col.align === 'center' ? 'text-center' : 'text-left'
                      }`}
                    >
                      {row[col.key] ?? '—'}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>

          {/* Totals */}
          {voucher.totals && voucher.totals.length > 0 && (
            <div className="mt-4 flex justify-end">
              <dl className="w-full max-w-xs space-y-1 text-xs">
                {voucher.totals.map((tot) => (
                  <div key={tot.label} className="flex items-center justify-between border-b border-slate-200 py-1">
                    <dt className="font-medium text-slate-700">{tot.label}</dt>
                    <dd className="font-bold text-slate-900 tabular-nums">{tot.value}</dd>
                  </div>
                ))}
              </dl>
            </div>
          )}

          {voucher.note ? (
            <p className="mt-4 text-xs italic text-slate-600">Ghi chú: {voucher.note}</p>
          ) : null}

          {/* Signature Block */}
          <div
            className="mt-10 grid gap-4 text-center text-xs"
            style={{ gridTemplateColumns: `repeat(${sigs.length}, minmax(0, 1fr))` }}
          >
            {sigs.map((role) => (
              <div key={role} className="space-y-1">
                <div className="font-bold text-slate-900">{role}</div>
                <div className="italic text-slate-500">(Ký, họ tên)</div>
                <div className="h-16" />
              </div>
            ))}
          </div>

          <footer className="mt-6 flex items-center justify-between border-t border-slate-200 pt-2 text-[10px] text-slate-400">
            <span>In lúc: {new Date().toLocaleString('vi-VN')}</span>
            <span>ERP Enterprise • {voucher.voucherNo}</span>
          </footer>
        </article>
      </div>
    </div>
  );
}
