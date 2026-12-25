/**
 * Xuất bảng dữ liệu ra file CSV có UTF-8 BOM để mở trực tiếp trong Microsoft Excel không bị lỗi font tiếng Việt.
 */
export function exportRowsToCsv<T>(
  filename: string,
  columns: ReadonlyArray<{ header: string; value: (row: T) => string | number | boolean | null | undefined }>,
  rows: readonly T[],
): void {
  const escapeCell = (raw: string | number | boolean | null | undefined): string => {
    const s = raw === null || raw === undefined ? '' : String(raw);
    if (/[",\r\n]/.test(s)) return `"${s.replaceAll('"', '""')}"`;
    return s;
  };

  const lines = [
    columns.map((c) => escapeCell(c.header)).join(','),
    ...rows.map((r) => columns.map((c) => escapeCell(c.value(r))).join(',')),
  ];

  const bom = '\uFEFF';
  const blob = new Blob([bom + lines.join('\r\n')], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename.endsWith('.csv') ? filename : `${filename}.csv`;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  URL.revokeObjectURL(url);
}
